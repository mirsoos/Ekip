using Ekip.Api.Grpc.Billing;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Features.Billing.Commands.ActivateWallet;
using Ekip.Application.Features.Billing.Commands.AdminAdjustWallet;
using Ekip.Application.Features.Billing.Commands.CreateWallet;
using Ekip.Application.Features.Billing.Commands.DeactivateWallet;
using Ekip.Application.Features.Billing.Commands.InitiatePayment;
using Ekip.Application.Features.Billing.Commands.RefundPayment;
using Ekip.Application.Features.Billing.Commands.UpdateWalletSettings;
using Ekip.Application.Features.Billing.Commands.VerifyPayment;
using Ekip.Application.Features.Billing.Queries.GetMySubscription;
using Ekip.Application.Features.Billing.Queries.GetSubscriptionPlans;
using Ekip.Application.Features.Billing.Queries.GetUserPaymentHistory;
using Ekip.Application.Features.Billing.Queries.GetUserWallets;
using Ekip.Application.Features.Billing.Queries.GetWalletLedger;
using Ekip.Domain.Enums.Billing;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

public sealed class BillingGrpcService(ISender sender) : BillingGrpc.BillingGrpcBase
{
    [Authorize]
    public override async Task<CreateWalletGrpcResponse> CreateWallet(
        CreateWalletGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var command = new CreateWalletCommand(
            UserId: userId,
            Currency: request.Currency,
            Label: request.HasLabel ? request.Label : null,
            IsDefault: request.IsDefault);

        var result = await sender.Send(command, context.CancellationToken);
        var walletId = result.GetValueOrThrowRpc();

        return new CreateWalletGrpcResponse { WalletId = walletId.ToString("D") };
    }

