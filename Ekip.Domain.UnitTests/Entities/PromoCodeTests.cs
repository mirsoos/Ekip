using Ekip.Domain.Entities.Discount;
using Ekip.Domain.Errors.Discount;
using Ekip.Domain.Events.Discount;
using Ekip.Domain.Results;
using Ekip.Domain.UnitTests.Helpers;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class PromoCodeTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Expiry = UtcNow.AddDays(7);

    [Fact]
    public void Create_Should_Normalize_Code_Round_MaxDiscount_And_Emit_Event()
    {
        Assert.Throws<ArgumentException>(() =>
            PromoCode.Create("NOWRUZ", 20, 10, Expiry, UtcNow, targetUserId: Guid.Empty));

        var targetUserId = Guid.CreateVersion7();
        var promo = ResultAssert.Success(PromoCode.Create(
            "  nowruz_1406-vip  ",
            discountPercent: 25,
            maxUses: 1,
            expiresAtUtc: Expiry,
            utcNow: UtcNow,
            maxDiscountAmount: 150_000.556m,
            targetUserId: targetUserId));

        Assert.Equal("NOWRUZ_1406-VIP", promo.Code);
        Assert.Equal(25, promo.DiscountPercent);
        Assert.Equal(150_000.56m, promo.MaxDiscountAmount);
        Assert.Equal(1, promo.MaxUses);
        Assert.Equal(0, promo.UsedCount);
        Assert.Equal(targetUserId, promo.TargetUserId);
        Assert.True(promo.IsActive);
        Assert.True(promo.IsValidAt(UtcNow));
        ResultAssert.HasDomainEvent<PromoCodeCreatedDomainEvent>(promo);
    }

    [Fact]
    public void Create_Should_Validate_All_Boundaries_And_Aggregate_Errors()
    {
        ResultAssert.Failure(PromoCode.Create("ab", 10, 5, Expiry, UtcNow), DiscountErrors.InvalidPromoCode);
        ResultAssert.Failure(PromoCode.Create(new string('A', 51), 10, 5, Expiry, UtcNow), DiscountErrors.InvalidPromoCode);
        ResultAssert.Failure(PromoCode.Create("BAD@CODE!", 10, 5, Expiry, UtcNow), DiscountErrors.InvalidPromoCode);

        ResultAssert.Failure(PromoCode.Create("VALID10", 0, 5, Expiry, UtcNow), DiscountErrors.InvalidDiscountPercent);
        ResultAssert.Failure(PromoCode.Create("VALID10", 101, 5, Expiry, UtcNow), DiscountErrors.InvalidDiscountPercent);

        ResultAssert.Failure(PromoCode.Create("VALID10", 10, 5, Expiry, UtcNow, maxDiscountAmount: 0m), DiscountErrors.InvalidMaxDiscountAmount);
        ResultAssert.Failure(PromoCode.Create("VALID10", 10, 0, Expiry, UtcNow), DiscountErrors.InvalidMaxUses);
        ResultAssert.Failure(PromoCode.Create("VALID10", 10, 5, UtcNow, UtcNow), DiscountErrors.ExpiryMustBeInFuture);

        var allInvalid = PromoCode.Create("x!", 0, 0, UtcNow, UtcNow, maxDiscountAmount: -10m);
        var validationError = Assert.IsType<ValidationError>(allInvalid.Error);
        Assert.Equal(5, validationError.Errors.Length);
    }

    [Fact]
    public void CalculateDiscountAmount_Should_Apply_Percentage_Cap_And_Floor()
    {
        var cappedPromo = ResultAssert.Success(PromoCode.Create(
            "CAP50", discountPercent: 50, maxUses: 10, expiresAtUtc: Expiry, utcNow: UtcNow, maxDiscountAmount: 100_000m));

        ResultAssert.Failure(cappedPromo.CalculateDiscountAmount(-1m), DiscountErrors.InvalidOriginalPrice);
        Assert.Equal(0m, ResultAssert.Success(cappedPromo.CalculateDiscountAmount(0m)));

        // 50% of 120,000 = 60,000 (below 100,000 cap)
        Assert.Equal(60_000m, ResultAssert.Success(cappedPromo.CalculateDiscountAmount(120_000m)));

        // 50% of 300,000 = 150,000 (capped at 100,000)
        Assert.Equal(100_000m, ResultAssert.Success(cappedPromo.CalculateDiscountAmount(300_000m)));
    }

    [Fact]
    public void TryConsume_ValidateForUser_And_Deactivate_Should_Enforce_Eligibility_Expiry_And_Quota()
    {
        var ownerUser = Guid.CreateVersion7();
        var otherUser = Guid.CreateVersion7();

        var promo = ResultAssert.Success(PromoCode.Create(
            "GIFT100", discountPercent: 100, maxUses: 1, expiresAtUtc: Expiry, utcNow: UtcNow, targetUserId: ownerUser));

        Assert.Throws<ArgumentException>(() => promo.ValidateForUser(Guid.Empty, UtcNow));

        // Other user is rejected
        ResultAssert.Failure(promo.TryConsume(otherUser, UtcNow.AddMinutes(1)), DiscountErrors.NotEligibleForPromoCode);

        // Expired timestamp is rejected
        ResultAssert.Failure(promo.TryConsume(ownerUser, Expiry), DiscountErrors.PromoCodeExpired);

        // Valid consumption by target user succeeds
        ResultAssert.Success(promo.TryConsume(ownerUser, UtcNow.AddMinutes(5)));
        Assert.Equal(1, promo.UsedCount);
        Assert.False(promo.IsValidAt(UtcNow.AddMinutes(6)));
        ResultAssert.HasDomainEvent<PromoCodeConsumedDomainEvent>(promo);

        // Second consumption fails with UsageLimitReached
        ResultAssert.Failure(promo.TryConsume(ownerUser, UtcNow.AddMinutes(6)), DiscountErrors.PromoCodeUsageLimitReached);

        // Deactivated promo fails with PromoCodeInactive
        promo.Deactivate(UtcNow.AddMinutes(7));
        Assert.False(promo.IsActive);
        ResultAssert.Failure(promo.ValidateForUser(ownerUser, UtcNow.AddMinutes(7)), DiscountErrors.PromoCodeInactive);
    }
}