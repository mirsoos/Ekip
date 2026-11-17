using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Results;
using System.Text.Json.Serialization;

namespace Ekip.Domain.ValueObjects.Ekip;

public sealed record EkipJoinCriteria
{
    public EkipTargetGender TargetGender { get; }
    public IReadOnlyCollection<EkipComposition> AllowedJoinTypes { get; }
    public int? MinAge { get; }
    public int? MaxAge { get; }
    public int? MinLevel { get; }
    public decimal? MinPublicScore { get; }
    public int? MinHonor { get; }
    public bool PremiumOnly { get; }
    public bool IsAutoAccept { get; }

    [JsonConstructor]
    internal EkipJoinCriteria(
        EkipTargetGender targetGender,
        IReadOnlyCollection<EkipComposition> allowedJoinTypes,
        int? minAge = null,
        int? maxAge = null,
        int? minLevel = null,
        decimal? minPublicScore = null,
        int? minHonor = null,
        bool premiumOnly = false,
        bool isAutoAccept = false)
    {
        TargetGender = targetGender;
        AllowedJoinTypes = allowedJoinTypes;
        MinAge = minAge;
        MaxAge = maxAge;
        MinLevel = minLevel;
        MinPublicScore = minPublicScore;
        MinHonor = minHonor;
        PremiumOnly = premiumOnly;
        IsAutoAccept = isAutoAccept;
    }

    public static Result<EkipJoinCriteria> Create(
        IReadOnlyCollection<EkipComposition> allowedJoinTypes,
        EkipTargetGender targetGender = EkipTargetGender.Any,
        int? minAge = null,
        int? maxAge = null,
        int? minLevel = null,
        decimal? minPublicScore = null,
        int? minHonor = null,
        bool premiumOnly = false,
        bool isAutoAccept = false)
    {
        List<Error>? errors = null;

        if (!Enum.IsDefined(targetGender))
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidTargetGender);
        }

        if (allowedJoinTypes is null || allowedJoinTypes.Count == 0)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidJoinTypes);
        }
        else if (allowedJoinTypes.Any(t => !Enum.IsDefined(t)))
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidJoinTypes);
        }

        if (minAge.HasValue && minAge.Value is < 18 or > 120)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidAgeRange);
        }

        if (maxAge.HasValue && maxAge.Value is < 18 or > 120)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidAgeRange);
        }

        if (minAge.HasValue && maxAge.HasValue && minAge.Value > maxAge.Value)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidAgeRange);
        }

        if (minLevel.HasValue && minLevel.Value < 1)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidLevelCriteria);
        }

        if (minPublicScore.HasValue && minPublicScore.Value is < 1.0m or > 5.0m)
        {
            errors ??= [];
            errors.Add(EkipErrors.InvalidScoreCriteria);
        }

        if (errors is not null)
        {
            return errors.Count == 1
                ? errors[0]
                : new ValidationError(errors);
        }

        var distinctJoinTypes = allowedJoinTypes!.Distinct().ToList().AsReadOnly();

        return new EkipJoinCriteria(
            targetGender,
            distinctJoinTypes,
            minAge,
            maxAge,
            minLevel,
            minPublicScore,
            minHonor,
            premiumOnly,
            isAutoAccept);
    }

    public Result EvaluateApplicant(
        Gender gender,
        DateOnly birthDate,
        int level,
        decimal publicScore,
        int honor,
        EkipComposition joinType,
        DateTime utcNow,
        bool isPremium = false)
    {
        List<Error>? errors = null;

        if (TargetGender == EkipTargetGender.MaleOnly && gender != Gender.Male)
        {
            errors ??= [];
            errors.Add(EkipApplicationErrors.CriteriaGenderMismatch);
        }
        else if (TargetGender == EkipTargetGender.FemaleOnly && gender != Gender.Female)
        {
            errors ??= [];
            errors.Add(EkipApplicationErrors.CriteriaGenderMismatch);
        }

        if (!AllowedJoinTypes.Contains(joinType))
        {
            errors ??= [];
            errors.Add(EkipApplicationErrors.CriteriaJoinTypeNotAllowed);
        }

        var age = utcNow.Year - birthDate.Year;
        if (birthDate > DateOnly.FromDateTime(utcNow.AddYears(-age)))
            age--;

        if (MinAge.HasValue && age < MinAge.Value)
        {
            errors ??= [];
            errors.Add(EkipApplicationErrors.CriteriaUnderMinAge);
        }

        if (MaxAge.HasValue && age > MaxAge.Value)
        {
            errors ??= [];
            errors.Add(EkipApplicationErrors.CriteriaOverMaxAge);
        }

        if (MinLevel.HasValue && level < MinLevel.Value)
        {
            errors ??= [];
            errors.Add(EkipApplicationErrors.CriteriaLevelTooLow);
        }

        if (MinPublicScore.HasValue && publicScore < MinPublicScore.Value)
        {
            errors ??= [];
            errors.Add(EkipApplicationErrors.CriteriaScoreTooLow);
        }

        if (MinHonor.HasValue && honor < MinHonor.Value)
        {
            errors ??= [];
            errors.Add(EkipApplicationErrors.CriteriaHonorTooLow);
        }

        if (PremiumOnly && !isPremium)
        {
            errors ??= [];
            errors.Add(EkipApplicationErrors.CriteriaPremiumRequired);
        }

        if (errors is not null)
        {
            return errors.Count == 1 ? errors[0] : new ValidationError(errors);
        }

        return Result.Success();
    }

    public static EkipJoinCriteria CreateDefault() =>
        new(
            EkipTargetGender.Any,
            [EkipComposition.Solo, EkipComposition.Couple, EkipComposition.Group],
            minAge: null,
            maxAge: null,
            minLevel: null,
            minPublicScore: null,
            minHonor: null,
            premiumOnly: false,
            isAutoAccept: false);
}