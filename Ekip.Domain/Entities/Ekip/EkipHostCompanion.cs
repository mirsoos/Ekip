using Ekip.Domain.Base;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Results;

namespace Ekip.Domain.Entities.Ekip;

public class EkipHostCompanion : BaseEntity, ICreatedAuditable
{
    public Guid EkipId { get; private set; }
    public Guid CompanionUserId { get; private set; }
    public HostCompanionStatus CompanionStatus { get; private set; } = HostCompanionStatus.Pending;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? RespondedAtUtc { get; private set; }

    private EkipHostCompanion() { }

    private EkipHostCompanion(
        Guid ekipId,
        Guid companionUserId,
        DateTime createdAtUtc)
    {
        EkipId = ekipId;
        CompanionUserId = companionUserId;
        CompanionStatus = HostCompanionStatus.Pending;
        CreatedAtUtc = createdAtUtc;
    }

    internal static Result<EkipHostCompanion> Create(
        Guid ekipId,
        Guid companionUserId,
        DateTime createdAtUtc)
    {
        if (ekipId == Guid.Empty)
            throw new ArgumentException("EkipId cannot be empty.", nameof(ekipId));

        if (companionUserId == Guid.Empty)
            throw new ArgumentException("CompanionUserId cannot be empty.", nameof(companionUserId));

        return new EkipHostCompanion(ekipId, companionUserId, createdAtUtc);
    }

    internal Result Accept(DateTime utcNow)
    {
        if (CompanionStatus != HostCompanionStatus.Pending)
            return EkipErrors.HostCompanionAlreadyResponded;

        CompanionStatus = HostCompanionStatus.Accepted;
        RespondedAtUtc = utcNow;
        return Result.Success();
    }

    internal Result Decline(DateTime utcNow)
    {
        if (CompanionStatus != HostCompanionStatus.Pending)
            return EkipErrors.HostCompanionAlreadyResponded;

        CompanionStatus = HostCompanionStatus.Declined;
        RespondedAtUtc = utcNow;
        return Result.Success();
    }

    internal Result ReportAsUnwanted(DateTime utcNow)
    {
        if (CompanionStatus != HostCompanionStatus.Pending)
            return EkipErrors.HostCompanionAlreadyResponded;

        CompanionStatus = HostCompanionStatus.ReportedAsUnwanted;
        RespondedAtUtc = utcNow;
        return Result.Success();
    }
}