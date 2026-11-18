using Ekip.Domain.Base;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.EkipApplication;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Events.EkipApplication;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.EkipApplication;

public class EkipApplication : BaseEntity, ISoftDeletable, IAuditableEntity, IAggregateRoot
{
    public Guid IdempotencyKey { get; private set; }
    public Guid EkipId { get; private set; }
    public Guid ApplicantId { get; private set; }
    public EkipComposition JoinType { get; private set; }
    public string IntroNote { get; private set; } = null!;
    public EkipApplicationStatus ApplicationStatus { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    private readonly List<ApplicationCompanion> _companions = [];
    public IReadOnlyCollection<ApplicationCompanion> Companions => _companions.AsReadOnly();
    public int PartySize => _companions.Count + 1;

    private EkipApplication() { }

    private EkipApplication(
        Guid idempotencyKey,
        Guid ekipId,
        Guid applicantId,
        EkipComposition joinType,
        string introNote,
        EkipApplicationStatus initialStatus,
        DateTime createdAtUtc)
    {
        IdempotencyKey = idempotencyKey;
        EkipId = ekipId;
        ApplicantId = applicantId;
        JoinType = joinType;
        IntroNote = introNote;
        ApplicationStatus = initialStatus;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<EkipApplication> Create(
        Guid idempotencyKey,
        Guid ekipId,
        Guid applicantId,
        EkipComposition joinType,
        string introNote,
        DateTime utcNow,
        IEnumerable<Guid>? companionUserIds = null,
        bool isEkipCurrentlyFull = false)
    {
        if (idempotencyKey == Guid.Empty) throw new ArgumentException("IdempotencyKey cannot be empty.", nameof(idempotencyKey));
        if (ekipId == Guid.Empty) throw new ArgumentException("EkipId cannot be empty.", nameof(ekipId));
        if (applicantId == Guid.Empty) throw new ArgumentException("ApplicantId cannot be empty.", nameof(applicantId));

        var normalizedIntro = introNote?.Trim() ?? string.Empty;
        if (normalizedIntro.Length is < 5 or > 500)
            return EkipApplicationErrors.InvalidIntroNote;

        var companionList = companionUserIds?.Distinct().ToList() ?? [];
        if (companionList.Contains(applicantId))
            return EkipApplicationErrors.ApplicantCannotBeCompanion;

        var isCompanionsValid = joinType switch
        {
            EkipComposition.Solo => companionList.Count == 0,
            EkipComposition.Couple => companionList.Count == 1,
            EkipComposition.Group => companionList.Count >= 2,
            _ => false
        };

        if (!isCompanionsValid)
            return EkipApplicationErrors.InvalidCompanionsCount;

        var initialStatus = joinType == EkipComposition.Solo
            ? (isEkipCurrentlyFull ? EkipApplicationStatus.Waitlisted : EkipApplicationStatus.PendingHostApproval)
            : EkipApplicationStatus.WaitingCompanionApproval;

        var application = new EkipApplication(
            idempotencyKey,
            ekipId,
            applicantId,
            joinType,
            normalizedIntro,
            initialStatus,
            utcNow);

        foreach (var companionId in companionList)
        {
            var companionResult = ApplicationCompanion.Create(application.Id, companionId, utcNow);
            if (companionResult.IsFailure) return companionResult.Error;
            application._companions.Add(companionResult.Value);
        }

        application.AddDomainEvent(new ApplicationSubmittedDomainEvent(
            application.Id,
            application.EkipId,
            application.ApplicantId,
            application.JoinType,
            application.PartySize,
            utcNow));

        if (initialStatus == EkipApplicationStatus.Waitlisted)
        {
            application.AddDomainEvent(new ApplicationWaitlistedDomainEvent(
                application.Id,
                application.EkipId,
                application.ApplicantId,
                utcNow));
        }

        return application;
    }

    public Result RespondCompanion(Guid companionUserId, ApplicationCompanionStatus response, bool isEkipCurrentlyFull, DateTime utcNow)
    {
        if (ApplicationStatus != EkipApplicationStatus.WaitingCompanionApproval)
            return EkipApplicationErrors.NotWaitingForCompanionApproval;

        var companion = _companions.FirstOrDefault(c => c.CompanionUserId == companionUserId);
        if (companion is null)
            return EkipApplicationErrors.CompanionNotFound;

        var responseResult = response switch
        {
            ApplicationCompanionStatus.Accepted => companion.Accept(utcNow),
            ApplicationCompanionStatus.Declined => companion.Decline(utcNow),
            ApplicationCompanionStatus.ReportedAsUnwanted => companion.ReportAsUnwanted(utcNow),
            _ => EkipApplicationErrors.InvalidStatusTransition
        };

        if (responseResult.IsFailure)
            return responseResult.Error;

        UpdatedAtUtc = utcNow;

        if (response == ApplicationCompanionStatus.Accepted)
        {
            if (_companions.All(c => c.Status == ApplicationCompanionStatus.Accepted))
            {
                if (isEkipCurrentlyFull)
                {
                    ApplicationStatus = EkipApplicationStatus.Waitlisted;
                    AddDomainEvent(new ApplicationWaitlistedDomainEvent(Id, EkipId, ApplicantId, utcNow));
                }
                else
                {
                    ApplicationStatus = EkipApplicationStatus.PendingHostApproval;
                    AddDomainEvent(new ApplicationReadyForHostReviewDomainEvent(Id, EkipId, ApplicantId, utcNow));
                }
            }
        }
        else
        {
            ApplicationStatus = EkipApplicationStatus.InvalidatedByCompanion;
            AddDomainEvent(new ApplicationInvalidatedByCompanionDomainEvent(Id, EkipId, ApplicantId, companionUserId, utcNow));
        }

        return Result.Success();
    }

    public Result Approve(DateTime utcNow)
    {
        if (ApplicationStatus is not (EkipApplicationStatus.PendingHostApproval or EkipApplicationStatus.Waitlisted))
            return EkipApplicationErrors.InvalidStatusTransition;

        ApplicationStatus = EkipApplicationStatus.Approved;
        UpdatedAtUtc = utcNow;

        var companionIds = _companions.Select(c => c.CompanionUserId).ToList().AsReadOnly();

        AddDomainEvent(new ApplicationApprovedDomainEvent(
            Id,
            EkipId,
            ApplicantId,
            PartySize,
            companionIds,
            utcNow));

        return Result.Success();
    }

    public Result Reject(string? reason, DateTime utcNow)
    {
        if (ApplicationStatus is not (EkipApplicationStatus.PendingHostApproval or EkipApplicationStatus.Waitlisted))
            return EkipApplicationErrors.InvalidStatusTransition;

        var normalizedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (normalizedReason is { Length: > 500 })
            return EkipApplicationErrors.InvalidRejectionReason;

        ApplicationStatus = EkipApplicationStatus.Rejected;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new ApplicationRejectedDomainEvent(Id, EkipId, ApplicantId, normalizedReason, utcNow));
        return Result.Success();
    }

    public Result Cancel(DateTime utcNow)
    {
        if (ApplicationStatus is EkipApplicationStatus.Approved
                               or EkipApplicationStatus.Rejected
                               or EkipApplicationStatus.Canceled
                               or EkipApplicationStatus.InvalidatedByCompanion)
        {
            return EkipApplicationErrors.CannotCancelProcessedApplication;
        }

        ApplicationStatus = EkipApplicationStatus.Canceled;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new ApplicationCanceledDomainEvent(Id, EkipId, ApplicantId, utcNow));
        return Result.Success();
    }

    public Result PromoteFromWaitlist(DateTime utcNow)
    {
        if (ApplicationStatus != EkipApplicationStatus.Waitlisted)
            return EkipApplicationErrors.InvalidStatusTransition;

        ApplicationStatus = EkipApplicationStatus.PendingHostApproval;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new ApplicationReadyForHostReviewDomainEvent(Id, EkipId, ApplicantId, utcNow));
        return Result.Success();
    }
}