using System.Net;
using Ekip.Api.Grpc.Admin;
using Ekip.Api.Grpc.Billing;
using Ekip.Api.Grpc.User;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.Discount;
using Ekip.Domain.Entities.Subscription;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Enums.User;
using Ekip.Domain.ValueObjects.Subscription;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Billing;

[Collection("IntegrationTests")]
public sealed class BillingTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private async Task<Guid> CreatePaidPlanAsync(decimal priceAmount, string currency)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var plan = SubscriptionPlan.Create(
            code: $"PRO_{Guid.NewGuid():N}"[..16].ToUpperInvariant(),
            title: "Ekip Pro Monthly",
            price: SubscriptionPrice.Create(priceAmount, currency).Value,
            entitlements: PlanEntitlements.Create(
                maxActiveEkips: 10,
                dailyAiMessagesQuota: 100,
                canCreateRecurringEkips: true,
                canCreateBusinessEkips: true).Value,
            durationDays: 30,
            isActive: true).Value;

        db.SubscriptionPlans.Add(plan);
        await db.SaveChangesAsync();
        return plan.Id;
    }

    private async Task<(Guid PromoId, string Code)> CreatePromoCodeAsync(int discountPercent, int maxUses)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var code = $"EKIP{Guid.NewGuid():N}"[..10].ToUpperInvariant();
        var promo = PromoCode.Create(
            code: code,
            discountPercent: discountPercent,
            maxUses: maxUses,
            expiresAtUtc: DateTime.UtcNow.AddDays(7),
            utcNow: DateTime.UtcNow).Value;

        db.PromoCodes.Add(promo);
        await db.SaveChangesAsync();
        return (promo.Id, code);
    }

    [Fact]
    public async Task MultiCurrencyWallets_Lifecycle_DefaultSwitch_DeactivateActivate_And_CurrencyMismatch_ShouldWork()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var billingClient = new BillingGrpc.BillingGrpcClient(channel);

        // Unauthenticated call must fail
        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () =>
            await billingClient.GetMyWalletsAsync(new GetMyWalletsGrpcRequest()));
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        var (user1Id, user1Token) = await RegisterAndLoginTestUserAsync(userClient, "wal_u1");
        var (_, user2Token) = await RegisterAndLoginTestUserAsync(userClient, "wal_u2");
        var (_, commercialToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.CommercialAgent);

        // 1. First wallet auto-becomes default
        var irrResp = await billingClient.CreateWalletAsync(
            new CreateWalletGrpcRequest { Currency = "irr", Label = "Toman Wallet", IsDefault = false },
            headers: AuthHeaders(user1Token));
        var irrWalletId = irrResp.WalletId;

        await billingClient.UpdateWalletSettingsAsync(new UpdateWalletSettingsGrpcRequest
        {
            WalletId = irrWalletId,
            Patch = new WalletSettingsPatch { Label = "Updated label" },
            UpdateMask = new Google.Protobuf.WellKnownTypes.FieldMask { Paths = { "label" } }
        }, AuthHeaders(user1Token), cancellationToken: TestContext.Current.CancellationToken);
        var renamed = await billingClient.GetMyWalletsAsync(new GetMyWalletsGrpcRequest(),
            AuthHeaders(user1Token), cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(renamed.Items.Single().IsDefault);
        Assert.Equal("Updated label", renamed.Items.Single().Label);

        // Duplicate currency rejected
        var dupCurrencyEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await billingClient.CreateWalletAsync(
                new CreateWalletGrpcRequest { Currency = "IRR", Label = "Second IRR" },
                headers: AuthHeaders(user1Token));
        });
        AssertRpcError(dupCurrencyEx, StatusCode.FailedPrecondition, "BILLING.WALLET_ALREADY_EXISTS_FOR_CURRENCY");

        // 2. Second wallet (USD) set as default -> switches default cleanly without DB unique violation
        var usdResp = await billingClient.CreateWalletAsync(
            new CreateWalletGrpcRequest { Currency = "USD", Label = "Travel USD", IsDefault = true },
            headers: AuthHeaders(user1Token));
        var usdWalletId = usdResp.WalletId;

        var myWallets = await billingClient.GetMyWalletsAsync(
            new GetMyWalletsGrpcRequest { IncludeInactive = false },
            headers: AuthHeaders(user1Token));

        Assert.Equal(2, myWallets.Items.Count);
        Assert.Equal(usdWalletId, myWallets.Items[0].WalletId);
        Assert.True(myWallets.Items[0].IsDefault);
        Assert.False(myWallets.Items[1].IsDefault);

        // 3. Deactivate empty USD wallet -> hidden from active list -> Reactivate
        await billingClient.DeactivateWalletAsync(
            new WalletIdGrpcRequest { WalletId = usdWalletId },
            headers: AuthHeaders(user1Token));

        var activeOnly = await billingClient.GetMyWalletsAsync(
            new GetMyWalletsGrpcRequest { IncludeInactive = false },
            headers: AuthHeaders(user1Token));
        Assert.Single(activeOnly.Items);
        Assert.Equal(irrWalletId, activeOnly.Items[0].WalletId);

        var withInactive = await billingClient.GetMyWalletsAsync(
            new GetMyWalletsGrpcRequest { IncludeInactive = true },
            headers: AuthHeaders(user1Token));
        Assert.Equal(2, withInactive.Items.Count);

        await billingClient.ActivateWalletAsync(
            new WalletIdGrpcRequest { WalletId = usdWalletId },
            headers: AuthHeaders(user1Token));

        // 4. Cross-user access denied
        var accessDeniedEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await billingClient.UpdateWalletSettingsAsync(
                new UpdateWalletSettingsGrpcRequest
        {
            WalletId = irrWalletId,
            Patch = new WalletSettingsPatch { Label = "Hacked", IsDefault = false },
            UpdateMask = new Google.Protobuf.WellKnownTypes.FieldMask { Paths = { "label", "is_default" } }
        },
                headers: AuthHeaders(user2Token));
        });
        AssertRpcError(accessDeniedEx, StatusCode.PermissionDenied, "BILLING.WALLET_ACCESS_DENIED");

        // 5. Commercial admin credit + idempotent replay + prevent deactivation of non-zero wallet
        var adjustKey = Guid.CreateVersion7().ToString("D");
        var adj1 = await billingClient.AdminAdjustWalletAsync(new AdminAdjustWalletGrpcRequest
        {
            IdempotencyKey = adjustKey,
            WalletId = irrWalletId,
            AmountDelta = 50000,
            Description = "Welcome credit"
        }, headers: AuthHeaders(commercialToken));
        var adj2 = await billingClient.AdminAdjustWalletAsync(new AdminAdjustWalletGrpcRequest
        {
            IdempotencyKey = adjustKey,
            WalletId = irrWalletId,
            AmountDelta = 50000,
            Description = "Welcome credit"
        }, headers: AuthHeaders(commercialToken));
        Assert.Equal(50000, adj1.BalanceAfter);
        Assert.Equal(50000, adj2.BalanceAfter);

        var nonZeroDeactivateEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await billingClient.DeactivateWalletAsync(
                new WalletIdGrpcRequest { WalletId = irrWalletId },
                headers: AuthHeaders(user1Token));
        });
        AssertRpcError(nonZeroDeactivateEx, StatusCode.FailedPrecondition, "BILLING.WALLET_HAS_NON_ZERO_BALANCE");

        // 6. Currency mismatch when using USD wallet to pay for IRR plan
        var irrPlanId = await CreatePaidPlanAsync(100_000m, "IRR");
        var mismatchEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await billingClient.InitiatePaymentAsync(new InitiatePaymentGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Purpose = (int)PaymentPurpose.SubscriptionPurchase,
                ReferenceEntityId = irrPlanId.ToString("D"),
                Gateway = (int)PaymentGateway.ZarinPal,
                WalletId = usdWalletId,
                UseWalletBalance = true
            }, headers: AuthHeaders(user1Token));
        });
        AssertRpcError(mismatchEx, StatusCode.InvalidArgument, "BILLING.WALLET_CURRENCY_MISMATCH");

        Assert.NotEqual(Guid.Empty, user1Id);
    }

    [Fact]
    public async Task WalletTopUp_ViaRestCallback_And_HybridSubscriptionPurchase_ShouldPreventDoubleSpending_AndActivatePlan()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var billingClient = new BillingGrpc.BillingGrpcClient(channel);

        var (userId, token) = await RegisterAndLoginTestUserAsync(userClient, "hyb_pay");
        var planId = await CreatePaidPlanAsync(100_000m, "IRR");
        var (_, promoCode) = await CreatePromoCodeAsync(discountPercent: 20, maxUses: 2);

        var walletResp = await billingClient.CreateWalletAsync(
            new CreateWalletGrpcRequest { Currency = "IRR", Label = "Main IRR", IsDefault = true },
            headers: AuthHeaders(token));
        var walletId = walletResp.WalletId;

        // 1. Top-up wallet with 30,000 IRR via ZarinPal
        var topUpInit = await billingClient.InitiatePaymentAsync(new InitiatePaymentGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Purpose = (int)PaymentPurpose.WalletTopUp,
            ReferenceEntityId = walletId,
            Gateway = (int)PaymentGateway.ZarinPal,
            TopUpAmount = 30_000
        }, headers: AuthHeaders(token));

        Assert.Equal((int)PaymentStatus.Pending, topUpInit.Status);
        Assert.Equal(30_000, topUpInit.GatewayPayableAmount);
        Assert.True(topUpInit.HasAuthorityOrToken);
        Assert.NotNull(topUpInit.ExpiresAtUtc);

        // 2. Verify top-up through the real REST PaymentCallbackController (no auto redirect)
        using var httpClient = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var callbackResp = await httpClient.GetAsync(
            $"/api/payments/callback/zarinpal?authority={Uri.EscapeDataString(topUpInit.AuthorityOrToken)}&status=OK");

        Assert.Equal(HttpStatusCode.Redirect, callbackResp.StatusCode);
        var redirectUri = callbackResp.Headers.Location?.ToString();
        Assert.NotNull(redirectUri);
        Assert.StartsWith("ekip://payment/result?", redirectUri, StringComparison.Ordinal);
        Assert.Contains("status=succeeded", redirectUri, StringComparison.Ordinal);
        Assert.Contains("referenceId=", redirectUri, StringComparison.Ordinal);

        // Invalid gateway in REST callback returns 400 ProblemDetails
        var badGatewayResp = await httpClient.GetAsync("/api/payments/callback/internalwallet?authority=abc");
        Assert.Equal(HttpStatusCode.BadRequest, badGatewayResp.StatusCode);

        // 3. Initiate HYBRID subscription purchase: 100k - 20k promo = 80k net -> 30k wallet locked + 50k ZarinPal
        var hybridKey = Guid.CreateVersion7().ToString("D");
        var hybridInit = await billingClient.InitiatePaymentAsync(new InitiatePaymentGrpcRequest
        {
            IdempotencyKey = hybridKey,
            Purpose = (int)PaymentPurpose.SubscriptionPurchase,
            ReferenceEntityId = planId.ToString("D"),
            Gateway = (int)PaymentGateway.ZarinPal,
            WalletId = walletId,
            PromoCode = promoCode,
            UseWalletBalance = true
        }, headers: AuthHeaders(token));

        Assert.Equal((int)PaymentStatus.Pending, hybridInit.Status);
        Assert.Equal(100_000, hybridInit.BaseAmount);
        Assert.Equal(20_000, hybridInit.DiscountAmount);
        Assert.Equal(30_000, hybridInit.WalletAmountUsed);
        Assert.Equal(50_000, hybridInit.GatewayPayableAmount);

        // Verify idempotency replay returns the exact same payment
        var hybridReplay = await billingClient.InitiatePaymentAsync(new InitiatePaymentGrpcRequest
        {
            IdempotencyKey = hybridKey,
            Purpose = (int)PaymentPurpose.SubscriptionPurchase,
            ReferenceEntityId = planId.ToString("D"),
            Gateway = (int)PaymentGateway.ZarinPal,
            WalletId = walletId,
            PromoCode = promoCode,
            UseWalletBalance = true
        }, headers: AuthHeaders(token));
        Assert.Equal(hybridInit.PaymentId, hybridReplay.PaymentId);

        // Verify LockedBalance = 30k and AvailableBalance = 0 (Double-Spending Prevention)
        var walletsWhilePending = await billingClient.GetMyWalletsAsync(
            new GetMyWalletsGrpcRequest(),
            headers: AuthHeaders(token));
        var lockedWallet = Assert.Single(walletsWhilePending.Items);
        Assert.Equal(30_000, lockedWallet.Balance);
        Assert.Equal(30_000, lockedWallet.LockedBalance);
        Assert.Equal(0, lockedWallet.AvailableBalance);

        // Attempting a second payment using locked wallet funds must fail immediately
        var doubleSpendEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await billingClient.InitiatePaymentAsync(new InitiatePaymentGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Purpose = (int)PaymentPurpose.SubscriptionPurchase,
                ReferenceEntityId = planId.ToString("D"),
                Gateway = (int)PaymentGateway.InternalWallet,
                WalletId = walletId,
                UseWalletBalance = true
            }, headers: AuthHeaders(token));
        });
        AssertRpcError(doubleSpendEx, StatusCode.FailedPrecondition, "BILLING.INSUFFICIENT_AVAILABLE_BALANCE");

        // 4. Verify hybrid payment via gRPC (and test idempotent second verify)
        var verified1 = await billingClient.VerifyPaymentAsync(new VerifyPaymentGrpcRequest
        {
            AuthorityOrToken = hybridInit.AuthorityOrToken,
            IsGatewayStatusOk = true
        }, headers: AuthHeaders(token));

        var verified2 = await billingClient.VerifyPaymentAsync(new VerifyPaymentGrpcRequest
        {
            AuthorityOrToken = hybridInit.AuthorityOrToken,
            IsGatewayStatusOk = true
        }, headers: AuthHeaders(token));

        Assert.Equal((int)PaymentStatus.Succeeded, verified1.Status);
        Assert.Equal(verified1.ReferenceId, verified2.ReferenceId);

        // Wallet balance and locked balance are now both 0; ledger has 2 entries (+30k TopUp, -30k Deduction)
        var walletsAfter = await billingClient.GetMyWalletsAsync(
            new GetMyWalletsGrpcRequest(),
            headers: AuthHeaders(token));
        Assert.Equal(0, walletsAfter.Items[0].Balance);
        Assert.Equal(0, walletsAfter.Items[0].LockedBalance);

        var ledgerPage1 = await billingClient.GetWalletLedgerAsync(new GetWalletLedgerGrpcRequest
        {
            WalletId = walletId,
            PageSize = 1
        }, headers: AuthHeaders(token));
        Assert.Single(ledgerPage1.Items);
        Assert.True(ledgerPage1.HasMore);
        Assert.Equal((int)WalletTransactionType.PurchaseDeduction, ledgerPage1.Items[0].Type);
        Assert.Equal(-30_000, ledgerPage1.Items[0].AmountDelta);
        Assert.Equal(0, ledgerPage1.Items[0].BalanceAfter);

        var ledgerPage2 = await billingClient.GetWalletLedgerAsync(new GetWalletLedgerGrpcRequest
        {
            WalletId = walletId,
            Cursor = ledgerPage1.NextCursor,
            PageSize = 1
        }, headers: AuthHeaders(token));
        Assert.Single(ledgerPage2.Items);
        Assert.False(ledgerPage2.HasMore);
        Assert.Equal((int)WalletTransactionType.DirectTopUp, ledgerPage2.Items[0].Type);
        Assert.Equal(30_000, ledgerPage2.Items[0].AmountDelta);

        // 5. Wait for Outbox -> RabbitMQ -> PaymentSucceededSubscriptionConsumer & NotificationConsumer
        var planActivated = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.UserSubscriptions.AnyAsync(s => s.UserId == userId && s.SubscriptionPlanId == planId);
        }, TimeSpan.FromSeconds(15));
        Assert.True(planActivated, "Timed out waiting for PaymentSucceededSubscriptionConsumer.");

        var paymentId = Guid.Parse(hybridInit.PaymentId);
        var notifCreated = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.Notifications.AnyAsync(n =>
                n.RecipientId == userId &&
                n.Type == NotificationType.PaymentSucceeded &&
                n.ReferenceEntityId == paymentId);
        }, TimeSpan.FromSeconds(15));
        Assert.True(notifCreated, "Timed out waiting for PaymentSucceededNotificationConsumer.");
    }

    [Fact]
    public async Task HybridPayment_Failure_And_10MinuteExpirationJob_ShouldReleaseLockedFunds_AndPromoCode()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var billingClient = new BillingGrpc.BillingGrpcClient(channel);

        var (_, token) = await RegisterAndLoginTestUserAsync(userClient, "exp_pay");
        var (_, commercialToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.CommercialAgent);
        var planId = await CreatePaidPlanAsync(100_000m, "IRR");
        var (promoId, promoCode) = await CreatePromoCodeAsync(discountPercent: 10, maxUses: 1);

        var walletResp = await billingClient.CreateWalletAsync(
            new CreateWalletGrpcRequest { Currency = "IRR", Label = "IRR", IsDefault = true },
            headers: AuthHeaders(token));
        var walletId = walletResp.WalletId;

        await billingClient.AdminAdjustWalletAsync(new AdminAdjustWalletGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            WalletId = walletId,
            AmountDelta = 50_000,
            Description = "Seed balance"
        }, headers: AuthHeaders(commercialToken));

        // Path A: Gateway failure releases LockedBalance (20k) and PromoCode (UsedCount back to 0)
        var failInit = await billingClient.InitiatePaymentAsync(new InitiatePaymentGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Purpose = (int)PaymentPurpose.SubscriptionPurchase,
            ReferenceEntityId = planId.ToString("D"),
            Gateway = (int)PaymentGateway.Zibal,
            WalletId = walletId,
            PromoCode = promoCode,
            UseWalletBalance = true,
            RequestedWalletAmount = 20_000
        }, headers: AuthHeaders(token));

        var failedVerify = await billingClient.VerifyPaymentAsync(new VerifyPaymentGrpcRequest
        {
            AuthorityOrToken = failInit.AuthorityOrToken,
            IsGatewayStatusOk = false
        }, headers: AuthHeaders(token));

        Assert.Equal((int)PaymentStatus.Failed, failedVerify.Status);

        var walletAfterFail = (await billingClient.GetMyWalletsAsync(new GetMyWalletsGrpcRequest(), headers: AuthHeaders(token))).Items[0];
        Assert.Equal(50_000, walletAfterFail.Balance);
        Assert.Equal(0, walletAfterFail.LockedBalance);
        Assert.Equal(50_000, walletAfterFail.AvailableBalance);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var promo = await db.PromoCodes.AsNoTracking().SingleAsync(p => p.Id == promoId);
            Assert.Equal(0, promo.UsedCount);
        }

        // Path B: 10-minute Expiration Job releases LockedBalance (20k) and PromoCode (UsedCount back to 0)
        var expInit = await billingClient.InitiatePaymentAsync(new InitiatePaymentGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Purpose = (int)PaymentPurpose.SubscriptionPurchase,
            ReferenceEntityId = planId.ToString("D"),
            Gateway = (int)PaymentGateway.Zibal,
            WalletId = walletId,
            PromoCode = promoCode,
            UseWalletBalance = true,
            RequestedWalletAmount = 20_000
        }, headers: AuthHeaders(token));

        var expPaymentId = Guid.Parse(expInit.PaymentId);

        // Simulate 11 minutes passing without callback
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var pastDeadline = DateTime.UtcNow.AddMinutes(-1);
            await db.PaymentTransactions
                .Where(p => p.Id == expPaymentId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.ExpiresAtUtc, pastDeadline));
        }

        int expiredProcessed;
        using (var scope = Factory.Services.CreateScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<IPendingPaymentExpirationProcessor>();
            expiredProcessed = await processor.ProcessExpiredBatchAsync(batchSize: 50);
        }

        Assert.True(expiredProcessed >= 1);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var expiredTx = await db.PaymentTransactions.AsNoTracking().SingleAsync(p => p.Id == expPaymentId);
            Assert.Equal(PaymentStatus.Expired, expiredTx.Status);

            var promo = await db.PromoCodes.AsNoTracking().SingleAsync(p => p.Id == promoId);
            Assert.Equal(0, promo.UsedCount);
        }

        var walletAfterExpire = (await billingClient.GetMyWalletsAsync(new GetMyWalletsGrpcRequest(), headers: AuthHeaders(token))).Items[0];
        Assert.Equal(50_000, walletAfterExpire.Balance);
        Assert.Equal(0, walletAfterExpire.LockedBalance);
        Assert.Equal(50_000, walletAfterExpire.AvailableBalance);
    }

    [Fact]
    public async Task FullInternalWalletPurchase_And_Refund_ShouldCreditWallet_Notify_AndAppearInHistory()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var billingClient = new BillingGrpc.BillingGrpcClient(channel);

        var (userId, token) = await RegisterAndLoginTestUserAsync(userClient, "ref_pay");
        var (_, commercialToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.CommercialAgent);
        var planId = await CreatePaidPlanAsync(80_000m, "IRR");

        var walletResp = await billingClient.CreateWalletAsync(
            new CreateWalletGrpcRequest { Currency = "IRR", Label = "Main", IsDefault = true },
            headers: AuthHeaders(token));
        var walletId = walletResp.WalletId;

        await billingClient.AdminAdjustWalletAsync(new AdminAdjustWalletGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            WalletId = walletId,
            AmountDelta = 100_000,
            Description = "Deposit"
        }, headers: AuthHeaders(commercialToken));

        // 1. Instant 100% InternalWallet purchase
        var purchase = await billingClient.InitiatePaymentAsync(new InitiatePaymentGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Purpose = (int)PaymentPurpose.SubscriptionPurchase,
            ReferenceEntityId = planId.ToString("D"),
            Gateway = (int)PaymentGateway.InternalWallet,
            WalletId = walletId,
            UseWalletBalance = true
        }, headers: AuthHeaders(token));

        Assert.Equal((int)PaymentStatus.Succeeded, purchase.Status);
        Assert.Equal(80_000, purchase.WalletAmountUsed);
        Assert.Equal(0, purchase.GatewayPayableAmount);

        var walletAfterBuy = (await billingClient.GetMyWalletsAsync(new GetMyWalletsGrpcRequest(), headers: AuthHeaders(token))).Items[0];
        Assert.Equal(20_000, walletAfterBuy.Balance);

        // 2. Commercial admin refunds payment -> 80k credited back to wallet
        var refundResp = await billingClient.RefundPaymentAsync(new RefundPaymentGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            PaymentId = purchase.PaymentId,
            Description = "Customer requested refund"
        }, headers: AuthHeaders(commercialToken));
        Assert.Equal(80_000, refundResp.RefundedAmount);

        var walletAfterRefund = (await billingClient.GetMyWalletsAsync(new GetMyWalletsGrpcRequest(), headers: AuthHeaders(token))).Items[0];
        Assert.Equal(100_000, walletAfterRefund.Balance);

        // 3. Payment history filtered by Refunded status
        var history = await billingClient.GetMyPaymentHistoryAsync(new GetMyPaymentHistoryGrpcRequest
        {
            Status = (int)PaymentStatus.Refunded,
            PageSize = 10
        }, headers: AuthHeaders(token));

        var refundedItem = Assert.Single(history.Items);
        Assert.Equal(purchase.PaymentId, refundedItem.PaymentId);
        Assert.Equal((int)PaymentStatus.Refunded, refundedItem.Status);

        // 4. Verify PaymentRefunded notification consumer
        var paymentId = Guid.Parse(purchase.PaymentId);
        var refundNotifCreated = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            return await db.Notifications.AnyAsync(n =>
                n.RecipientId == userId &&
                n.Type == NotificationType.PaymentRefunded &&
                n.ReferenceEntityId == paymentId);
        }, TimeSpan.FromSeconds(15));
        Assert.True(refundNotifCreated, "Timed out waiting for PaymentRefundedNotificationConsumer.");
    }
}