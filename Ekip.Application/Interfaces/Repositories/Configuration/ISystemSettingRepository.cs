using Ekip.Domain.Entities.Configuration;

namespace Ekip.Application.Interfaces.Repositories.Configuration;

public interface ISystemSettingRepository
{
    Task<SystemSetting?> GetByKeyForUpdateAsync(
        string key,
        CancellationToken cancellationToken = default);

    void Add(SystemSetting setting);

    void Remove(SystemSetting setting);
}