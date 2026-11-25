using Ekip.Api.Grpc.Discount;
using Ekip.Api.Grpc.Notification;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Discount;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Errors.Discount;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.IntegrationTests.Features.Discount;

[Collection("IntegrationTests")]
public sealed class PromoCodeTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task ConsumePromoCode_HighConcurrencyRaceForLimitedQuota_ShouldAllowExactMaxUsesWithZeroOverRedemption()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var promoClient = new PromoCodeGrpc.PromoCodeGrpcClient(channel);

        const int maxUses = 3;
        const int totalContenders = 20;
        var code = $"FLASH_{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        var createRes = await promoClient.CreatePromoCodeAsync(new CreatePromoCodeGrpcRequest
        {
            Code = $"  {code.ToLowerInvariant()}  ",
            DiscountPercent = 30,
            MaxUses = maxUses,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(5).ToString("O"),
            MaxDiscountAmount = 100_000
        });
        var promoId = Guid.Parse(createRes.PromoCodeId);

        var contenderIds = new List<Guid>(totalContenders);
        for (var i = 0; i < totalContenders; i++)
        {
            contenderIds.Add(await RegisterTestUserAsync(userClient, $"promo_race_{i}"));
        }

        // Fire 20 concurrent ConsumePromoCode requests competing for only 3 remaining slots
        var tasks = contenderIds.Select(async userId =>
        {
            try
            {
                var res = await promoClient.ConsumePromoCodeAsync(new ConsumePromoCodeGrpcRequest
                {
                    UserId = userId.ToString("D"),
                    Code = code,
                    OriginalPrice = 500_000
                });

                // 30% of 500,000 = 150,000 => capped at MaxDiscountAmount (100,000)
                Assert.Equal(100_000, res.DiscountAmount);
                Assert.Equal(400_000, res.FinalPayablePrice);
                return true;
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
            {
                AssertRpcError(ex, StatusCode.FailedPrecondition, DiscountErrors.PromoCodeUsageLimitReached.Code);
                return false;
            }
        });

        var outcomes = await Task.WhenAll(tasks);

        Assert.Equal(maxUses, outcomes.Count(succeeded => succeeded));
        Assert.Equal(totalContenders - maxUses, outcomes.Count(succeeded => !succeeded));

        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var dbPromo = await db.Set<PromoCode>().SingleAsync(p => p.Id == promoId);
        Assert.Equal(maxUses, dbPromo.UsedCount);
        Assert.Equal(code, dbPromo.Code);

        // Public promo code (TargetUserId == null) must NOT generate any gift notification
        var giftNotifCount = await db.Set<NotificationEntity>()
            .CountAsync(n => n.ReferenceEntityId == promoId);
        Assert.Equal(0, giftNotifCount);
    }

    [Fact]
    public async Task ExclusivePromoCode_Validation_Calculation_GiftNotification_And_SecurityGuards_ShouldWorkEndToEnd()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var promoClient = new PromoCodeGrpc.PromoCodeGrpcClient(channel);
        var notifClient = new NotificationGrpc.NotificationGrpcClient(channel);

        var (vipUser, vipToken) = await RegisterAndLoginTestUserAsync(userClient, "promo_vip");
        var intruder = await RegisterTestUserAsync(userClient, "promo_intruder");
        var code = $"VIP_{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        var createRes = await promoClient.CreatePromoCodeAsync(new CreatePromoCodeGrpcRequest
        {
            Code = code,
            DiscountPercent = 25,
            MaxUses = 2,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(3).ToString("O"),
            MaxDiscountAmount = 100_000,
            TargetUserId = vipUser.ToString("D")
        });
        var promoId = Guid.Parse(createRes.PromoCodeId);

        // 1. Event-driven PromoCodeCreatedNotificationConsumer delivers gift notification to vipUser
        // 1. Event-driven PromoCodeCreatedNotificationConsumer delivers gift notification to vipUser
        var giftNotifDelivered = await WaitUntilAsync(async () =>
        {
            var list = await notifClient.GetUserNotificationsAsync(
                new GetUserNotificationsGrpcRequest { UnreadOnly = true },
                headers: AuthHeaders(vipToken));
            return list.Items.Any(n =>
                n.Type == (int)NotificationType.PromoCodeGiftReceived &&
                n.ReferenceEntityId == promoId.ToString("D"));
        }, TimeSpan.FromSeconds(10));

        Assert.True(giftNotifDelivered, "PromoCodeCreatedNotificationConsumer did not deliver gift notification.");

        // 2. Duplicate code (case-insensitive with whitespace) must fail with Conflict
        var dupEx = await Assert.ThrowsAsync<RpcException>(() =>
            promoClient.CreatePromoCodeAsync(new CreatePromoCodeGrpcRequest
            {
                Code = $"  {code.ToLowerInvariant()}  ",
                DiscountPercent = 10,
                MaxUses = 5,
                ExpiresAtUtc = DateTime.UtcNow.AddDays(1).ToString("O")
            }).ResponseAsync);
        AssertRpcError(dupEx, StatusCode.FailedPrecondition, DiscountErrors.DuplicatePromoCode.Code);

        // 3. ValidatePromoCode (Dapper Read path): below cap (200k -> 50k) and above cap (600k -> 100k)
        var previewBelowCap = await promoClient.ValidatePromoCodeAsync(new ValidatePromoCodeGrpcRequest
        {
            UserId = vipUser.ToString("D"),
            Code = code.ToLowerInvariant(),
            OriginalPrice = 200_000
        });
        Assert.Equal(50_000, previewBelowCap.DiscountAmount);
        Assert.Equal(150_000, previewBelowCap.FinalPayablePrice);

        var previewAboveCap = await promoClient.ValidatePromoCodeAsync(new ValidatePromoCodeGrpcRequest
        {
            UserId = vipUser.ToString("D"),
            Code = code,
            OriginalPrice = 600_000
        });
        Assert.Equal(100_000, previewAboveCap.DiscountAmount);
        Assert.Equal(500_000, previewAboveCap.FinalPayablePrice);

        // 4. Non-target user is forbidden on both Validate and Consume
        var intruderValidateEx = await Assert.ThrowsAsync<RpcException>(() =>
            promoClient.ValidatePromoCodeAsync(new ValidatePromoCodeGrpcRequest
            {
                UserId = intruder.ToString("D"),
                Code = code,
                OriginalPrice = 200_000
            }).ResponseAsync);
        AssertRpcError(intruderValidateEx, StatusCode.PermissionDenied, DiscountErrors.NotEligibleForPromoCode.Code);

        var intruderConsumeEx = await Assert.ThrowsAsync<RpcException>(() =>
            promoClient.ConsumePromoCodeAsync(new ConsumePromoCodeGrpcRequest
            {
                UserId = intruder.ToString("D"),
                Code = code,
                OriginalPrice = 200_000
            }).ResponseAsync);
        AssertRpcError(intruderConsumeEx, StatusCode.PermissionDenied, DiscountErrors.NotEligibleForPromoCode.Code);

        // 5. Deactivating promo code immediately blocks consumption
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var entity = await db.Set<PromoCode>().SingleAsync(p => p.Id == promoId);
            entity.Deactivate(DateTime.UtcNow);
            await db.SaveChangesAsync();
        }

        var inactiveEx = await Assert.ThrowsAsync<RpcException>(() =>
            promoClient.ConsumePromoCodeAsync(new ConsumePromoCodeGrpcRequest
            {
                UserId = vipUser.ToString("D"),
                Code = code,
                OriginalPrice = 200_000
            }).ResponseAsync);
        AssertRpcError(inactiveEx, StatusCode.FailedPrecondition, DiscountErrors.PromoCodeInactive.Code);

        // 6. Validation guards: NaN/Infinity price, past expiry, unknown code
        var nanEx = await Assert.ThrowsAsync<RpcException>(() =>
            promoClient.ValidatePromoCodeAsync(new ValidatePromoCodeGrpcRequest
            {
                UserId = vipUser.ToString("D"),
                Code = code,
                OriginalPrice = double.NaN
            }).ResponseAsync);
        AssertRpcError(nanEx, StatusCode.InvalidArgument, DiscountErrors.InvalidOriginalPrice.Code);

        var pastExpiryEx = await Assert.ThrowsAsync<RpcException>(() =>
            promoClient.CreatePromoCodeAsync(new CreatePromoCodeGrpcRequest
            {
                Code = $"PAST_{Guid.NewGuid().ToString("N")[..6]}",
                DiscountPercent = 15,
                MaxUses = 1,
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-5).ToString("O")
            }).ResponseAsync);
        AssertRpcError(pastExpiryEx, StatusCode.InvalidArgument, DiscountErrors.ExpiryMustBeInFuture.Code);

        var notFoundEx = await Assert.ThrowsAsync<RpcException>(() =>
            promoClient.ValidatePromoCodeAsync(new ValidatePromoCodeGrpcRequest
            {
                UserId = vipUser.ToString("D"),
                Code = "NON_EXISTENT_CODE_999",
                OriginalPrice = 100_000
            }).ResponseAsync);
        AssertRpcError(notFoundEx, StatusCode.NotFound, DiscountErrors.PromoCodeNotFound.Code);
    }
}