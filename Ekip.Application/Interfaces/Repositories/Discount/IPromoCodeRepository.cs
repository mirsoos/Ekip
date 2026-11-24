using Ekip.Domain.Entities.Discount;

namespace Ekip.Application.Interfaces.Repositories.Discount;

public interface IPromoCodeRepository
{
    void Add(PromoCode promoCode);
    Task<PromoCode?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PromoCode?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<bool> ExistsByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<bool> TryConsumeAtomicallyAsync(
        Guid promoCodeId,
        Guid userId,
        DateTime utcNow,
        CancellationToken cancellationToken = default);
    Task<bool> ReleaseAtomicallyAsync(
        Guid promoCodeId,
        DateTime utcNow,
        CancellationToken cancellationToken = default);
}