using Ekip.Domain.Enums.Ekip;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.EkipApplication;
using Ekip.Domain.Errors.Location;
using Ekip.Domain.Results;
using Ekip.Domain.UnitTests.Helpers;
using Ekip.Domain.ValueObjects.Ekip;

namespace Ekip.Domain.UnitTests.ValueObjects;

public sealed class EkipValueObjectTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void GeoLocation_Create_Should_Round_To_Six_Decimals_And_Accept_Exact_Boundaries()
    {
        var location = ResultAssert.Success(GeoLocation.Create(35.68921234, 51.38909876));
        Assert.Equal(35.689212, location.Latitude);
        Assert.Equal(51.389099, location.Longitude);

        var minBoundary = ResultAssert.Success(GeoLocation.Create(-90.0, -180.0));
        Assert.Equal(-90.0, minBoundary.Latitude);
        Assert.Equal(-180.0, minBoundary.Longitude);

        var maxBoundary = ResultAssert.Success(GeoLocation.Create(90.0, 180.0));
        Assert.Equal(90.0, maxBoundary.Latitude);
        Assert.Equal(180.0, maxBoundary.Longitude);
    }

    [Theory]
    [InlineData(double.NaN, 51.0, true)]
    [InlineData(double.PositiveInfinity, 51.0, true)]
    [InlineData(double.NegativeInfinity, 51.0, true)]
    [InlineData(-90.0001, 51.0, true)]
    [InlineData(90.0001, 51.0, true)]
    [InlineData(35.0, double.NaN, false)]
    [InlineData(35.0, double.PositiveInfinity, false)]
    [InlineData(35.0, double.NegativeInfinity, false)]
    [InlineData(35.0, -180.0001, false)]
    [InlineData(35.0, 180.0001, false)]
    public void GeoLocation_Create_Should_Fail_For_NonFinite_Or_OutOfRange_Single_Coordinate(
        double lat,
        double lon,
        bool expectLatError)
    {
        var result = GeoLocation.Create(lat, lon);

        ResultAssert.Failure(
            result,
            expectLatError ? LocationErrors.InvalidLatitude : LocationErrors.InvalidLongitude);
    }

    [Fact]
    public void GeoLocation_CreateJitteredPoint_At_Pole_Should_Not_Produce_NaN_And_Validate_Offsets()
    {
        var northPole = ResultAssert.Success(GeoLocation.Create(90.0, 0.0));

        var jittered = northPole.CreateJitteredPoint(300, 500);
        Assert.True(double.IsFinite(jittered.Latitude));
        Assert.True(double.IsFinite(jittered.Longitude));
        Assert.InRange(jittered.Latitude, -90.0, 90.0);

        // minOffsetMeters = 0 is valid, negative throws
        var zeroMinJitter = northPole.CreateJitteredPoint(0, 100);
        Assert.True(double.IsFinite(zeroMinJitter.Latitude));

        Assert.Throws<ArgumentOutOfRangeException>(() => northPole.CreateJitteredPoint(-1, 500));
        Assert.Throws<ArgumentOutOfRangeException>(() => northPole.CreateJitteredPoint(300, 300));
        Assert.Throws<ArgumentOutOfRangeException>(() => northPole.CreateJitteredPoint(400, 300));
    }

    [Fact]
    public void GeoLocation_DistanceInMetersTo_Should_Throw_On_Null_And_Compute_Accurate_Haversine()
    {
        var pointA = ResultAssert.Success(GeoLocation.Create(35.6892, 51.3890));
        var pointB = ResultAssert.Success(GeoLocation.Create(35.6992, 51.3890));

        Assert.Throws<ArgumentNullException>(() => pointA.DistanceInMetersTo(null!));
        Assert.Equal(0.0, pointA.DistanceInMetersTo(pointA), precision: 3);
        Assert.InRange(pointA.DistanceInMetersTo(pointB), 1110.0, 1115.0);
    }

    [Fact]
    public void EkipJoinCriteria_CreateDefault_And_Create_Exact_Boundaries_Should_Succeed()
    {
        var def = EkipJoinCriteria.CreateDefault();
        Assert.Equal(EkipTargetGender.Any, def.TargetGender);
        Assert.Equal(3, def.AllowedJoinTypes.Count);
        Assert.False(def.PremiumOnly);
        Assert.False(def.IsAutoAccept);

        var minBounds = ResultAssert.Success(EkipJoinCriteria.Create(
            allowedJoinTypes: [EkipComposition.Solo, EkipComposition.Solo, EkipComposition.Couple],
            targetGender: EkipTargetGender.FemaleOnly,
            minAge: 18,
            maxAge: 18,
            minLevel: 1,
            minPublicScore: 1.0m,
            minHonor: -50,
            premiumOnly: true,
            isAutoAccept: true));

        Assert.Equal(2, minBounds.AllowedJoinTypes.Count);
        Assert.Equal(18, minBounds.MinAge);
        Assert.Equal(18, minBounds.MaxAge);
        Assert.Equal(1, minBounds.MinLevel);
        Assert.Equal(1.0m, minBounds.MinPublicScore);

        var maxBounds = ResultAssert.Success(EkipJoinCriteria.Create(
            allowedJoinTypes: [EkipComposition.Group],
            targetGender: EkipTargetGender.MaleOnly,
            minAge: 120,
            maxAge: 120,
            minLevel: 100,
            minPublicScore: 5.0m));

        Assert.Equal(120, maxBounds.MinAge);
        Assert.Equal(120, maxBounds.MaxAge);
        Assert.Equal(5.0m, maxBounds.MinPublicScore);
    }

    [Fact]
    public void EkipJoinCriteria_Create_Should_Validate_All_Invalid_Inputs_And_Deduplicate_Age_Error()
    {
        ResultAssert.Failure(
            EkipJoinCriteria.Create([EkipComposition.Solo], targetGender: (EkipTargetGender)99),
            EkipErrors.InvalidTargetGender);

        ResultAssert.Failure(
            EkipJoinCriteria.Create(null!),
            EkipErrors.InvalidJoinTypes);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([]),
            EkipErrors.InvalidJoinTypes);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([(EkipComposition)99]),
            EkipErrors.InvalidJoinTypes);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([EkipComposition.Solo], minAge: 17),
            EkipErrors.InvalidAgeRange);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([EkipComposition.Solo], minAge: 121),
            EkipErrors.InvalidAgeRange);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([EkipComposition.Solo], maxAge: 17),
            EkipErrors.InvalidAgeRange);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([EkipComposition.Solo], maxAge: 121),
            EkipErrors.InvalidAgeRange);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([EkipComposition.Solo], minAge: 30, maxAge: 29),
            EkipErrors.InvalidAgeRange);

        // When minAge < 18, maxAge < 18, and minAge > maxAge all fail at once, InvalidAgeRange is added only once
        var multiAgeResult = EkipJoinCriteria.Create([EkipComposition.Solo], minAge: 16, maxAge: 15);
        ResultAssert.Failure(multiAgeResult, EkipErrors.InvalidAgeRange);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([EkipComposition.Solo], minLevel: 0),
            EkipErrors.InvalidLevelCriteria);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([EkipComposition.Solo], minPublicScore: 0.99m),
            EkipErrors.InvalidScoreCriteria);

        ResultAssert.Failure(
            EkipJoinCriteria.Create([EkipComposition.Solo], minPublicScore: 5.01m),
            EkipErrors.InvalidScoreCriteria);
    }

    [Fact]
    public void EkipJoinCriteria_EvaluateApplicant_Should_Enforce_Exact_Boundaries_For_All_Fields()
    {
        var criteria = ResultAssert.Success(EkipJoinCriteria.Create(
            allowedJoinTypes: [EkipComposition.Solo],
            targetGender: EkipTargetGender.MaleOnly,
            minAge: 25,
            maxAge: 30,
            minLevel: 3,
            minPublicScore: 4.0m,
            minHonor: 10,
            premiumOnly: true));

        var exact25Today = new DateOnly(2001, 11, 14);
        var turns25Tomorrow = new DateOnly(2001, 11, 15); // Age 24

        // Exact boundary match succeeds
        ResultAssert.Success(criteria.EvaluateApplicant(
            Gender.Male, exact25Today, level: 3, publicScore: 4.0m, honor: 10, EkipComposition.Solo, UtcNow, isPremium: true));

        // 1 day too young fails MinAge
        ResultAssert.Failure(
            criteria.EvaluateApplicant(Gender.Male, turns25Tomorrow, 3, 4.0m, 10, EkipComposition.Solo, UtcNow, true),
            EkipApplicationErrors.CriteriaUnderMinAge);

        // MaleOnly rejects Female
        ResultAssert.Failure(
            criteria.EvaluateApplicant(Gender.Female, exact25Today, 3, 4.0m, 10, EkipComposition.Solo, UtcNow, true),
            EkipApplicationErrors.CriteriaGenderMismatch);
    }

    [Fact]
    public void EkipJoinCriteria_EvaluateApplicant_Should_Aggregate_All_Seven_Unmet_Criteria()
    {
        var criteria = ResultAssert.Success(EkipJoinCriteria.Create(
            allowedJoinTypes: [EkipComposition.Solo],
            targetGender: EkipTargetGender.FemaleOnly,
            minAge: 22,
            maxAge: 30,
            minLevel: 5,
            minPublicScore: 4.5m,
            minHonor: 20,
            premiumOnly: true));

        var result = criteria.EvaluateApplicant(
            gender: Gender.Male,
            birthDate: new DateOnly(1990, 1, 1), // Age 36 > MaxAge 30
            level: 4,
            publicScore: 4.49m,
            honor: 19,
            joinType: EkipComposition.Couple,
            utcNow: UtcNow,
            isPremium: false);

        Assert.True(result.IsFailure);
        var validationError = Assert.IsType<ValidationError>(result.Error);
        Assert.Equal(7, validationError.Errors.Length);
        Assert.Contains(EkipApplicationErrors.CriteriaGenderMismatch, validationError.Errors);
        Assert.Contains(EkipApplicationErrors.CriteriaJoinTypeNotAllowed, validationError.Errors);
        Assert.Contains(EkipApplicationErrors.CriteriaOverMaxAge, validationError.Errors);
        Assert.Contains(EkipApplicationErrors.CriteriaLevelTooLow, validationError.Errors);
        Assert.Contains(EkipApplicationErrors.CriteriaScoreTooLow, validationError.Errors);
        Assert.Contains(EkipApplicationErrors.CriteriaHonorTooLow, validationError.Errors);
        Assert.Contains(EkipApplicationErrors.CriteriaPremiumRequired, validationError.Errors);
    }
}