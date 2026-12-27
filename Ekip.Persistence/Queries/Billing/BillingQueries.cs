using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Billing;
using Ekip.Domain.Enums.Billing;
using System.Text.Json;

namespace Ekip.Persistence.Queries.Billing;

internal sealed class BillingQueries(ISqlConnectionFactory connectionFactory) : IBillingQueries
{
    private const string GetUserWalletsAllSql = """
        SELECT
            id AS WalletId,
            user_id AS UserId,
            currency AS Currency,
            label AS Label,
            is_default AS IsDefault,
            is_active AS IsActive,
            balance AS Balance,
            locked_balance AS LockedBalance,
            (balance - locked_balance) AS AvailableBalance,
            created_at_utc AS CreatedAtUtc,
            updated_at_utc AS UpdatedAtUtc
        FROM user_wallet
        WHERE user_id = @UserId
        ORDER BY is_default DESC, is_active DESC, created_at_utc ASC;
        """;

    private const string GetUserWalletsActiveOnlySql = """
        SELECT
            id AS WalletId,
            user_id AS UserId,
            currency AS Currency,
            label AS Label,
            is_default AS IsDefault,
            is_active AS IsActive,
            balance AS Balance,
            locked_balance AS LockedBalance,
            (balance - locked_balance) AS AvailableBalance,
            created_at_utc AS CreatedAtUtc,
            updated_at_utc AS UpdatedAtUtc
        FROM user_wallet
        WHERE user_id = @UserId
          AND is_active = TRUE
        ORDER BY is_default DESC, created_at_utc ASC;
        """;

    private const string GetWalletByIdSql = """
        SELECT
            id AS WalletId,
            user_id AS UserId,
            currency AS Currency,
            label AS Label,
            is_default AS IsDefault,
            is_active AS IsActive,
            balance AS Balance,
            locked_balance AS LockedBalance,
            (balance - locked_balance) AS AvailableBalance,
            created_at_utc AS CreatedAtUtc,
            updated_at_utc AS UpdatedAtUtc
        FROM user_wallet
        WHERE id = @WalletId
          AND user_id = @UserId
        LIMIT 1;
        """;

    private const string WalletLedgerBaseSql = """
        SELECT
            id AS Id,
            wallet_id AS WalletId,
            type AS Type,
            amount_delta AS AmountDelta,
            balance_after AS BalanceAfter,
            currency AS Currency,
            reference_entity_id AS ReferenceEntityId,
            description AS Description,
            created_at_utc AS CreatedAtUtc
        FROM wallet_ledger
        WHERE wallet_id = @WalletId
          AND user_id = @UserId
        """;

    private const string WalletLedgerFirstPageSql =
        WalletLedgerBaseSql + "\nORDER BY id DESC\nLIMIT @FetchLimit;";

    private const string WalletLedgerNextPageSql =
        WalletLedgerBaseSql + "\n  AND id < @CursorId\nORDER BY id DESC\nLIMIT @FetchLimit;";

    private const string PaymentHistoryBaseSql = """
        SELECT
            id AS PaymentId,
            user_id AS UserId,
            wallet_id AS WalletId,
            purpose AS Purpose,
            reference_entity_id AS ReferenceEntityId,
            promo_code_id AS PromoCodeId,
            base_amount AS BaseAmount,
            discount_amount AS DiscountAmount,
            wallet_amount_used AS WalletAmountUsed,
            gateway_payable_amount AS GatewayPayableAmount,
            currency AS Currency,
            gateway AS Gateway,
            authority_or_token AS AuthorityOrToken,
            reference_id AS ReferenceId,
            status AS Status,
            failure_reason AS FailureReason,
            expires_at_utc AS ExpiresAtUtc,
            paid_at_utc AS PaidAtUtc,
            refunded_at_utc AS RefundedAtUtc,
            created_at_utc AS CreatedAtUtc
        FROM payment_transaction
        WHERE user_id = @UserId
        """;

    private const string PaymentHistoryOrderSql = "\nORDER BY id DESC\nLIMIT @FetchLimit;";

    private const string PaymentHistoryAllFirstPageSql =
        PaymentHistoryBaseSql + PaymentHistoryOrderSql;

    private const string PaymentHistoryAllNextPageSql =
        PaymentHistoryBaseSql + "\n  AND id < @CursorId" + PaymentHistoryOrderSql;

    private const string PaymentHistoryStatusFirstPageSql =
        PaymentHistoryBaseSql + "\n  AND status = @Status" + PaymentHistoryOrderSql;

    private const string PaymentHistoryStatusNextPageSql =
        PaymentHistoryBaseSql + "\n  AND status = @Status\n  AND id < @CursorId" + PaymentHistoryOrderSql;

