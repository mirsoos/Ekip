using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;

namespace Ekip.Infrastructure.FaceRecognization;

internal sealed class InsightFaceEngine : IDisposable
{
    private static readonly int[] DetectorStrides = [8, 16, 32];
    private static readonly List<FaceAnchor> CachedAnchors = GenerateAnchors(
        FaceAiConstants.TargetImageSize,
        FaceAiConstants.TargetImageSize);

    private readonly InferenceSession _detector;
    private readonly InferenceSession _recognizer;
    private readonly InferenceSession? _liveness;
    private readonly string _detectorInputName;
    private readonly string _recognizerInputName;
    private readonly string? _livenessInputName;
    private readonly float _scoreThreshold;
    private readonly float _iouThreshold;

    public InsightFaceEngine(
        IOptions<FaceVerificationOptions> optionsAccessor,
        IHostEnvironment hostEnvironment)
    {
        var options = optionsAccessor.Value;
        _scoreThreshold = options.FaceScoreThreshold;
        _iouThreshold = options.IouThreshold;

        var sessionOptions = new SessionOptions();
        sessionOptions.AppendExecutionProvider_CPU(0);

        var baseDir = Path.IsPathRooted(options.ModelsDirectory)
            ? options.ModelsDirectory
            : Path.Combine(hostEnvironment.ContentRootPath, options.ModelsDirectory);

        _detector = new InferenceSession(Path.Combine(baseDir, options.DetectorModelFile), sessionOptions);
        _recognizer = new InferenceSession(Path.Combine(baseDir, options.RecognizerModelFile), sessionOptions);

        _detectorInputName = _detector.InputMetadata.Keys.First();
        _recognizerInputName = _recognizer.InputMetadata.Keys.First();

        if (options.EnableLiveness)
        {
            _liveness = new InferenceSession(Path.Combine(baseDir, options.LivenessModelFile), sessionOptions);
            _livenessInputName = _liveness.InputMetadata.Keys.First();
        }
    }

    public (bool Success, float[]? Embedding, double? LivenessScore, string? FailureReason) AnalyzeFace(
        byte[] imageBytes,
        bool checkLiveness,
        bool requireSingleFace)
    {
        using var img = Cv2.ImDecode(imageBytes, ImreadModes.Color);
        if (img.Empty())
            return (false, null, null, "Could not decode image.");

        var detections = DetectFaces(img);
        if (detections.Count == 0)
            return (false, null, null, "No clear face was detected.");

        if (requireSingleFace && detections.Count > 1)
            return (false, null, null, "Multiple faces were detected; please provide a solo photo.");

        var bestFace = detections[0];

        double? livenessScore = null;
        if (checkLiveness && _liveness is not null && _livenessInputName is not null)
        {
            livenessScore = EvaluateLiveness(img, bestFace.Box);
        }

        using var alignedFace = AlignFace(img, bestFace.Landmarks);
        if (alignedFace is null)
            return (false, null, livenessScore, "Could not align facial landmarks.");

        var embedding = ExtractEmbedding(alignedFace);
        if (embedding is null)
            return (false, null, livenessScore, "Could not extract facial features.");

        return (true, embedding, livenessScore, null);
    }

