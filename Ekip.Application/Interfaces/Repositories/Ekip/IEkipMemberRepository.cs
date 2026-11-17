using Ekip.Domain.Entities.Ekip;

namespace Ekip.Application.Interfaces.Repositories.Ekip;

public interface IEkipMemberRepository
{
    void Add(EkipMember member);

    Task<EkipMember?> GetByEkipAndUserIdAsync(Guid ekipId, Guid userId, CancellationToken cancellationToken = default);

    Task<bool> IsUserActiveMemberAsync(Guid ekipId, Guid userId, CancellationToken cancellationToken = default);
}