    public async Task<IReadOnlyList<UserWalletDto>> GetUserWalletsAsync(
        Guid userId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var sql = includeInactive ? GetUserWalletsAllSql : GetUserWalletsActiveOnlySql;
        var command = new CommandDefinition(sql, new { UserId = userId }, cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<UserWalletDto>(command);

        return rows.AsList();
    }

    public async Task<UserWalletDto?> GetWalletByIdAsync(
        Guid walletId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetWalletByIdSql,
            new { WalletId = walletId, UserId = userId },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<UserWalletDto>(command);
    }

    public async Task<CursorPagedResult<WalletLedgerItemDto>> GetWalletLedgerAsync(
        Guid walletId,
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<WalletLedgerItemDto>.Empty;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var sql = cursorId.HasValue ? WalletLedgerNextPageSql : WalletLedgerFirstPageSql;
        var command = new CommandDefinition(
            sql,
            new
            {
                WalletId = walletId,
                UserId = userId,
                CursorId = cursorId ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<WalletLedgerRow>(command);
        var items = rows.Select(r => new WalletLedgerItemDto(
            r.Id,
            r.WalletId,
            (WalletTransactionType)r.Type,
            r.AmountDelta,
            r.BalanceAfter,
            r.Currency,
            r.ReferenceEntityId,
            r.Description,
            r.CreatedAtUtc)).ToList();

        return CursorPagedResult<WalletLedgerItemDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.Id));
    }

    public async Task<CursorPagedResult<PaymentTransactionDto>> GetUserPaymentHistoryAsync(
        Guid userId,
        PaymentStatus? status,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<PaymentTransactionDto>.Empty;

        var sql = (status.HasValue, cursorId.HasValue) switch
        {
            (false, false) => PaymentHistoryAllFirstPageSql,
            (false, true) => PaymentHistoryAllNextPageSql,
            (true, false) => PaymentHistoryStatusFirstPageSql,
            (true, true) => PaymentHistoryStatusNextPageSql
        };

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                UserId = userId,
                Status = status.HasValue ? (int)status.Value : 0,
                CursorId = cursorId ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<PaymentTransactionRow>(command);
        var items = rows.Select(r => new PaymentTransactionDto(
            r.PaymentId,
            r.UserId,
            r.WalletId,
            (PaymentPurpose)r.Purpose,
            r.ReferenceEntityId,
            r.PromoCodeId,
            r.BaseAmount,
            r.DiscountAmount,
            r.WalletAmountUsed,
            r.GatewayPayableAmount,
            r.Currency,
            (PaymentGateway)r.Gateway,
            r.AuthorityOrToken,
            r.ReferenceId,
            (PaymentStatus)r.Status,
            r.FailureReason,
            r.ExpiresAtUtc,
            r.PaidAtUtc,
            r.RefundedAtUtc,
            r.CreatedAtUtc)).ToList();

        return CursorPagedResult<PaymentTransactionDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.PaymentId));
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const string GetActiveSubscriptionPlansSql = """
        SELECT
            id AS PlanId,
            code AS Code,
            title AS Title,
            price_amount AS PriceAmount,
            price_currency AS PriceCurrency,
            duration_days AS DurationDays,
            entitlements::text AS EntitlementsJson,
            created_at_utc AS CreatedAtUtc
        FROM subscription_plan
        WHERE is_active = TRUE
        ORDER BY price_amount ASC, duration_days ASC, id ASC;
        """;

    private const string GetUserSubscriptionSql = """
        SELECT
            sp.id AS PlanId,
            sp.code AS PlanCode,
            sp.title AS PlanTitle,
            sp.price_amount AS PriceAmount,
            sp.price_currency AS PriceCurrency,
            sp.duration_days AS DurationDays,
            sp.entitlements::text AS EntitlementsJson,
            us.starts_at_utc AS StartsAtUtc,
            us.expires_at_utc AS ExpiresAtUtc,
            us.quota_usage::text AS QuotaUsageJson
        FROM user_subscription us
        INNER JOIN subscription_plan sp ON sp.id = us.subscription_plan_id
        WHERE us.user_id = @UserId
        LIMIT 1;
        """;

    public async Task<IReadOnlyList<SubscriptionPlanDto>> GetActiveSubscriptionPlansAsync(
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var rows = await connection.QueryAsync<SubscriptionPlanRow>(new CommandDefinition(
            GetActiveSubscriptionPlansSql,
            cancellationToken: cancellationToken));

        return rows.Select(r => new SubscriptionPlanDto(
            r.PlanId,
            r.Code,
            r.Title,
            r.PriceAmount,
            r.PriceCurrency,
            r.DurationDays,
            ParseEntitlements(r.EntitlementsJson),
            r.CreatedAtUtc)).ToList();
    }

