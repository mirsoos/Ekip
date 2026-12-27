using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Commands.SubmitFaceVerification;

public sealed record SubmitFaceVerificationCommand(
    Guid UserId,
    Guid SelfieMediaAssetId) : ICommand<SubmitFaceVerificationResultDto>;