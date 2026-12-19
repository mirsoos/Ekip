using Ekip.Api.Grpc.User;
using Ekip.Application.Caching;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.User;
using Ekip.Domain.Enums.User;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Microsoft.EntityFrameworkCore;

namespace Ekip.IntegrationTests.Features.User;

[Collection("IntegrationTests")]
public sealed class UserProfileTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task UserProfile_TaskBasedUpdates_ShouldIndependentlyUpdateEachConcern_AndInvalidateCache()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (userGuid, token) = await RegisterAndLoginTestUserAsync(userClient, "profile_task");
        var userId = userGuid.ToString("D");

        await userClient.SetMoodWidgetAsync(new SetMoodWidgetGrpcRequest
        {
            MoodEmoji = "🎨",
            MoodDescription = "Poetry and Art",
            MoodColor = "#336699"
        }, headers: AuthHeaders(token));

        var profileWithMood = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId },
            headers: AuthHeaders(token));
        Assert.Equal("🎨", profileWithMood.MoodWidget?.MoodEmoji);

        await userClient.SetMoodWidgetAsync(
            new SetMoodWidgetGrpcRequest { ClearMood = true },
            headers: AuthHeaders(token));
        var profileNoMood = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId },
            headers: AuthHeaders(token));
        Assert.Null(profileNoMood.MoodWidget);

        await userClient.UpdateUserInterestsAsync(new UpdateUserInterestsGrpcRequest
        {
            Interests = { "Poetry", "poetry", " POETRY ", "Nature" }
        }, headers: AuthHeaders(token));

        var profileInterests = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId },
            headers: AuthHeaders(token));
        Assert.Equal(2, profileInterests.Interests.Count);
        Assert.Equal(["Poetry", "Nature"], profileInterests.Interests);

        await userClient.UpdateUserSocialLinksAsync(new UpdateUserSocialLinksGrpcRequest
        {
            SocialLinks =
            {
                new SocialLinkGrpcDto { Platform = "github", Url = "https://github.com/ekipdev" },
                new SocialLinkGrpcDto { Platform = "linkedin", Url = "https://linkedin.com/in/ekipdev" }
            }
        }, headers: AuthHeaders(token));

        var profileSocial = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId },
            headers: AuthHeaders(token));
        Assert.Equal(2, profileSocial.SocialLinks.Count);

        await userClient.UpdateProfileDetailsAsync(new UpdateProfileDetailsGrpcRequest
        {
            FirstName = "Sohrab-Ali",
            LastName = "Sepehri-Nia",
            Bio = "Water, foot of the poplar, clean air.",
            JobTitle = "Poet & Painter",
            MbtiTypes = (int)PersonalMbtiTypes.INFP
        }, headers: AuthHeaders(token));

        var finalProfile = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = userId },
            headers: AuthHeaders(token));
        Assert.Equal("Sohrab-Ali", finalProfile.FirstName);
        Assert.Equal("Water, foot of the poplar, clean air.", finalProfile.Bio);
        Assert.Equal((int)PersonalMbtiTypes.INFP, finalProfile.MbtiTypes);
    }

    [Fact]
    public async Task UserProfile_BoundaryViolationsAndUnauthorizedAccess_ShouldStrictlyFail()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (validUserGuid, token) = await RegisterAndLoginTestUserAsync(userClient, "boundary");

        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = validUserGuid.ToString("D") });
        });
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        var notFoundEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.GetUserProfileAsync(
                new GetUserProfileGrpcRequest { UserId = Guid.CreateVersion7().ToString("D") },
                headers: AuthHeaders(token));
        });
        AssertRpcError(notFoundEx, StatusCode.NotFound, "USER.NOT_FOUND");
        var tooManyTags = Enumerable.Range(1, 21).Select(i => $"Tag_{i}").ToList();
        var tooManyInterestsEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            var req = new UpdateUserInterestsGrpcRequest();
            req.Interests.AddRange(tooManyTags);
            await userClient.UpdateUserInterestsAsync(req, headers: AuthHeaders(token));
        });
        AssertRpcError(tooManyInterestsEx, StatusCode.InvalidArgument, "USER.TOO_MANY_INTERESTS");

        var invalidTagEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            var req = new UpdateUserInterestsGrpcRequest();
            req.Interests.AddRange(["ValidTag", "   ", ""]);
            await userClient.UpdateUserInterestsAsync(req, headers: AuthHeaders(token));
        });
        AssertRpcError(invalidTagEx, StatusCode.InvalidArgument, "USER.INVALID_INTEREST");

        var tooManyLinksEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            var req = new UpdateUserSocialLinksGrpcRequest();
            for (var i = 1; i <= 11; i++)
            {
                req.SocialLinks.Add(new SocialLinkGrpcDto { Platform = $"platform_{i}", Url = $"https://link_{i}.com" });
            }
            await userClient.UpdateUserSocialLinksAsync(req, headers: AuthHeaders(token));
        });
        AssertRpcError(tooManyLinksEx, StatusCode.InvalidArgument, "USER.TOO_MANY_SOCIAL_LINKS");

        var invalidNameEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.UpdateProfileDetailsAsync(new UpdateProfileDetailsGrpcRequest
            {
                FirstName = "   ",
                LastName = "ValidLastName"
            }, headers: AuthHeaders(token));
        });
        AssertRpcError(invalidNameEx, StatusCode.InvalidArgument, "USER.INVALID_FIRST_NAME");
    }

    [Fact]
    public async Task GetUserProfile_PrivacyMasking_ShouldHideSensitiveFieldsForOtherViewers_WithoutCorruptingCache()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var (ownerId, ownerToken) = await RegisterAndLoginTestUserAsync(userClient, "priv_owner");
        var (_, viewerToken) = await RegisterAndLoginTestUserAsync(userClient, "priv_viewer");

        await userClient.UpdateUserSocialLinksAsync(new UpdateUserSocialLinksGrpcRequest
        {
            SocialLinks =
            {
                new SocialLinkGrpcDto { Platform = "github", Url = "https://github.com/ekipdev" },
                new SocialLinkGrpcDto { Platform = "linkedin", Url = "https://linkedin.com/in/ekipdev" }
            }
        }, headers: AuthHeaders(ownerToken));

        var lastSeenUtc = new DateTime(2025, 1, 15, 12, 0, 0, DateTimeKind.Utc);
        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.Set<UserProfile>()
                .Where(p => p.UserId == ownerId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.LastSeenAtUtc, lastSeenUtc)
                    .SetProperty(p => p.ShowLastSeen, false)
                    .SetProperty(p => p.ShowContacts, false));

            var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
            await cache.RemoveAsync(RedisSchemaKey.UserProfile(ownerId));
        }

        // Owner reads first to populate the shared Redis cache with full profile data
        var selfFirst = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = ownerId.ToString("D") },
            headers: AuthHeaders(ownerToken));
        Assert.NotEmpty(selfFirst.BirthDate);
        Assert.NotNull(selfFirst.LastSeenAtUtc);
        Assert.Equal(2, selfFirst.SocialLinks.Count);

        // Another viewer reads from the same cached entry and must receive masked fields
        var viewerRead = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = ownerId.ToString("D") },
            headers: AuthHeaders(viewerToken));
        Assert.Equal(string.Empty, viewerRead.BirthDate);
        Assert.Null(viewerRead.LastSeenAtUtc);
        Assert.Empty(viewerRead.SocialLinks);

        // Owner reads again to confirm the cached object was never mutated
        var selfSecond = await userClient.GetUserProfileAsync(
            new GetUserProfileGrpcRequest { UserId = ownerId.ToString("D") },
            headers: AuthHeaders(ownerToken));
        Assert.NotEmpty(selfSecond.BirthDate);
        Assert.NotNull(selfSecond.LastSeenAtUtc);
        Assert.Equal(2, selfSecond.SocialLinks.Count);
    }
}