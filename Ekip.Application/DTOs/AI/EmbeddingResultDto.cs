namespace Ekip.Application.DTOs.AI;

public sealed record EmbeddingResultDto(
    float[] Vector,
    string Model,
    int TokensUsed);