    public async Task<MySubscriptionDto?> GetUserSubscriptionAsync(
        Guid userId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<UserSubscriptionRow>(new CommandDefinition(
            GetUserSubscriptionSql,
            new { UserId = userId },
            cancellationToken: cancellationToken));

        if (row is null)
            return null;

        var entitlements = ParseEntitlements(row.EntitlementsJson);
        var isActive = row.ExpiresAtUtc is null || row.ExpiresAtUtc.Value > utcNow;

        var aiQuotaUsed = 0;
        var aiQuotaLimit = entitlements.DailyAiMessagesQuota;
        DateTime? aiQuotaResetAtUtc = null;

        if (!string.IsNullOrWhiteSpace(row.QuotaUsageJson))
        {
            var quota = JsonSerializer.Deserialize<QuotaUsageRow>(row.QuotaUsageJson, JsonOptions);
            if (quota is not null)
            {
                aiQuotaLimit = quota.Limit > 0 ? quota.Limit : entitlements.DailyAiMessagesQuota;
                aiQuotaResetAtUtc = quota.ResetAtUtc;
                aiQuotaUsed = quota.ResetAtUtc.HasValue && quota.ResetAtUtc.Value > utcNow
                    ? Math.Max(0, quota.Used)
                    : 0;
            }
        }

        return new MySubscriptionDto(
            row.PlanId,
            row.PlanCode,
            row.PlanTitle,
            row.PriceAmount,
            row.PriceCurrency,
            row.DurationDays,
            row.StartsAtUtc,
            row.ExpiresAtUtc,
            isActive,
            entitlements,
            aiQuotaUsed,
            aiQuotaLimit,
            aiQuotaResetAtUtc);
    }

    private static PlanEntitlementsDto ParseEntitlements(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new PlanEntitlementsDto(0, 0, false, false, new Dictionary<string, string>());

        var parsed = JsonSerializer.Deserialize<EntitlementsRow>(json, JsonOptions);
        if (parsed is null)
            return new PlanEntitlementsDto(0, 0, false, false, new Dictionary<string, string>());

        return new PlanEntitlementsDto(
            parsed.MaxActiveEkips,
            parsed.DailyAiMessagesQuota,
            parsed.CanCreateRecurringEkips,
            parsed.CanCreateBusinessEkips,
            parsed.CustomPerks ?? new Dictionary<string, string>());
    }

    private sealed class SubscriptionPlanRow
    {
        public Guid PlanId { get; init; }
        public string Code { get; init; } = null!;
        public string Title { get; init; } = null!;
        public decimal PriceAmount { get; init; }
        public string PriceCurrency { get; init; } = null!;
        public int DurationDays { get; init; }
        public string? EntitlementsJson { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }

    private sealed class UserSubscriptionRow
    {
        public Guid PlanId { get; init; }
        public string PlanCode { get; init; } = null!;
        public string PlanTitle { get; init; } = null!;
        public decimal PriceAmount { get; init; }
        public string PriceCurrency { get; init; } = null!;
        public int DurationDays { get; init; }
        public string? EntitlementsJson { get; init; }
        public DateTime StartsAtUtc { get; init; }
        public DateTime? ExpiresAtUtc { get; init; }
        public string? QuotaUsageJson { get; init; }
    }

    private sealed class EntitlementsRow
    {
        public int MaxActiveEkips { get; init; }
        public int DailyAiMessagesQuota { get; init; }
        public bool CanCreateRecurringEkips { get; init; }
        public bool CanCreateBusinessEkips { get; init; }
        public Dictionary<string, string>? CustomPerks { get; init; }
    }

    private sealed class QuotaUsageRow
    {
        public int Used { get; init; }
        public int Limit { get; init; }
        public DateTime? ResetAtUtc { get; init; }
    }

    private sealed class WalletLedgerRow
    {
        public Guid Id { get; init; }
        public Guid WalletId { get; init; }
        public int Type { get; init; }
        public decimal AmountDelta { get; init; }
        public decimal BalanceAfter { get; init; }
        public string Currency { get; init; } = null!;
        public Guid? ReferenceEntityId { get; init; }
        public string? Description { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }

    private sealed class PaymentTransactionRow
    {
        public Guid PaymentId { get; init; }
        public Guid UserId { get; init; }
        public Guid? WalletId { get; init; }
        public int Purpose { get; init; }
        public Guid ReferenceEntityId { get; init; }
        public Guid? PromoCodeId { get; init; }
        public decimal BaseAmount { get; init; }
        public decimal DiscountAmount { get; init; }
        public decimal WalletAmountUsed { get; init; }
        public decimal GatewayPayableAmount { get; init; }
        public string Currency { get; init; } = null!;
        public int Gateway { get; init; }
        public string? AuthorityOrToken { get; init; }
        public string? ReferenceId { get; init; }
        public int Status { get; init; }
        public string? FailureReason { get; init; }
        public DateTime? ExpiresAtUtc { get; init; }
        public DateTime? PaidAtUtc { get; init; }
        public DateTime? RefundedAtUtc { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }
}