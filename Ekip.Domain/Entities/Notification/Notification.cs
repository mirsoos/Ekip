using Ekip.Domain.Base;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Errors.Notification;
using Ekip.Domain.Events.Notification;
using Ekip.Domain.Extensions;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Notification;

public class Notification : BaseEntity, IAggregateRoot, ICreatedAuditable
{
    public const int MaxTitleLength = 200;
    public const int MaxBodyLength = 1000;
    public const int MaxDeepLinkLength = 500;

    public Guid RecipientId { get; private set; }
    public Guid? ActorId { get; private set; }
    public NotificationType Type { get; private set; }
    public string Title { get; private set; } = null!;
    public string Body { get; private set; } = null!;
    public Guid? ReferenceEntityId { get; private set; }
    public string? DeepLink { get; private set; }
    public bool IsRead { get; private set; }
    public DateTime? ReadAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private Notification() { }

    private Notification(
        Guid recipientId,
        NotificationType type,
        string title,
        string body,
        Guid? actorId,
        Guid? referenceEntityId,
        string? deepLink,
        DateTime createdAtUtc)
    {
        RecipientId = recipientId;
        Type = type;
        Title = title;
        Body = body;
        ActorId = actorId;
        ReferenceEntityId = referenceEntityId;
        DeepLink = deepLink;
        IsRead = false;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<Notification> Create(
        Guid recipientId,
        NotificationType type,
        string title,
        string body,
        DateTime utcNow,
        Guid? actorId = null,
        Guid? referenceEntityId = null,
        string? deepLink = null)
    {
        if (recipientId == Guid.Empty)
            throw new ArgumentException("RecipientId cannot be empty.", nameof(recipientId));

        if (actorId.HasValue && actorId.Value == Guid.Empty)
            throw new ArgumentException("ActorId cannot be an empty GUID when provided.", nameof(actorId));

        if (referenceEntityId.HasValue && referenceEntityId.Value == Guid.Empty)
            throw new ArgumentException("ReferenceEntityId cannot be an empty GUID when provided.", nameof(referenceEntityId));

        if (!Enum.IsDefined(type))
            return NotificationErrors.InvalidType;

        if (actorId.HasValue && actorId.Value == recipientId)
            return NotificationErrors.CannotNotifySelf;

        var normalizedTitle = title?.Trim() ?? string.Empty;
        if (normalizedTitle.Length is < 1 or > MaxTitleLength)
            return NotificationErrors.InvalidTitle;

        var normalizedBody = body?.Trim() ?? string.Empty;
        if (normalizedBody.Length is < 1 or > MaxBodyLength)
            return NotificationErrors.InvalidBody;

        string? normalizedDeepLink = null;
        if (!string.IsNullOrWhiteSpace(deepLink))
        {
            normalizedDeepLink = deepLink.Trim();
            if (normalizedDeepLink.Length > MaxDeepLinkLength || !normalizedDeepLink.IsSafeDeepLink())
                return NotificationErrors.InvalidDeepLink;
        }

        var notification = new Notification(
                    recipientId,
                    type,
                    normalizedTitle,
                    normalizedBody,
                    actorId,
                    referenceEntityId,
                    normalizedDeepLink,
                    utcNow);

        notification.AddDomainEvent(new NotificationCreatedDomainEvent(
            notification.Id,
            notification.RecipientId,
            notification.Type,
            notification.Title,
            notification.Body,
            notification.ActorId,
            notification.ReferenceEntityId,
            notification.DeepLink,
            utcNow));

        return notification;
    }

    public void MarkAsRead(DateTime utcNow)
    {
        if (IsRead)
            return;

        IsRead = true;
        ReadAtUtc = utcNow;
    }
}