    [Authorize]
    public override async Task<BillingOperationGrpcResponse> UpdateWalletSettings(
        UpdateWalletSettingsGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var walletId = Guid.TryParse(request.WalletId, out var parsed) ? parsed : Guid.Empty;

        var patch = request.Patch ?? throw PatchMask.Invalid("Missing patch.");
        var mask = new PatchMask(request.UpdateMask,
            "label", "is_default");
        var command = new UpdateWalletSettingsCommand(
            UserId: context.GetAuthenticatedUserId(),
            WalletId: walletId,
            Label: mask.Read<string?>("label", patch.HasLabel, patch.Label, nullable: true),
            IsDefault: mask.Read<bool>("is_default", patch.HasIsDefault, patch.IsDefault));
        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new BillingOperationGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<BillingOperationGrpcResponse> DeactivateWallet(
        WalletIdGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var walletId = Guid.TryParse(request.WalletId, out var parsed) ? parsed : Guid.Empty;

        var result = await sender.Send(new DeactivateWalletCommand(userId, walletId), context.CancellationToken);
        result.EnsureSuccess();

        return new BillingOperationGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<BillingOperationGrpcResponse> ActivateWallet(
        WalletIdGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var walletId = Guid.TryParse(request.WalletId, out var parsed) ? parsed : Guid.Empty;

        var result = await sender.Send(new ActivateWalletCommand(userId, walletId), context.CancellationToken);
        result.EnsureSuccess();

        return new BillingOperationGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<GetMyWalletsGrpcResponse> GetMyWallets(
        GetMyWalletsGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var result = await sender.Send(
            new GetUserWalletsQuery(userId, request.IncludeInactive),
            context.CancellationToken);

        var wallets = result.GetValueOrThrowRpc();
        var response = new GetMyWalletsGrpcResponse();

        foreach (var w in wallets)
        {
            var dto = new UserWalletGrpcDto
            {
                WalletId = w.WalletId.ToString("D"),
                UserId = w.UserId.ToString("D"),
                Currency = w.Currency,
                IsDefault = w.IsDefault,
                IsActive = w.IsActive,
                Balance = (double)w.Balance,
                LockedBalance = (double)w.LockedBalance,
                AvailableBalance = (double)w.AvailableBalance,
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(w.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (w.Label is not null)
                dto.Label = w.Label;

            if (w.UpdatedAtUtc.HasValue)
                dto.UpdatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(w.UpdatedAtUtc.Value, DateTimeKind.Utc));

            response.Items.Add(dto);
        }

        return response;
    }

    [Authorize]
    public override async Task<GetWalletLedgerGrpcResponse> GetWalletLedger(
        GetWalletLedgerGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var walletId = Guid.TryParse(request.WalletId, out var parsed) ? parsed : Guid.Empty;

        var query = new GetWalletLedgerQuery(
            UserId: userId,
            WalletId: walletId,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.PageSize);

        var result = await sender.Send(query, context.CancellationToken);
        var page = result.GetValueOrThrowRpc();

        var response = new GetWalletLedgerGrpcResponse { HasMore = page.HasMore };
        if (page.NextCursor is not null)
            response.NextCursor = page.NextCursor;

        foreach (var item in page.Items)
        {
            var dto = new WalletLedgerItemGrpcDto
            {
                Id = item.Id.ToString("D"),
                WalletId = item.WalletId.ToString("D"),
                Type = (int)item.Type,
                AmountDelta = (double)item.AmountDelta,
                BalanceAfter = (double)item.BalanceAfter,
                Currency = item.Currency,
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (item.ReferenceEntityId.HasValue)
                dto.ReferenceEntityId = item.ReferenceEntityId.Value.ToString("D");

            if (item.Description is not null)
                dto.Description = item.Description;

            response.Items.Add(dto);
        }

        return response;
    }

    [Authorize]
    public override async Task<InitiatePaymentGrpcResponse> InitiatePayment(
        InitiatePaymentGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey) ? parsedKey : Guid.Empty;
        var referenceEntityId = Guid.TryParse(request.ReferenceEntityId, out var parsedRef) ? parsedRef : Guid.Empty;

        Guid? walletId = null;
        if (request.HasWalletId && !string.IsNullOrWhiteSpace(request.WalletId))
            walletId = Guid.TryParse(request.WalletId, out var parsedWallet) ? parsedWallet : Guid.Empty;

        var httpRequest = context.GetHttpContext().Request;
        var callbackBaseUrl = $"{httpRequest.Scheme}://{httpRequest.Host}";

        var command = new InitiatePaymentCommand(
            IdempotencyKey: idempotencyKey,
            UserId: userId,
            Purpose: (PaymentPurpose)request.Purpose,
            ReferenceEntityId: referenceEntityId,
            Gateway: (PaymentGateway)request.Gateway,
            WalletId: walletId,
            TopUpAmount: request.HasTopUpAmount ? (decimal)request.TopUpAmount : null,
            PromoCode: request.HasPromoCode ? request.PromoCode : null,
            UseWalletBalance: request.UseWalletBalance,
            RequestedWalletAmount: request.HasRequestedWalletAmount ? (decimal)request.RequestedWalletAmount : null,
            CallbackBaseUrl: callbackBaseUrl);

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        var response = new InitiatePaymentGrpcResponse
        {
            PaymentId = dto.PaymentId.ToString("D"),
            Status = (int)dto.Status,
            Gateway = (int)dto.Gateway,
            BaseAmount = (double)dto.BaseAmount,
            DiscountAmount = (double)dto.DiscountAmount,
            WalletAmountUsed = (double)dto.WalletAmountUsed,
            GatewayPayableAmount = (double)dto.GatewayPayableAmount,
            Currency = dto.Currency
        };

        if (dto.AuthorityOrToken is not null)
            response.AuthorityOrToken = dto.AuthorityOrToken;

        if (dto.PaymentUrl is not null)
            response.PaymentUrl = dto.PaymentUrl;

        if (dto.ExpiresAtUtc.HasValue)
            response.ExpiresAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.ExpiresAtUtc.Value, DateTimeKind.Utc));

        return response;
    }

    [Authorize]
    public override async Task<VerifyPaymentGrpcResponse> VerifyPayment(
        VerifyPaymentGrpcRequest request,
        ServerCallContext context)
    {
        var command = new VerifyPaymentCommand(
            AuthorityOrToken: request.AuthorityOrToken,
            IsGatewayStatusOk: request.IsGatewayStatusOk);

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        var response = new VerifyPaymentGrpcResponse
        {
            PaymentId = dto.PaymentId.ToString("D"),
            Status = (int)dto.Status
        };

        if (dto.ReferenceId is not null)
            response.ReferenceId = dto.ReferenceId;

        if (dto.FailureReason is not null)
            response.FailureReason = dto.FailureReason;

        if (dto.PaidAtUtc.HasValue)
            response.PaidAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.PaidAtUtc.Value, DateTimeKind.Utc));

        return response;
    }

