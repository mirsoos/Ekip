using Ekip.Application.Interfaces.Repositories.Configuration;
using Ekip.Domain.Entities.Configuration;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;

namespace Ekip.Persistence.Repositories.Configuration;

internal sealed class SystemSettingRepository(EkipDbContext dbContext) : ISystemSettingRepository
{
    public async Task<SystemSetting?> GetByKeyForUpdateAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        var normalizedKey = key.Trim().ToLowerInvariant();

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM system_setting WHERE key = {normalizedKey} FOR UPDATE",
            cancellationToken);

        return await dbContext.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == normalizedKey, cancellationToken);
    }

    public void Add(SystemSetting setting)
    {
        dbContext.SystemSettings.Add(setting);
    }

    public void Remove(SystemSetting setting)
    {
        dbContext.SystemSettings.Remove(setting);
    }
}