    public static double CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length != b.Length || a.Length == 0)
            return 0d;

        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += (double)a[i] * b[i];
            normA += (double)a[i] * a[i];
            normB += (double)b[i] * b[i];
        }

        var denom = Math.Sqrt(normA) * Math.Sqrt(normB);
        return denom > 0d ? Math.Clamp(dot / denom, -1d, 1d) : 0d;
    }

    private List<DetectedFaceInfo> DetectFaces(Mat srcImg)
    {
        var (blobImg, scale) = PreProcessForDetector(srcImg);
        try
        {
            var inputTensor = CreateNormalizedRgbTensor(blobImg);
            var inputs = new List<NamedOnnxValue>(1)
            {
                NamedOnnxValue.CreateFromTensor(_detectorInputName, inputTensor)
            };

            using var results = _detector.Run(inputs);
            var decoded = DecodeDetectorOutputs(results, CachedAnchors);
            var selected = ApplyNms(decoded, _iouThreshold);

            foreach (var face in selected)
            {
                var x = Math.Clamp((int)(face.Box.X / scale), 0, srcImg.Width - 1);
                var y = Math.Clamp((int)(face.Box.Y / scale), 0, srcImg.Height - 1);
                var w = Math.Clamp((int)(face.Box.Width / scale), 1, srcImg.Width - x);
                var h = Math.Clamp((int)(face.Box.Height / scale), 1, srcImg.Height - y);

                face.Box = new Rect(x, y, w, h);

                for (var i = 0; i < face.Landmarks.Length; i++)
                {
                    face.Landmarks[i].X /= scale;
                    face.Landmarks[i].Y /= scale;
                }
            }

            return selected;
        }
        finally
        {
            blobImg.Dispose();
        }
    }

    private double EvaluateLiveness(Mat srcImg, Rect faceBox)
    {
        // Standard Silent-Face-Anti-Spoofing crop around face center with scale=2.7 and raw BGR [0..255]
        var boxScale = Math.Min(
            FaceAiConstants.LivenessCropScale,
            Math.Min((srcImg.Width - 1f) / Math.Max(1, faceBox.Width), (srcImg.Height - 1f) / Math.Max(1, faceBox.Height)));

        var newWidth = Math.Max(1, (int)(faceBox.Width * boxScale));
        var newHeight = Math.Max(1, (int)(faceBox.Height * boxScale));

        var centerX = faceBox.X + (faceBox.Width / 2f);
        var centerY = faceBox.Y + (faceBox.Height / 2f);

        var left = Math.Clamp((int)(centerX - (newWidth / 2f)), 0, Math.Max(0, srcImg.Width - newWidth));
        var top = Math.Clamp((int)(centerY - (newHeight / 2f)), 0, Math.Max(0, srcImg.Height - newHeight));
        var width = Math.Min(newWidth, srcImg.Width - left);
        var height = Math.Min(newHeight, srcImg.Height - top);

        using var cropped = new Mat(srcImg, new Rect(left, top, width, height));
        using var resized = new Mat();
        Cv2.Resize(cropped, resized, new Size(FaceAiConstants.LivenessInputSize, FaceAiConstants.LivenessInputSize));

        var tensor = new DenseTensor<float>([1, 3, FaceAiConstants.LivenessInputSize, FaceAiConstants.LivenessInputSize]);
        var indexer = resized.GetGenericIndexer<Vec3b>();

        for (var y = 0; y < resized.Height; y++)
        {
            for (var x = 0; x < resized.Width; x++)
            {
                var pixel = indexer[y, x];
                tensor[0, 0, y, x] = pixel.Item0; // B
                tensor[0, 1, y, x] = pixel.Item1; // G
                tensor[0, 2, y, x] = pixel.Item2; // R
            }
        }

        var inputs = new List<NamedOnnxValue>(1)
        {
            NamedOnnxValue.CreateFromTensor(_livenessInputName!, tensor)
        };

        using var results = _liveness!.Run(inputs);
        var logits = results.First().AsTensor<float>().ToArray();
        if (logits.Length < 2)
            return 0d;

        // Softmax over logits; index 1 represents "Real" face in Silent-Face MiniFASNetV2
        var maxLogit = logits.Max();
        var exps = logits.Select(l => Math.Exp(l - maxLogit)).ToArray();
        var sumExps = exps.Sum();
        return sumExps > 0d ? exps[1] / sumExps : 0d;
    }

    private static (Mat BlobImage, float Scale) PreProcessForDetector(Mat srcImg)
    {
        const int targetSize = FaceAiConstants.TargetImageSize;
        var scale = srcImg.Width > srcImg.Height
            ? (float)targetSize / srcImg.Width
            : (float)targetSize / srcImg.Height;

        var newW = Math.Max(1, (int)(srcImg.Width * scale));
        var newH = Math.Max(1, (int)(srcImg.Height * scale));

        using var resized = new Mat();
        Cv2.Resize(srcImg, resized, new Size(newW, newH));

        var finalImg = new Mat(new Size(targetSize, targetSize), MatType.CV_8UC3, new Scalar(0, 0, 0));
        resized.CopyTo(new Mat(finalImg, new Rect(0, 0, newW, newH)));

        return (finalImg, scale);
    }

    private static DenseTensor<float> CreateNormalizedRgbTensor(Mat bgrImg)
    {
        using var rgbImg = new Mat();
        Cv2.CvtColor(bgrImg, rgbImg, ColorConversionCodes.BGR2RGB);

        var tensor = new DenseTensor<float>([1, 3, bgrImg.Height, bgrImg.Width]);
        var indexer = rgbImg.GetGenericIndexer<Vec3b>();

        for (var y = 0; y < bgrImg.Height; y++)
        {
            for (var x = 0; x < bgrImg.Width; x++)
            {
                var pixel = indexer[y, x];
                tensor[0, 0, y, x] = (pixel.Item0 - 127.5f) / 128.0f;
                tensor[0, 1, y, x] = (pixel.Item1 - 127.5f) / 128.0f;
                tensor[0, 2, y, x] = (pixel.Item2 - 127.5f) / 128.0f;
            }
        }

        return tensor;
    }

    private static List<FaceAnchor> GenerateAnchors(int height, int width)
    {
        var anchors = new List<FaceAnchor>();
        foreach (var stride in DetectorStrides)
        {
            var numGridH = height / stride;
            var numGridW = width / stride;

            for (var q = 0; q < numGridH; q++)
            {
                for (var k = 0; k < numGridW; k++)
                {
                    for (var n = 0; n < 2; n++)
                        anchors.Add(new FaceAnchor(k * stride, q * stride, stride));
                }
            }
        }

        return anchors;
    }

    private List<DetectedFaceInfo> DecodeDetectorOutputs(
        IDisposableReadOnlyCollection<DisposableNamedOnnxValue> results,
        List<FaceAnchor> anchors)
    {
        var faces = new List<DetectedFaceInfo>();
        var resultArray = results.ToArray();
        var anchorIndex = 0;

        for (var strideIdx = 0; strideIdx < 3; strideIdx++)
        {
            var scoreData = resultArray[strideIdx].AsTensor<float>().ToArray();
            var bboxData = resultArray[strideIdx + 3].AsTensor<float>().ToArray();
            var kpsData = resultArray[strideIdx + 6].AsTensor<float>().ToArray();

            for (var i = 0; i < scoreData.Length; i++)
            {
                if (anchorIndex >= anchors.Count)
                    break;

                var score = scoreData[i];
                if (score < _scoreThreshold)
                {
                    anchorIndex++;
                    continue;
                }

                var anchor = anchors[anchorIndex];
                var dx1 = bboxData[(i * 4) + 0] * anchor.Stride;
                var dy1 = bboxData[(i * 4) + 1] * anchor.Stride;
                var dx2 = bboxData[(i * 4) + 2] * anchor.Stride;
                var dy2 = bboxData[(i * 4) + 3] * anchor.Stride;

                var x1 = anchor.Cx - dx1;
                var y1 = anchor.Cy - dy1;
                var x2 = anchor.Cx + dx2;
                var y2 = anchor.Cy + dy2;

                var width = (int)(x2 - x1);
                var height = (int)(y2 - y1);
                if (width <= 5 || height <= 5)
                {
                    anchorIndex++;
                    continue;
                }

                var landmarks = new Point2f[5];
                for (var k = 0; k < 5; k++)
                {
                    var ldx = kpsData[(i * 10) + (k * 2)] * anchor.Stride;
                    var ldy = kpsData[(i * 10) + (k * 2) + 1] * anchor.Stride;
                    landmarks[k] = new Point2f(anchor.Cx + ldx, anchor.Cy + ldy);
                }

                faces.Add(new DetectedFaceInfo
                {
                    Score = score,
                    Box = new Rect((int)x1, (int)y1, width, height),
                    Landmarks = landmarks
                });

                anchorIndex++;
            }
        }

        return faces;
    }

    private static List<DetectedFaceInfo> ApplyNms(List<DetectedFaceInfo> faces, float iouThreshold)
    {
        var sorted = faces.OrderByDescending(f => f.Score).ToList();
        var selected = new List<DetectedFaceInfo>();

        while (sorted.Count > 0)
        {
            var best = sorted[0];
            selected.Add(best);
            sorted.RemoveAt(0);

            for (var i = sorted.Count - 1; i >= 0; i--)
            {
                var other = sorted[i];
                var x1 = Math.Max(best.Box.X, other.Box.X);
                var y1 = Math.Max(best.Box.Y, other.Box.Y);
                var x2 = Math.Min(best.Box.Right, other.Box.Right);
                var y2 = Math.Min(best.Box.Bottom, other.Box.Bottom);

                var w = Math.Max(0, x2 - x1);
                var h = Math.Max(0, y2 - y1);
                var interArea = (float)w * h;

                var boxArea1 = (float)best.Box.Width * best.Box.Height;
                var boxArea2 = (float)other.Box.Width * other.Box.Height;
                var unionArea = boxArea1 + boxArea2 - interArea;

                if (unionArea > 0f && (interArea / unionArea) > iouThreshold)
                    sorted.RemoveAt(i);
            }
        }

        return selected;
    }

    private static Mat? AlignFace(Mat srcImg, Point2f[] landmarks)
    {
        var dstPoints = new Point2f[5];
        for (var i = 0; i < 5; i++)
            dstPoints[i] = new Point2f(FaceAiConstants.ReferencePoints[i, 0], FaceAiConstants.ReferencePoints[i, 1]);

        using var matrix = Cv2.EstimateAffinePartial2D(
            InputArray.Create(landmarks),
            InputArray.Create(dstPoints));

        if (matrix.Empty())
            return null;

        var aligned = new Mat();
        Cv2.WarpAffine(
            srcImg,
            aligned,
            matrix,
            new Size(FaceAiConstants.FaceAlignmentSize, FaceAiConstants.FaceAlignmentSize));

        return aligned;
    }

    private float[]? ExtractEmbedding(Mat alignedFace)
    {
        var inputTensor = CreateNormalizedRgbTensor(alignedFace);
        var inputs = new List<NamedOnnxValue>(1)
        {
            NamedOnnxValue.CreateFromTensor(_recognizerInputName, inputTensor)
        };

        using var results = _recognizer.Run(inputs);
        var output = results.First().AsTensor<float>().ToArray();

        double sum = 0;
        for (var i = 0; i < output.Length; i++)
            sum += (double)output[i] * output[i];

        var norm = Math.Sqrt(sum);
        if (norm <= 0d || !double.IsFinite(norm))
            return null;

        var invNorm = (float)(1d / norm);
        for (var i = 0; i < output.Length; i++)
            output[i] *= invNorm;

        return output;
    }

    public void Dispose()
    {
        _detector.Dispose();
        _recognizer.Dispose();
        _liveness?.Dispose();
    }
}