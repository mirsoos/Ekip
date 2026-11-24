namespace Ekip.Application.DTOs.Billing;
public sealed record UserWalletDto(
    Guid WalletId,
    Guid UserId,
    string Currency,
    string? Label,
    bool IsDefault,
    bool IsActive,
    decimal Balance,
    decimal LockedBalance,
    decimal AvailableBalance,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);