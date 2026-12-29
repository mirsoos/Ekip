using System.Net.Http.Headers;
using Ekip.Api.Grpc.Media;
using Ekip.Api.Grpc.Messaging;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Enums.Media;
using Ekip.IntegrationTests.Infrastructure;
using Grpc.Core;
using Xunit;

namespace Ekip.IntegrationTests.Features.Messaging;

[Collection("IntegrationTests")]
public sealed class ConversationThemeGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private static readonly byte[] MinimalPngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [Fact]
    public async Task SetConversationTheme_ShouldValidateContextAndMembership_UpdateConversations_And_Clear()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var mediaClient = new MediaGrpc.MediaGrpcClient(channel);
        var messagingClient = new MessagingGrpc.MessagingGrpcClient(channel);

        var (_, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "theme_a");
        var (userBId, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "theme_b");
        var (_, tokenOutsider) = await RegisterAndLoginTestUserAsync(userClient, "theme_out");

        var direct = await messagingClient.StartDirectConversationAsync(
            new StartDirectConversationGrpcRequest { TargetUserId = userBId.ToString("D") },
            headers: AuthHeaders(tokenA));

        var themeAssetId = await UploadApprovedMediaAsync(mediaClient, tokenA, MediaUsageContext.ChatTheme, "theme.png");
        var avatarAssetId = await UploadApprovedMediaAsync(mediaClient, tokenA, MediaUsageContext.UserAvatar, "avatar.png");

        // Wrong usage context rejected
        var wrongContextEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await messagingClient.SetConversationThemeAsync(new SetConversationThemeGrpcRequest
            {
                ConversationId = direct.ConversationId,
                ThemeAssetId = avatarAssetId.ToString("D")
            }, headers: AuthHeaders(tokenA));
        });
        AssertRpcError(wrongContextEx, StatusCode.InvalidArgument, "MEDIA.INVALID_USAGE_CONTEXT");

        // Non-participant rejected
        var outsiderEx = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await messagingClient.SetConversationThemeAsync(new SetConversationThemeGrpcRequest
            {
                ConversationId = direct.ConversationId,
                ThemeAssetId = themeAssetId.ToString("D")
            }, headers: AuthHeaders(tokenOutsider));
        });
        AssertRpcError(outsiderEx, StatusCode.FailedPrecondition, "MESSAGING.PARTICIPANT_NOT_ACTIVE");

        // Valid theme set by participant A
        var setRes = await messagingClient.SetConversationThemeAsync(new SetConversationThemeGrpcRequest
        {
            ConversationId = direct.ConversationId,
            ThemeAssetId = themeAssetId.ToString("D")
        }, headers: AuthHeaders(tokenA));
        Assert.True(setRes.Success);

        var convsB = await messagingClient.GetConversationsAsync(
            new GetConversationsGrpcRequest { PageSize = 10 },
            headers: AuthHeaders(tokenB));
        var convItemB = Assert.Single(convsB.Items);
        Assert.Equal(themeAssetId.ToString("D"), convItemB.ThemeAssetId);

        // Clear theme
        var clearRes = await messagingClient.SetConversationThemeAsync(new SetConversationThemeGrpcRequest
        {
            ConversationId = direct.ConversationId,
            ClearTheme = true
        }, headers: AuthHeaders(tokenB));
        Assert.True(clearRes.Success);

        var convsAAfter = await messagingClient.GetConversationsAsync(
            new GetConversationsGrpcRequest { PageSize = 10 },
            headers: AuthHeaders(tokenA));
        var convItemA = Assert.Single(convsAAfter.Items);
        Assert.False(convItemA.HasThemeAssetId);
    }

    private static async Task<Guid> UploadApprovedMediaAsync(
        MediaGrpc.MediaGrpcClient mediaClient,
        string token,
        MediaUsageContext usageContext,
        string fileName)
    {
        var uploadTicket = await mediaClient.RequestMediaUploadAsync(new RequestMediaUploadGrpcRequest
        {
            UsageContext = (int)usageContext,
            ContentType = "image/png",
            FileSizeBytes = MinimalPngBytes.Length,
            FileName = fileName
        }, headers: AuthHeaders(token));

        using var http = new HttpClient();
        using var content = new ByteArrayContent(MinimalPngBytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("image/png");

        using var putResponse = await http.PutAsync(uploadTicket.UploadUrl, content);
        putResponse.EnsureSuccessStatusCode();

        var completed = await mediaClient.CompleteMediaUploadAsync(new CompleteMediaUploadGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            MediaAssetId = uploadTicket.MediaAssetId
        }, headers: AuthHeaders(token));

        return Guid.Parse(completed.Id);
    }
}