using Ekip.Domain.Base;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Support;

public class TicketMessage : BaseEntity, ICreatedAuditable
{
    public const int MaxMessageLength = 4000;
    public const int MaxAttachmentsCount = 5;

    public Guid TicketId { get; private set; }
    public Guid SenderId { get; private set; }
    public bool IsFromAdmin { get; private set; }
    public string MessageText { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }

    private readonly List<Guid> _attachmentAssetIds = [];
    public IReadOnlyCollection<Guid> AttachmentAssetIds => _attachmentAssetIds.AsReadOnly();

    private TicketMessage() { }

    private TicketMessage(
        Guid ticketId,
        Guid senderId,
        bool isFromAdmin,
        string messageText,
        DateTime createdAtUtc)
    {
        TicketId = ticketId;
        SenderId = senderId;
        IsFromAdmin = isFromAdmin;
        MessageText = messageText;
        CreatedAtUtc = createdAtUtc;
    }

    internal static Result<TicketMessage> Create(
        Guid ticketId,
        Guid senderId,
        bool isFromAdmin,
        string messageText,
        DateTime utcNow,
        IEnumerable<Guid>? attachmentAssetIds = null)
    {
        if (ticketId == Guid.Empty) throw new ArgumentException("TicketId cannot be empty.", nameof(ticketId));
        if (senderId == Guid.Empty) throw new ArgumentException("SenderId cannot be empty.", nameof(senderId));

        var normalizedText = messageText?.Trim() ?? string.Empty;
        if (normalizedText.Length is < 1 or > MaxMessageLength)
            return SupportErrors.InvalidMessageText;

        var rawAttachments = attachmentAssetIds?.Distinct().ToList() ?? [];
        if (rawAttachments.Any(id => id == Guid.Empty))
            return SupportErrors.InvalidAttachmentAssetId;

        if (rawAttachments.Count > MaxAttachmentsCount)
            return SupportErrors.TooManyAttachments;

        var message = new TicketMessage(
            ticketId,
            senderId,
            isFromAdmin,
            normalizedText,
            utcNow);

        message._attachmentAssetIds.AddRange(rawAttachments);
        return message;
    }
}