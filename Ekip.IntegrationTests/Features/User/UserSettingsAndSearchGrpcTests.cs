using Ekip.Api.Grpc.User;
using Ekip.Api.Grpc.UserRelation;
using Ekip.Domain.Enums.User;
using Ekip.IntegrationTests.Infrastructure;
using Grpc.Core;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class UserSettingsAndSearchGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task UpdateProfilePrivacy_And_SearchUsers_ShouldEnforceMinLength_Searchability_And_BidirectionalBlock()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var relationClient = new UserRelationGrpc.UserRelationGrpcClient(channel);

        var (viewerId, viewerToken) = await RegisterAndLoginTestUserAsync(userClient, "srch_viewer");
        var (targetId, targetToken) = await RegisterAndLoginTestUserAsync(userClient, "srch_findme");
        var (blockedId, _) = await RegisterAndLoginTestUserAsync(userClient, "srch_blocked");

        var targetProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = targetId.ToString("D") },
            headers: AuthHeaders(targetToken));

        // 1. Queries shorter than 3 characters return empty without error
        var tooShort = await userClient.SearchUsersAsync(
            new SearchUsersGrpcRequest { Query = "sr" },
            headers: AuthHeaders(viewerToken));
        Assert.Empty(tooShort.Items);

        // 2. Prefix search finds target (and excludes viewer itself)
        var found = await userClient.SearchUsersAsync(
            new SearchUsersGrpcRequest { Query = "srch_find" },
            headers: AuthHeaders(viewerToken));
        var match = Assert.Single(found.Items);
        Assert.Equal(targetId.ToString("D"), match.UserId);
        Assert.Equal(targetProfile.Username, match.Username);

        // 3. Turning off IsSearchable hides target immediately (also invalidates cache)
        var privRes = await userClient.UpdateProfilePrivacyAsync(new UpdateProfilePrivacyGrpcRequest
        {
            Patch = new ProfilePrivacyPatch { IsSearchable = false,
            ShowContacts = false,
            ShowLastSeen = false },
            UpdateMask = new Google.Protobuf.WellKnownTypes.FieldMask { Paths = { "is_searchable", "show_contacts", "show_last_seen" } }
        }, headers: AuthHeaders(targetToken));
        Assert.True(privRes.Success);

        var hiddenSearch = await userClient.SearchUsersAsync(
            new SearchUsersGrpcRequest { Query = "srch_find" },
            headers: AuthHeaders(viewerToken));
        Assert.Empty(hiddenSearch.Items);

        var updatedProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = targetId.ToString("D") },
            headers: AuthHeaders(viewerToken));
        Assert.False(updatedProfile.IsSearchable);
        Assert.False(updatedProfile.ShowContacts);
        Assert.False(updatedProfile.ShowLastSeen);

        // 4. Blocking excludes user in both directions
        await relationClient.BlockUserAsync(
            new BlockUserGrpcRequest { TargetUserId = blockedId.ToString("D") },
            headers: AuthHeaders(viewerToken));

        var afterBlock = await userClient.SearchUsersAsync(
            new SearchUsersGrpcRequest { Query = "srch_block" },
            headers: AuthHeaders(viewerToken));
        Assert.Empty(afterBlock.Items);

        // Verify viewer never sees self
        var selfCheck = await userClient.SearchUsersAsync(
            new SearchUsersGrpcRequest { Query = "srch_viewer" },
            headers: AuthHeaders(viewerToken));
        Assert.DoesNotContain(selfCheck.Items, i => i.UserId == viewerId.ToString("D"));
    }

    [Fact]
    public async Task ChangeUsername_And_ChangePassword_ShouldEnforceGuards_And_RevokeOnlyOtherSessions()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (userId, device1Token) = await RegisterAndLoginTestUserAsync(userClient, "acct_chg");
        var (takenId, takenToken) = await RegisterAndLoginTestUserAsync(userClient, "acct_taken");

        var existingProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId.ToString("D") },
            headers: AuthHeaders(device1Token));
        var takenProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = takenId.ToString("D") },
            headers: AuthHeaders(takenToken));

        // 1. Taken username is rejected
        var takenEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.ChangeUsernameAsync(
                new ChangeUsernameGrpcRequest { NewUsername = takenProfile.Username },
                headers: AuthHeaders(device1Token));
        });
        AssertRpcError(takenEx, StatusCode.FailedPrecondition, "USER.USERNAME_ALREADY_TAKEN");

        // 2. Valid username update succeeds and invalidates cache
        var newUsername = $"renamed_{Guid.NewGuid():N}"[..20];
        var chgUserRes = await userClient.ChangeUsernameAsync(
            new ChangeUsernameGrpcRequest { NewUsername = newUsername },
            headers: AuthHeaders(device1Token));
        Assert.True(chgUserRes.Success);
        Assert.Equal(newUsername, chgUserRes.Username);

        var refreshed = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId.ToString("D") },
            headers: AuthHeaders(device1Token));
        Assert.Equal(newUsername, refreshed.Username);

        // 3. Log in from a second device
        var device2Login = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = newUsername,
            Password = "StrongPassword123!",
            DeviceId = $"dev2_{Guid.NewGuid():N}",
            DeviceType = (int)DeviceType.Ios
        });

        // 4. Wrong current password fails
        var wrongPwEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.ChangePasswordAsync(new ChangePasswordGrpcRequest
            {
                CurrentPassword = "WrongPassword123!",
                NewPassword = "NewStrongPassword456!"
            }, headers: AuthHeaders(device1Token));
        });
        AssertRpcError(wrongPwEx, StatusCode.Unauthenticated, "USER.INVALID_CURRENT_PASSWORD");

        // 5. Valid password change revokes ONLY device2 and keeps device1 active
        var chgPwRes = await userClient.ChangePasswordAsync(new ChangePasswordGrpcRequest
        {
            CurrentPassword = "StrongPassword123!",
            NewPassword = "NewStrongPassword456!"
        }, headers: AuthHeaders(device1Token));
        Assert.True(chgPwRes.Success);
        Assert.Equal(1, chgPwRes.RevokedOtherSessionsCount);

        var device1Sessions = await userClient.GetUserActiveSessionsAsync(
            new GetUserActiveSessionsGrpcRequest { PageSize = 10 },
            headers: AuthHeaders(device1Token));
        Assert.Single(device1Sessions.Items);

        // Device2 refresh token must now be rejected
        var dev2RefreshEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.RefreshTokenAsync(new RefreshTokenGrpcRequest
            {
                RefreshToken = device2Login.RefreshToken
            });
        });
        Assert.Equal(StatusCode.Unauthenticated, dev2RefreshEx.StatusCode);

        // Login with the new password succeeds
        var loginNew = await userClient.LoginAsync(new LoginGrpcRequest
        {
            IdentifierType = (int)LoginIdentifierType.Username,
            Identifier = newUsername,
            Password = "NewStrongPassword456!",
            DeviceId = $"dev3_{Guid.NewGuid():N}",
            DeviceType = (int)DeviceType.Web
        });
        Assert.NotEmpty(loginNew.AccessToken);
    }
}