    [Authorize]
    public override async Task<GetMyPaymentHistoryGrpcResponse> GetMyPaymentHistory(
        GetMyPaymentHistoryGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var query = new GetUserPaymentHistoryQuery(
            UserId: userId,
            Status: request.HasStatus ? (PaymentStatus)request.Status : null,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.PageSize);

        var result = await sender.Send(query, context.CancellationToken);
        var page = result.GetValueOrThrowRpc();

        var response = new GetMyPaymentHistoryGrpcResponse { HasMore = page.HasMore };
        if (page.NextCursor is not null)
            response.NextCursor = page.NextCursor;

        foreach (var item in page.Items)
        {
            var dto = new PaymentTransactionGrpcDto
            {
                PaymentId = item.PaymentId.ToString("D"),
                UserId = item.UserId.ToString("D"),
                Purpose = (int)item.Purpose,
                ReferenceEntityId = item.ReferenceEntityId.ToString("D"),
                BaseAmount = (double)item.BaseAmount,
                DiscountAmount = (double)item.DiscountAmount,
                WalletAmountUsed = (double)item.WalletAmountUsed,
                GatewayPayableAmount = (double)item.GatewayPayableAmount,
                Currency = item.Currency,
                Gateway = (int)item.Gateway,
                Status = (int)item.Status,
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (item.WalletId.HasValue)
                dto.WalletId = item.WalletId.Value.ToString("D");

            if (item.PromoCodeId.HasValue)
                dto.PromoCodeId = item.PromoCodeId.Value.ToString("D");

            if (item.AuthorityOrToken is not null)
                dto.AuthorityOrToken = item.AuthorityOrToken;

            if (item.ReferenceId is not null)
                dto.ReferenceId = item.ReferenceId;

            if (item.FailureReason is not null)
                dto.FailureReason = item.FailureReason;

            if (item.ExpiresAtUtc.HasValue)
                dto.ExpiresAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.ExpiresAtUtc.Value, DateTimeKind.Utc));

            if (item.PaidAtUtc.HasValue)
                dto.PaidAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.PaidAtUtc.Value, DateTimeKind.Utc));

            if (item.RefundedAtUtc.HasValue)
                dto.RefundedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.RefundedAtUtc.Value, DateTimeKind.Utc));

            response.Items.Add(dto);
        }

        return response;
    }

    [Authorize(Policy = AdminAuthConstants.CommercialOrAbovePolicy)]
    public override async Task<AdminAdjustWalletGrpcResponse> AdminAdjustWallet(
         AdminAdjustWalletGrpcRequest request,
         ServerCallContext context)
    {
        var adminId = context.GetAuthenticatedUserId();
        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey) ? parsedKey : Guid.Empty;
        var walletId = Guid.TryParse(request.WalletId, out var parsedWallet) ? parsedWallet : Guid.Empty;

        var command = new AdminAdjustWalletCommand(
            IdempotencyKey: idempotencyKey,
            AdminId: adminId,
            WalletId: walletId,
            AmountDelta: (decimal)request.AmountDelta,
            Description: request.Description);

        var result = await sender.Send(command, context.CancellationToken);
        var balanceAfter = result.GetValueOrThrowRpc();

        return new AdminAdjustWalletGrpcResponse { BalanceAfter = (double)balanceAfter };
    }

    [Authorize(Policy = AdminAuthConstants.CommercialOrAbovePolicy)]
    public override async Task<RefundPaymentGrpcResponse> RefundPayment(
        RefundPaymentGrpcRequest request,
        ServerCallContext context)
    {
        var adminId = context.GetAuthenticatedUserId();
        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey) ? parsedKey : Guid.Empty;
        var paymentId = Guid.TryParse(request.PaymentId, out var parsedPayment) ? parsedPayment : Guid.Empty;

        var command = new RefundPaymentCommand(
            IdempotencyKey: idempotencyKey,
            AdminId: adminId,
            PaymentId: paymentId,
            Description: request.HasDescription ? request.Description : null);

        var result = await sender.Send(command, context.CancellationToken);
        var refundedAmount = result.GetValueOrThrowRpc();

        return new RefundPaymentGrpcResponse { RefundedAmount = (double)refundedAmount };
    }

    [Authorize]
    public override async Task<GetSubscriptionPlansGrpcResponse> GetSubscriptionPlans(
        GetSubscriptionPlansGrpcRequest request,
        ServerCallContext context)
    {
        var result = await sender.Send(new GetSubscriptionPlansQuery(), context.CancellationToken);
        var plans = result.GetValueOrThrowRpc();

        var response = new GetSubscriptionPlansGrpcResponse();
        foreach (var plan in plans)
        {
            response.Items.Add(new SubscriptionPlanGrpcDto
            {
                PlanId = plan.PlanId.ToString("D"),
                Code = plan.Code,
                Title = plan.Title,
                PriceAmount = (double)plan.PriceAmount,
                PriceCurrency = plan.PriceCurrency,
                DurationDays = plan.DurationDays,
                Entitlements = MapEntitlements(plan.Entitlements),
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(plan.CreatedAtUtc, DateTimeKind.Utc))
            });
        }

        return response;
    }

    [Authorize]
    public override async Task<GetMySubscriptionGrpcResponse> GetMySubscription(
        GetMySubscriptionGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var result = await sender.Send(new GetMySubscriptionQuery(userId), context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        if (!dto.HasSubscription || dto.Subscription is null)
            return new GetMySubscriptionGrpcResponse { HasSubscription = false };

        var sub = dto.Subscription;
        var response = new GetMySubscriptionGrpcResponse
        {
            HasSubscription = true,
            PlanId = sub.PlanId.ToString("D"),
            PlanCode = sub.PlanCode,
            PlanTitle = sub.PlanTitle,
            PriceAmount = (double)sub.PriceAmount,
            PriceCurrency = sub.PriceCurrency,
            DurationDays = sub.DurationDays,
            StartsAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(sub.StartsAtUtc, DateTimeKind.Utc)),
            IsActive = sub.IsActive,
            Entitlements = MapEntitlements(sub.Entitlements),
            AiQuotaUsed = sub.AiQuotaUsed,
            AiQuotaLimit = sub.AiQuotaLimit
        };

        if (sub.ExpiresAtUtc.HasValue)
            response.ExpiresAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(sub.ExpiresAtUtc.Value, DateTimeKind.Utc));

        if (sub.AiQuotaResetAtUtc.HasValue)
            response.AiQuotaResetAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(sub.AiQuotaResetAtUtc.Value, DateTimeKind.Utc));

        return response;
    }

    private static PlanEntitlementsGrpcDto MapEntitlements(PlanEntitlementsDto entitlements)
    {
        var dto = new PlanEntitlementsGrpcDto
        {
            MaxActiveEkips = entitlements.MaxActiveEkips,
            DailyAiMessagesQuota = entitlements.DailyAiMessagesQuota,
            CanCreateRecurringEkips = entitlements.CanCreateRecurringEkips,
            CanCreateBusinessEkips = entitlements.CanCreateBusinessEkips
        };

        foreach (var (key, value) in entitlements.CustomPerks)
            dto.CustomPerks[key] = value;

        return dto;
    }
}