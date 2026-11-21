using Dapper;
using Ekip.Application.DTOs.Discount;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Discount;

namespace Ekip.Persistence.Queries.Discount;

internal sealed class PromoCodeQueries(ISqlConnectionFactory connectionFactory) : IPromoCodeQueries
{
    private const string GetByCodeSql = """
        SELECT
            id AS Id,
            code AS Code,
            discount_percent AS DiscountPercent,
            max_discount_amount AS MaxDiscountAmount,
            max_uses AS MaxUses,
            used_count AS UsedCount,
            target_user_id AS TargetUserId,
            is_active AS IsActive,
            expires_at_utc AS ExpiresAtUtc
        FROM promo_code
        WHERE code = @Code;
        """;

    public async Task<PromoCodeSnapshotDto?> GetByCodeAsync(
        string code,
        CancellationToken cancellationToken = default)
    {
        var normalized = code.Trim().ToUpperInvariant();
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            GetByCodeSql,
            new { Code = normalized },
            cancellationToken: cancellationToken);

        var row = await connection.QuerySingleOrDefaultAsync<PromoCodeRow>(command);
        if (row is null)
            return null;

        return new PromoCodeSnapshotDto(
            row.Id,
            row.Code,
            row.DiscountPercent,
            row.MaxDiscountAmount,
            row.MaxUses,
            row.UsedCount,
            row.TargetUserId,
            row.IsActive,
            row.ExpiresAtUtc);
    }

    private sealed class PromoCodeRow
    {
        public Guid Id { get; init; }
        public string Code { get; init; } = null!;
        public int DiscountPercent { get; init; }
        public decimal? MaxDiscountAmount { get; init; }
        public int MaxUses { get; init; }
        public int UsedCount { get; init; }
        public Guid? TargetUserId { get; init; }
        public bool IsActive { get; init; }
        public DateTime ExpiresAtUtc { get; init; }
    }
}