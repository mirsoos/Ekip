using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Billing;
using Ekip.Domain.Enums.Billing;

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