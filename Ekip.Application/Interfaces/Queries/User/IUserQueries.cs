using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Domain.Enums.User;

namespace Ekip.Application.Interfaces.Queries.User;

public interface IUserQueries
{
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

    Task<FaceVerificationStatusResultDto?> GetFaceVerificationStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}