using OpenCvSharp;

namespace Ekip.Infrastructure.FaceRecognization;

internal readonly record struct FaceAnchor(float Cx, float Cy, int Stride);

internal sealed class DetectedFaceInfo
{
    public float Score { get; init; }
    public Rect Box { get; set; }
    public Point2f[] Landmarks { get; init; } = [];
}

internal static class FaceAiConstants
{
    public const int TargetImageSize = 640;
    public const int FaceAlignmentSize = 112;
    public const int LivenessInputSize = 80;
    public const float LivenessCropScale = 2.7f;

    public static readonly float[,] ReferencePoints =
    {
        { 38.2946f, 51.6963f },
        { 73.5318f, 51.5014f },
        { 56.0252f, 71.7366f },
        { 41.5493f, 92.3655f },
        { 70.7299f, 92.2041f }
    };
}