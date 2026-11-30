using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Media;
using Ekip.Domain.Enums.Media;

namespace Ekip.Application.Features.Media.Commands.RequestMediaUpload;

public sealed record RequestMediaUploadCommand(
    Guid UploaderId,
    MediaUsageContext UsageContext,
    string ContentType,
    long FileSizeBytes,
    string? FileName = null) : ICommand<RequestMediaUploadResultDto>;