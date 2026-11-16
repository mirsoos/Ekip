using Ekip.Domain.Base;
using Ekip.Domain.Enums.EkipApplication;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.EkipApplication;

public class ApplicationCompanion : BaseEntity, ICreatedAuditable
{
    public Guid EkipApplicationId { get; private set; }
    public Guid CompanionUserId { get; private set; }
    public ApplicationCompanionStatus Status { get; private set; } = ApplicationCompanionStatus.Pending;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? RespondedAtUtc { get; private set; }

    private ApplicationCompanion() { }

    private ApplicationCompanion(
        Guid ekipApplicationId,
        Guid companionUserId,
        DateTime createdAtUtc)
    {
        EkipApplicationId = ekipApplicationId;
        CompanionUserId = companionUserId;
        Status = ApplicationCompanionStatus.Pending;
        CreatedAtUtc = createdAtUtc;
    }

    internal static Result<ApplicationCompanion> Create(
        Guid ekipApplicationId,
        Guid companionUserId,
        DateTime createdAtUtc)
    {
        if (ekipApplicationId == Guid.Empty)
            throw new ArgumentException("EkipApplicationId cannot be empty.", nameof(ekipApplicationId));

        if (companionUserId == Guid.Empty)
            throw new ArgumentException("CompanionUserId cannot be empty.", nameof(companionUserId));

        return new ApplicationCompanion(ekipApplicationId, companionUserId, createdAtUtc);
    }

    internal Result Accept(DateTime utcNow)
    {
        if (Status != ApplicationCompanionStatus.Pending)
            return EkipApplicationErrors.CompanionAlreadyResponded;

        Status = ApplicationCompanionStatus.Accepted;
        RespondedAtUtc = utcNow;
        return Result.Success();
    }

    internal Result Decline(DateTime utcNow)
    {
        if (Status != ApplicationCompanionStatus.Pending)
            return EkipApplicationErrors.CompanionAlreadyResponded;

        Status = ApplicationCompanionStatus.Declined;
        RespondedAtUtc = utcNow;
        return Result.Success();
    }

    internal Result ReportAsUnwanted(DateTime utcNow)
    {
        if (Status != ApplicationCompanionStatus.Pending)
            return EkipApplicationErrors.CompanionAlreadyResponded;

        Status = ApplicationCompanionStatus.ReportedAsUnwanted;
        RespondedAtUtc = utcNow;
        return Result.Success();
    }
}