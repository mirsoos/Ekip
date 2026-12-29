using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Interfaces.Queries.User;

public interface IUserQueries
{
    Task<bool> IsUsernameTakenAsync(Username username, CancellationToken cancellationToken = default);
    Task<UserAccountQueryDto?> GetAccountQueryByIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserProfileDto?> GetProfileByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<LinkedOAuthProvidersResultDto?> GetLinkedOAuthProvidersAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ViewerRelationStatus> GetRelationStatusAsync(
        Guid viewerUserId,
        Guid targetUserId,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<FriendListItemDto>> GetUserFriendsAsync(
        Guid targetUserId,
        string? search,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<FriendRequestItemDto>> GetPendingFriendRequestsAsync(
        Guid userId,
        FriendRequestDirection direction,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<SearchUserItemDto>> SearchUsersAsync(
        Guid viewerUserId,
        string usernameQuery,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<CursorPagedResult<BlockedUserItemDto>> GetBlockedUsersAsync(
        Guid blockerUserId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<MyAccountOverviewDto?> GetMyAccountOverviewAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<FaceVerificationStatusResultDto?> GetFaceVerificationStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}

public sealed record UserAccountQueryDto(
    string? Email,
    string? PhoneNumber,
    bool HasCompletedTour,
    bool TwoFactorEnabled);
