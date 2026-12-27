using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Domain.Enums.Billing;

namespace Ekip.Application.Interfaces.Queries.Billing;

public interface IBillingQueries
{
    Task<IReadOnlyList<UserWalletDto>> GetUserWalletsAsync(
        Guid userId,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<UserWalletDto?> GetWalletByIdAsync(
        Guid walletId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<WalletLedgerItemDto>> GetWalletLedgerAsync(
        Guid walletId,
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<PaymentTransactionDto>> GetUserPaymentHistoryAsync(
        Guid userId,
        PaymentStatus? status,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SubscriptionPlanDto>> GetActiveSubscriptionPlansAsync(
        CancellationToken cancellationToken = default);

    Task<MySubscriptionDto?> GetUserSubscriptionAsync(
        Guid userId,
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}