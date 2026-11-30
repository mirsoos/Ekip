using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;

namespace Ekip.Application.Features.Media.Commands.CompleteMediaUpload;

public sealed record CompleteMediaUploadCommand(
    Guid IdempotencyKey,
    Guid UploaderId,
    Guid MediaAssetId) : ICommand<MediaAssetDto>;