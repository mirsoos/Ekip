namespace Ekip.Application.DTOs.AI;

public sealed record AiMemoryExtractionResult(
    string PersonaSummary,
    float[] PersonalityVector);