using Ekip.Domain.Entities.User;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Interfaces.Repositories.User;

public interface IUserRepository
{
    Task<bool> IsUsernameTakenAsync(Username username, CancellationToken cancellationToken = default);
    Task<bool> IsEmailTakenAsync(Email email, CancellationToken cancellationToken = default);
    Task<bool> IsPhoneNumberTakenAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default);
    Task<bool> IsReferralCodeTakenAsync(string referralCode, CancellationToken cancellationToken = default);
    Task<Guid?> GetUserIdByReferralCodeAsync(string referralCode, CancellationToken cancellationToken = default);
    Task<UserAccount?> GetAccountByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserAccount?> GetAccountByUsernameAsync(Username username, CancellationToken cancellationToken = default);
    Task<UserAccount?> GetAccountByEmailAsync(Email email, CancellationToken cancellationToken = default);
    Task<UserAccount?> GetAccountByPhoneNumberAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default);
    Task<UserProfile?> GetProfileByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserAccount?> GetAccountByIdForUpdateAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserAccount?> GetAccountByOAuthProviderAsync(string provider, string providerUserId, CancellationToken cancellationToken = default);
    Task<bool> IsOAuthProviderLinkedToAnotherUserAsync(string provider, string providerUserId, Guid excludeUserId, CancellationToken cancellationToken = default);
    void AddAccount(UserAccount account);
    void AddProfile(UserProfile profile);
}