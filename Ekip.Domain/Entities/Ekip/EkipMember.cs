using Ekip.Domain.Base;
using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Events.Ekip;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Domain.Entities.Ekip;

public class EkipMember : BaseEntity, IAuditableEntity, IAggregateRoot
{
    public Guid EkipId { get; private set; }
    public Guid UserId { get; private set; }
    public EkipRole Role { get; private set; }
    public Guid? ApplicationId { get; private set; }
    public EkipMembershipStatus MembershipStatus { get; private set; } = EkipMembershipStatus.Active;
    public AttendanceStatus AttendanceStatus { get; private set; } = AttendanceStatus.Registered;
    public DateTime? CheckInAtUtc { get; private set; }
    public GeoLocation? CheckInLocation { get; private set; }
    public int NoShowReportedCount { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private EkipMember() { }

    private EkipMember(
        Guid ekipId,
        Guid userId,
        EkipRole role,
        Guid? applicationId,
        DateTime createdAtUtc)
    {
        EkipId = ekipId;
        UserId = userId;
        Role = role;
        ApplicationId = applicationId;
        MembershipStatus = EkipMembershipStatus.Active;
        AttendanceStatus = AttendanceStatus.Registered;
        CreatedAtUtc = createdAtUtc;
    }

    public static Result<EkipMember> CreateHost(Guid ekipId, Guid hostUserId, DateTime utcNow)
    {
        if (ekipId == Guid.Empty) throw new ArgumentException("EkipId cannot be empty.", nameof(ekipId));
        if (hostUserId == Guid.Empty) throw new ArgumentException("HostUserId cannot be empty.", nameof(hostUserId));

        return new EkipMember(ekipId, hostUserId, EkipRole.Host, applicationId: null, utcNow);
    }

    public static Result<EkipMember> CreateHostCompanion(Guid ekipId, Guid companionUserId, DateTime utcNow)
    {
        if (ekipId == Guid.Empty) throw new ArgumentException("EkipId cannot be empty.", nameof(ekipId));
        if (companionUserId == Guid.Empty) throw new ArgumentException("CompanionUserId cannot be empty.", nameof(companionUserId));

        return new EkipMember(ekipId, companionUserId, EkipRole.HostCompanion, applicationId: null, utcNow);
    }

    public static Result<EkipMember> CreateParticipant(Guid ekipId, Guid userId, Guid applicationId, DateTime utcNow)
    {
        if (ekipId == Guid.Empty) throw new ArgumentException("EkipId cannot be empty.", nameof(ekipId));
        if (userId == Guid.Empty) throw new ArgumentException("UserId cannot be empty.", nameof(userId));
        if (applicationId == Guid.Empty) throw new ArgumentException("ApplicationId cannot be empty.", nameof(applicationId));

        return new EkipMember(ekipId, userId, EkipRole.Participant, applicationId, utcNow);
    }

    public Result CheckIn(
        GeoLocation userLocation,
        GeoLocation exactEkipLocation,
        DateTime eventStartDateTimeUtc,
        DateTime eventEndDateTimeUtc,
        DateTime utcNow,
        double maxAllowedDistanceMeters = 500.0)
    {
        ArgumentNullException.ThrowIfNull(userLocation);
        ArgumentNullException.ThrowIfNull(exactEkipLocation);

        if (MembershipStatus != EkipMembershipStatus.Active)
            return EkipErrors.MemberNotActive;

        if (AttendanceStatus == AttendanceStatus.CheckedIn)
            return EkipErrors.MemberAlreadyCheckedIn;

        if (AttendanceStatus == AttendanceStatus.NoShow)
            return EkipErrors.MemberMarkedAsNoShow;

        if (utcNow < eventStartDateTimeUtc || utcNow > eventEndDateTimeUtc)
            return EkipErrors.CheckInTimeWindowInvalid;

        var distance = userLocation.DistanceInMetersTo(exactEkipLocation);
        if (distance > maxAllowedDistanceMeters)
            return EkipErrors.CheckInLocationOutOfRange;

        AttendanceStatus = AttendanceStatus.CheckedIn;
        CheckInAtUtc = utcNow;
        CheckInLocation = userLocation;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new MemberCheckedInDomainEvent(Id, EkipId, UserId, utcNow));
        return Result.Success();
    }

    public Result Leave(DateTime joinDeadlineUtc, DateTime utcNow)
    {
        if (Role == EkipRole.Host)
            return EkipErrors.HostCannotLeave;

        if (MembershipStatus != EkipMembershipStatus.Active)
            return EkipErrors.MemberNotActive;

        var isLateLeave = utcNow >= joinDeadlineUtc;

        MembershipStatus = EkipMembershipStatus.Left;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new MemberLeftDomainEvent(Id, EkipId, UserId, isLateLeave, utcNow));
        return Result.Success();
    }

    public Result Kick(Guid kickedByUserId, string reason, DateTime utcNow)
    {
        if (kickedByUserId == Guid.Empty)
            throw new ArgumentException("KickedByUserId cannot be empty.", nameof(kickedByUserId));

        if (Role == EkipRole.Host)
            return EkipErrors.HostCannotBeKicked;

        if (MembershipStatus != EkipMembershipStatus.Active)
            return EkipErrors.MemberNotActive;

        if (string.IsNullOrWhiteSpace(reason))
            return EkipErrors.KickReasonRequired;

        MembershipStatus = EkipMembershipStatus.Kicked;
        UpdatedAtUtc = utcNow;

        AddDomainEvent(new MemberKickedDomainEvent(Id, EkipId, UserId, kickedByUserId, reason.Trim(), utcNow));
        return Result.Success();
    }

    public Result ReportNoShow(DateTime eventDateTimeUtc, DateTime utcNow, int reportThreshold = 2)
    {
        if (MembershipStatus != EkipMembershipStatus.Active)
            return EkipErrors.MemberNotActive;

        if (AttendanceStatus == AttendanceStatus.CheckedIn)
            return EkipErrors.CannotReportCheckedInMemberAsNoShow;

        if (utcNow < eventDateTimeUtc)
            return EkipErrors.EventNotStartedForNoShowReport;

        NoShowReportedCount++;
        UpdatedAtUtc = utcNow;

        if (NoShowReportedCount >= reportThreshold && AttendanceStatus == AttendanceStatus.Registered)
        {
            AttendanceStatus = AttendanceStatus.NoShow;
            AddDomainEvent(new MemberMarkedNoShowDomainEvent(Id, EkipId, UserId, NoShowReportedCount, utcNow));
        }

        return Result.Success();
    }
}