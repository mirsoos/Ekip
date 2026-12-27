using Ekip.Infrastructure.FaceRecognization;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenCvSharp;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

public sealed class InsightFaceEngineRealTests
{
    [Fact]
    public void InsightFaceEngine_WhenOnnxModelsExist_ShouldLoadModels_AndRejectBlankImage()
    {
        var apiRoot = FindEkipApiRoot();
        if (apiRoot is null)
            return;

        var modelsDir = Path.Combine(apiRoot, "FaceModels", "buffalo_l");
        var detectorPath = Path.Combine(modelsDir, "det_10g.onnx");
        var recognizerPath = Path.Combine(modelsDir, "w600k_r50.onnx");

        if (!File.Exists(detectorPath) || !File.Exists(recognizerPath))
            return;

        var livenessExists = File.Exists(Path.Combine(modelsDir, "MiniFASNetV2.onnx"));

        var options = Options.Create(new FaceVerificationOptions
        {
            Provider = FaceVerificationProviderMode.InsightFace,
            ModelsDirectory = "FaceModels/buffalo_l",
            DetectorModelFile = "det_10g.onnx",
            RecognizerModelFile = "w600k_r50.onnx",
            LivenessModelFile = "MiniFASNetV2.onnx",
            EnableLiveness = livenessExists
        });

        using var engine = new InsightFaceEngine(options, new SimpleHostEnvironment(apiRoot));

        using var blank = new Mat(new Size(320, 320), MatType.CV_8UC3, new Scalar(200, 200, 200));
        var blankBytes = blank.ToBytes(".png");

        var analysis = engine.AnalyzeFace(blankBytes, checkLiveness: livenessExists, requireSingleFace: true);
        Assert.False(analysis.Success);
        Assert.Null(analysis.Embedding);
        Assert.Equal("No clear face was detected.", analysis.FailureReason);
    }

    [Fact]
    public void InsightFaceEngine_WhenTestSamplesExist_ShouldMatchSamePerson_AndRejectDifferentPerson()
    {
        var apiRoot = FindEkipApiRoot();
        if (apiRoot is null)
            return;

        var modelsDir = Path.Combine(apiRoot, "FaceModels", "buffalo_l");
        if (!File.Exists(Path.Combine(modelsDir, "det_10g.onnx")) ||
            !File.Exists(Path.Combine(modelsDir, "w600k_r50.onnx")))
        {
            return;
        }

        var samplesDir = Path.Combine(modelsDir, "TestSamples");
        var p1aPath = Path.Combine(samplesDir, "person1_a.jpg");
        var p1bPath = Path.Combine(samplesDir, "person1_b.jpg");
        var p2Path = Path.Combine(samplesDir, "person2.jpg");

        if (!File.Exists(p1aPath) || !File.Exists(p1bPath) || !File.Exists(p2Path))
            return;

        var options = new FaceVerificationOptions
        {
            Provider = FaceVerificationProviderMode.InsightFace,
            ModelsDirectory = "FaceModels/buffalo_l",
            DetectorModelFile = "det_10g.onnx",
            RecognizerModelFile = "w600k_r50.onnx",
            EnableLiveness = false
        };

        using var engine = new InsightFaceEngine(Options.Create(options), new SimpleHostEnvironment(apiRoot));

        var res1a = engine.AnalyzeFace(File.ReadAllBytes(p1aPath), checkLiveness: false, requireSingleFace: true);
        var res1b = engine.AnalyzeFace(File.ReadAllBytes(p1bPath), checkLiveness: false, requireSingleFace: true);
        var res2 = engine.AnalyzeFace(File.ReadAllBytes(p2Path), checkLiveness: false, requireSingleFace: true);

        Assert.True(res1a.Success && res1a.Embedding is not null);
        Assert.True(res1b.Success && res1b.Embedding is not null);
        Assert.True(res2.Success && res2.Embedding is not null);

        var samePersonSimilarity = InsightFaceEngine.CosineSimilarity(res1a.Embedding!, res1b.Embedding!);
        var differentPersonSimilarity = InsightFaceEngine.CosineSimilarity(res1a.Embedding!, res2.Embedding!);

        Assert.True(samePersonSimilarity >= options.SimilarityThreshold, $"Same person similarity too low: {samePersonSimilarity}");
        Assert.True(differentPersonSimilarity < options.SimilarityThreshold, $"Different person similarity too high: {differentPersonSimilarity}");
    }

    private static string? FindEkipApiRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Ekip.Api");
            if (Directory.Exists(candidate))
                return candidate;

            dir = dir.Parent;
        }

        return null;
    }

    private sealed class SimpleHostEnvironment(string contentRootPath) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Ekip.IntegrationTests";
        public string ContentRootPath { get; set; } = contentRootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}