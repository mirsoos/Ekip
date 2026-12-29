using Ekip.Application.Contracts;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Domain.Enums.Media;
using Ekip.Domain.Errors.Media;
using Ekip.Domain.Errors.Messaging;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Messaging;

namespace Ekip.Application.Features.Messaging.Commands.SetConversationTheme;

internal sealed class SetConversationThemeCommandHandler(
    IMessagingRepository messagingRepository,
    IMediaRepository mediaRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<SetConversationThemeCommand>
{
    public async Task<Result> Handle(
        SetConversationThemeCommand request,
        CancellationToken cancellationToken)
    {
        return await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var conversation = await messagingRepository.GetConversationForUpdateAsync(request.ConversationId, ct);
            if (conversation is null)
                return MessagingErrors.ConversationNotFound;

            if (!await messagingRepository.IsParticipantActiveAsync(conversation.Id, request.ActorUserId, ct))
                return MessagingErrors.ParticipantNotActive;

            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            if (request.ClearTheme)
            {
                conversation.ChangeTheme(null, utcNow);
                await unitOfWork.SaveChangesAsync(ct);
                return Result.Success();
            }

            if (!request.ThemeAssetId.HasValue || request.ThemeAssetId.Value == Guid.Empty)
                return MessagingErrors.InvalidThemeAssetId;

            var media = await mediaRepository.GetByIdAsync(request.ThemeAssetId.Value, ct);
            if (media is null)
                return MediaErrors.NotFound;

            if (media.UploaderId != request.ActorUserId)
                return MediaErrors.AccessDenied;

            if (media.UsageContext != MediaUsageContext.ChatTheme)
                return MediaErrors.InvalidUsageContext;

            if (media.ModerationStatus != MediaModerationStatus.Approved)
                return MediaErrors.NotReadyForRead;

            var themeResult = ChatTheme.Create(media.Id, utcNow);
            if (themeResult.IsFailure)
                return themeResult.Error;

            conversation.ChangeTheme(themeResult.Value, utcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);
    }
}