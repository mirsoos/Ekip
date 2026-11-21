using Ekip.Application.DTOs.Discount;

namespace Ekip.Application.Interfaces.Queries.Discount;

public interface IPromoCodeQueries
{
    Task<PromoCodeSnapshotDto?> GetByCodeAsync(
        string code,
        CancellationToken cancellationToken = default);
}