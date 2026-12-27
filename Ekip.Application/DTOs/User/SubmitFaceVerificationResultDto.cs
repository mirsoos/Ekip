using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;
public sealed record SubmitFaceVerificationResultDto(
    Guid AttemptId,
    FaceVerificationStatus Status);