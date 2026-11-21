using Ekip.Domain.Base;
using Ekip.Domain.Enums.Support;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Events.Support;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Support;

public class Ticket : BaseEntity, IAggregateRoot, IAuditableEntity
{
    public const int MinSubjectLength = 3;
    public const int MaxSubjectLength = 250;

    public Guid UserId { get; private set; }
    public string Subject { get; private set; } = null!;
    public TicketCategory Category { get; private set; }
    public TicketPriority Priority { get; private set; } = TicketPriority.Low;
    public TicketStatus Status { get; private set; } = TicketStatus.Open;
    public Guid? AssignedAdminId { get; private set; }
    public DateTime? ClosedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private readonly List<TicketMessage> _messages = [];
    public IReadOnlyCollection<TicketMessage> Messages => _messages.AsReadOnly();

    private Ticket() { }

    private Ticket(
        Guid userId,
        string subject,
        TicketCategory category,
        TicketPriority priority,
        DateTime createdAtUtc)
    {
        UserId = userId;
        Subject = subject;
        Category = category;
        Priority = priority;
        Status = TicketStatus.Open;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<Ticket> Create(
        Guid userId,
        string subject,
        TicketCategory category,
        TicketPriority priority,
        string initialMessageText,
        DateTime utcNow,
        IEnumerable<Guid>? attachmentAssetIds = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        List<Error>? errors = null;

        var normalizedSubject = subject?.Trim() ?? string.Empty;
        if (normalizedSubject.Length is < MinSubjectLength or > MaxSubjectLength)
        {
            errors ??= [];
            errors.Add(SupportErrors.InvalidSubject);
        }

        if (!Enum.IsDefined(category))
        {
            errors ??= [];
            errors.Add(SupportErrors.InvalidCategory);
        }

        if (!Enum.IsDefined(priority))
        {
            errors ??= [];
            errors.Add(SupportErrors.InvalidPriority);
        }

        if (errors is not null)
        {
            return errors.Count == 1 ? errors[0] : new ValidationError(errors);
        }

        var ticket = new Ticket(
            userId,
            normalizedSubject,
            category,
            priority,
            utcNow);

        var initialMessageResult = TicketMessage.Create(
            ticket.Id,
            userId,
            isFromAdmin: false,
            initialMessageText,
            utcNow,
            attachmentAssetIds);

        if (initialMessageResult.IsFailure)
            return initialMessageResult.Error;

        ticket._messages.Add(initialMessageResult.Value);

        ticket.AddDomainEvent(new TicketCreatedDomainEvent(
            ticket.Id,
            ticket.UserId,
            ticket.Category,
            ticket.Priority,
            utcNow));

        return ticket;
    }

    public Result<TicketMessage> AddUserReply(
        Guid userId,
        string messageText,
        DateTime utcNow,
        IEnumerable<Guid>? attachmentAssetIds = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId cannot be empty.", nameof(userId));

        if (userId != UserId)
            return SupportErrors.UnauthorizedTicketAccess;

        if (Status == TicketStatus.Closed)
            return SupportErrors.TicketAlreadyClosed;

        var messageResult = TicketMessage.Create(
            Id,
            userId,
            isFromAdmin: false,
            messageText,
            utcNow,
            attachmentAssetIds);

        if (messageResult.IsFailure)
            return messageResult.Error;

        var reply = messageResult.Value;
        _messages.Add(reply);

        if (Status is TicketStatus.AnsweredByAdmin or TicketStatus.Resolved)
        {
            Status = TicketStatus.InProgress;
        }

        UpdatedAtUtc = utcNow;

        AddDomainEvent(new TicketRepliedByUserDomainEvent(Id, reply.Id, UserId, utcNow));
        return reply;
    }

    public Result<TicketMessage> AddAdminReply(
        Guid adminId,
        string messageText,
        DateTime utcNow,
        IEnumerable<Guid>? attachmentAssetIds = null)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("AdminId cannot be empty.", nameof(adminId));

        if (Status == TicketStatus.Closed)
            return SupportErrors.TicketAlreadyClosed;

        var messageResult = TicketMessage.Create(
            Id,
            adminId,
            isFromAdmin: true,
            messageText,
            utcNow,
            attachmentAssetIds);

        if (messageResult.IsFailure)
            return messageResult.Error;

        var reply = messageResult.Value;
        _messages.Add(reply);

        AssignedAdminId ??= adminId;
        Status = TicketStatus.AnsweredByAdmin;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new TicketAnsweredByAdminDomainEvent(Id, reply.Id, UserId, adminId, Subject, utcNow));
        return reply;
    }

    public Result AssignToAdmin(Guid adminId, DateTime utcNow)
    {
        if (adminId == Guid.Empty)
            throw new ArgumentException("AdminId cannot be empty.", nameof(adminId));

        if (Status == TicketStatus.Closed)
            return SupportErrors.TicketAlreadyClosed;

        AssignedAdminId = adminId;
        if (Status == TicketStatus.Open)
        {
            Status = TicketStatus.InProgress;
        }

        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public Result Resolve(DateTime utcNow)
    {
        if (Status == TicketStatus.Closed)
            return SupportErrors.TicketAlreadyClosed;

        Status = TicketStatus.Resolved;
        UpdatedAtUtc = utcNow;
        return Result.Success();
    }

    public Result Close(DateTime utcNow)
    {
        if (Status == TicketStatus.Closed)
            return SupportErrors.TicketAlreadyClosed;

        Status = TicketStatus.Closed;
        ClosedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new TicketClosedDomainEvent(Id, UserId, utcNow));
        return Result.Success();
    }
}