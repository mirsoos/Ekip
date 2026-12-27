namespace Ekip.Infrastructure.FaceRecognization;

public enum FaceVerificationProviderMode
{
    Deterministic = 1,
    InsightFace = 2
}

public sealed class FaceVerificationOptions
{
    public const string SectionName = "FaceVerification";

    public FaceVerificationProviderMode Provider { get; set; } = FaceVerificationProviderMode.Deterministic;
    public string ModelsDirectory { get; set; } = "FaceModels/buffalo_l";
    public string DetectorModelFile { get; set; } = "det_10g.onnx";
    public string RecognizerModelFile { get; set; } = "w600k_r50.onnx";
    public string LivenessModelFile { get; set; } = "MiniFASNetV2.onnx";
    public bool EnableLiveness { get; set; }
    public double SimilarityThreshold { get; set; } = 0.45;
    public double LivenessThreshold { get; set; } = 0.50;
    public float FaceScoreThreshold { get; set; } = 0.50f;
    public float IouThreshold { get; set; } = 0.40f;
    public int CooldownSeconds { get; set; } = 60;
}