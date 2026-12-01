using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Entities.User;
using Ekip.Domain.ValueObjects.User;
using Ekip.Persistence.Configurations.User;
using Ekip.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Ekip.Persistence.Repositories.User;

internal sealed class UserRepository(EkipDbContext dbContext) : IUserRepository
{
    public Task<bool> IsUsernameTakenAsync(
        Username username,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserAccount>()
            .AnyAsync(u => u.Username == username, cancellationToken);
    }

    public Task<bool> IsEmailTakenAsync(
        Email email,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserAccount>()
            .AnyAsync(u => u.Email == email, cancellationToken);
    }

    public Task<bool> IsPhoneNumberTakenAsync(
        PhoneNumber phoneNumber,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserAccount>()
            .AnyAsync(u => u.PhoneNumber == phoneNumber, cancellationToken);
    }

    public Task<bool> IsReferralCodeTakenAsync(
        string referralCode,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserAccount>()
            .AnyAsync(u => u.ReferralCode == referralCode, cancellationToken);
    }

    public Task<Guid?> GetUserIdByReferralCodeAsync(
        string referralCode,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserAccount>()
            .Where(u => u.ReferralCode == referralCode)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<UserAccount?> GetAccountByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserAccount>()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
    }

    public Task<UserAccount?> GetAccountByUsernameAsync(
        Username username,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserAccount>()
            .FirstOrDefaultAsync(u => u.Username == username, cancellationToken);
    }

    public Task<UserAccount?> GetAccountByEmailAsync(
        Email email,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserAccount>()
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);
    }

    public Task<UserAccount?> GetAccountByPhoneNumberAsync(
        PhoneNumber phoneNumber,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserAccount>()
            .FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber, cancellationToken);
    }

    public Task<UserProfile?> GetProfileByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Set<UserProfile>()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
    }

    public void AddAccount(UserAccount account)
    {
        dbContext.Set<UserAccount>().Add(account);
    }

    public void AddProfile(UserProfile profile)
    {
        dbContext.Set<UserProfile>().Add(profile);
    }

    public async Task<UserAccount?> GetAccountByIdForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM user_account WHERE id = {userId} AND is_deleted = FALSE FOR UPDATE",
            cancellationToken);

        return await dbContext.Set<UserAccount>()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
    }

    public async Task<UserAccount?> GetAccountByOAuthProviderAsync(
        string provider,
        string providerUserId,
        CancellationToken cancellationToken = default)
    {
        var filterJson = BuildOAuthContainmentJson(provider, providerUserId);

        var matchedUserId = await dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM user_account
                WHERE is_deleted = FALSE
                  AND oauth_providers @> CAST({filterJson} AS jsonb)
                LIMIT 1
                """)
            .FirstOrDefaultAsync(cancellationToken);

        if (matchedUserId == Guid.Empty)
            return null;

        return await dbContext.Set<UserAccount>()
            .FirstOrDefaultAsync(u => u.Id == matchedUserId, cancellationToken);
    }

    public async Task<bool> IsOAuthProviderLinkedToAnotherUserAsync(
        string provider,
        string providerUserId,
        Guid excludeUserId,
        CancellationToken cancellationToken = default)
    {
        var filterJson = BuildOAuthContainmentJson(provider, providerUserId);

        var matchedUserId = await dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM user_account
                WHERE is_deleted = FALSE
                  AND id <> {excludeUserId}
                  AND oauth_providers @> CAST({filterJson} AS jsonb)
                LIMIT 1
                """)
            .FirstOrDefaultAsync(cancellationToken);

        return matchedUserId != Guid.Empty;
    }

    private static string BuildOAuthContainmentJson(string provider, string providerUserId)
    {
        var entry = new Dictionary<string, string>(2, StringComparer.Ordinal)
        {
            [OAuthProvidersJsonbConverter.ProviderJsonProperty] = provider.Trim().ToLowerInvariant(),
            [OAuthProvidersJsonbConverter.ProviderUserIdJsonProperty] = providerUserId.Trim()
        };

        return JsonSerializer.Serialize(new[] { entry });
    }
}