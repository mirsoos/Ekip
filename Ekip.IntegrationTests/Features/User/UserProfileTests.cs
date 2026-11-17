using Ekip.Api.Grpc.User;
using Ekip.Domain.Enums.User;
using Ekip.IntegrationTests.Infrastructure;
using Grpc.Core;
using Xunit;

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

        var userId = (await RegisterTestUserAsync(userClient, "profile_task")).ToString("D");

        await userClient.SetMoodWidgetAsync(new SetMoodWidgetGrpcRequest
        {
            UserId = userId,
            MoodEmoji = "🎨",
            MoodDescription = "Poetry and Art",
            MoodColor = "#336699"
        });

        var profileWithMood = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Equal("🎨", profileWithMood.MoodWidget?.MoodEmoji);

        await userClient.SetMoodWidgetAsync(new SetMoodWidgetGrpcRequest { UserId = userId, ClearMood = true });
        var profileNoMood = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Null(profileNoMood.MoodWidget);

        await userClient.UpdateUserInterestsAsync(new UpdateUserInterestsGrpcRequest
        {
            UserId = userId,
            Interests = { "Poetry", "poetry", " POETRY ", "Nature" }
        });

        var profileInterests = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Equal(2, profileInterests.Interests.Count);
        Assert.Equal(["Poetry", "Nature"], profileInterests.Interests);

        await userClient.UpdateUserSocialLinksAsync(new UpdateUserSocialLinksGrpcRequest
        {
            UserId = userId,
            SocialLinks =
            {
                new SocialLinkGrpcDto { Platform = "github", Url = "https://github.com/ekipdev" },
                new SocialLinkGrpcDto { Platform = "linkedin", Url = "https://linkedin.com/in/ekipdev" }
            }
        });

        var profileSocial = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Equal(2, profileSocial.SocialLinks.Count);

        // ۴. مشخصات فردی
        await userClient.UpdateProfileDetailsAsync(new UpdateProfileDetailsGrpcRequest
        {
            UserId = userId,
            FirstName = "Sohrab-Ali",
            LastName = "Sepehri-Nia",
            Bio = "Water, foot of the poplar, clean air.",
            JobTitle = "Poet & Painter",
            MbtiTypes = (int)PersonalMbtiTypes.INFP
        });

        var finalProfile = await userClient.GetUserProfileAsync(new GetUserProfileGrpcRequest { UserId = userId });
        Assert.Equal("Sohrab-Ali", finalProfile.FirstName);
        Assert.Equal("Sohrab-Ali", finalProfile.FirstName);
        Assert.Equal("Water, foot of the poplar, clean air.", finalProfile.Bio);
        Assert.Equal((int)PersonalMbtiTypes.INFP, finalProfile.MbtiTypes);
    }

    [Fact]
    public async Task UserProfile_BoundaryViolationsAndInvalidInputs_ShouldStrictlyFail()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);

        var validUserId = (await RegisterTestUserAsync(userClient, "boundary")).ToString("D");

        var badIdEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.SetMoodWidgetAsync(new SetMoodWidgetGrpcRequest
            {
                UserId = "invalid-guid",
                MoodEmoji = "🔥"
            });
        });
        AssertRpcError(badIdEx, StatusCode.InvalidArgument, "USER.INVALID_USER_ID");

        var notFoundEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.SetMoodWidgetAsync(new SetMoodWidgetGrpcRequest
            {
                UserId = Guid.CreateVersion7().ToString("D"),
                MoodEmoji = "🔥"
            });
        });
        AssertRpcError(notFoundEx, StatusCode.NotFound, "USER.PROFILE_NOT_FOUND");

        var tooManyTags = Enumerable.Range(1, 21).Select(i => $"Tag_{i}").ToList();
        var tooManyInterestsEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            var req = new UpdateUserInterestsGrpcRequest { UserId = validUserId };
            req.Interests.AddRange(tooManyTags);
            await userClient.UpdateUserInterestsAsync(req);
        });
        AssertRpcError(tooManyInterestsEx, StatusCode.InvalidArgument, "USER.TOO_MANY_INTERESTS");

        var invalidTagEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            var req = new UpdateUserInterestsGrpcRequest { UserId = validUserId };
            req.Interests.AddRange(["ValidTag", "   ", ""]);
            await userClient.UpdateUserInterestsAsync(req);
        });
        AssertRpcError(invalidTagEx, StatusCode.InvalidArgument, "USER.INVALID_INTEREST");

        var tooManyLinksEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            var req = new UpdateUserSocialLinksGrpcRequest { UserId = validUserId };
            for (var i = 1; i <= 11; i++)
            {
                req.SocialLinks.Add(new SocialLinkGrpcDto { Platform = $"platform_{i}", Url = $"https://link_{i}.com" });
            }
            await userClient.UpdateUserSocialLinksAsync(req);
        });
        AssertRpcError(tooManyLinksEx, StatusCode.InvalidArgument, "USER.TOO_MANY_SOCIAL_LINKS");

        var invalidNameEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await userClient.UpdateProfileDetailsAsync(new UpdateProfileDetailsGrpcRequest
            {
                UserId = validUserId,
                FirstName = "   ",
                LastName = "ValidLastName"
            });
        });
        AssertRpcError(invalidNameEx, StatusCode.InvalidArgument, "USER.INVALID_FIRST_NAME");
    }
}