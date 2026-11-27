using Ekip.Api.Grpc.Ai;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Entities.Subscription;
using Ekip.Domain.Enums.AI;
using Ekip.Domain.Errors.AI;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.AI;

[Collection("IntegrationTests")]
public sealed class AiCompanionTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task AiCompanion_EndToEnd_Lifecycle_Idempotency_Idor_And_BackgroundSync_ShouldWork()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var aiClient = new AiGrpc.AiGrpcClient(channel);

        var (owner, ownerToken) = await RegisterAndLoginTestUserAsync(userClient, "ai_owner");
        var (_, strangerToken) = await RegisterAndLoginTestUserAsync(userClient, "ai_stranger");

        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () =>
            await aiClient.GetAiQuotaStatusAsync(new GetAiQuotaStatusGrpcRequest()));
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        // 1. Initial Quota Status
        var initialQuota = await aiClient.GetAiQuotaStatusAsync(
            new GetAiQuotaStatusGrpcRequest(),
            headers: AuthHeaders(ownerToken));
        Assert.True(initialQuota.DailyLimit > 0);
        Assert.Equal(initialQuota.DailyLimit, initialQuota.RemainingToday);
        Assert.Equal(0, initialQuota.UsedToday);

        // 2. Start Conversation
        var startResponse = await aiClient.StartAiConversationAsync(new StartAiConversationGrpcRequest
        {
            ContextMode = (int)AIContextMode.GeneralCompanion,
            Title = "My AI Companion Chat"
        }, headers: AuthHeaders(ownerToken));
        var conversationId = startResponse.ConversationId;
        Assert.NotEqual(Guid.Empty, Guid.Parse(conversationId));

        // 3. Rename Conversation
        var renameResponse = await aiClient.RenameAiConversationAsync(new RenameAiConversationGrpcRequest
        {
            ConversationId = conversationId,
            Title = "Updated AI Companion Chat"
        }, headers: AuthHeaders(ownerToken));
        Assert.True(renameResponse.Success);

        // 4. IDOR Protection: Stranger cannot rename, delete, or send message in owner's conversation
        var strangerRenameEx = await Assert.ThrowsAsync<RpcException>(() =>
            aiClient.RenameAiConversationAsync(new RenameAiConversationGrpcRequest
            {
                ConversationId = conversationId,
                Title = "Hijacked Chat"
            }, headers: AuthHeaders(strangerToken)).ResponseAsync);
        AssertRpcError(strangerRenameEx, StatusCode.PermissionDenied, AiErrors.ConversationAccessDenied.Code);

        var strangerDeleteEx = await Assert.ThrowsAsync<RpcException>(() =>
            aiClient.DeleteAiConversationAsync(new DeleteAiConversationGrpcRequest
            {
                ConversationId = conversationId
            }, headers: AuthHeaders(strangerToken)).ResponseAsync);
        AssertRpcError(strangerDeleteEx, StatusCode.PermissionDenied, AiErrors.ConversationAccessDenied.Code);

        var strangerSendEx = await Assert.ThrowsAsync<RpcException>(() =>
            aiClient.SendAiMessageAsync(new SendAiMessageGrpcRequest
            {
                ConversationId = conversationId,
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Content = "Hijacked message attempt"
            }, headers: AuthHeaders(strangerToken)).ResponseAsync);
        AssertRpcError(strangerSendEx, StatusCode.PermissionDenied, AiErrors.ConversationAccessDenied.Code);

        // 5. Send Message with Idempotency
        var idempotencyKey1 = Guid.CreateVersion7().ToString("D");
        var sendRequest1 = new SendAiMessageGrpcRequest
        {
            ConversationId = conversationId,
            IdempotencyKey = idempotencyKey1,
            Content = "Hello! Suggest some ideas for a weekend trip."
        };

        var sendResponse1 = await aiClient.SendAiMessageAsync(sendRequest1, headers: AuthHeaders(ownerToken));
        Assert.NotEmpty(sendResponse1.ReplyContent);
        Assert.True(sendResponse1.TokensUsed > 0);
        Assert.Equal(initialQuota.DailyLimit - 1, sendResponse1.RemainingDailyQuota);

        // Send identical message again -> Idempotent replay
        var sendResponse1Replay = await aiClient.SendAiMessageAsync(sendRequest1, headers: AuthHeaders(ownerToken));
        Assert.Equal(sendResponse1.UserMessageId, sendResponse1Replay.UserMessageId);
        Assert.Equal(sendResponse1.AssistantMessageId, sendResponse1Replay.AssistantMessageId);
        Assert.Equal(sendResponse1.ReplyContent, sendResponse1Replay.ReplyContent);

        // 6. Verify Outbox Consumer: AiQuotaConsumptionSyncConsumer synchronizes quota to DB
        var quotaSyncedInDb = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var subscription = await db.Set<UserSubscription>()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.UserId == owner);

            return subscription != null && subscription.QuotaUsage.Used >= 1;
        }, TimeSpan.FromSeconds(10));
        Assert.True(quotaSyncedInDb, "AiQuotaConsumptionSyncConsumer did not synchronize quota to UserSubscription.");

        // 7. Send 3 more messages to reach the 4-message threshold for Memory Extraction
        for (var i = 2; i <= 4; i++)
        {
            await aiClient.SendAiMessageAsync(new SendAiMessageGrpcRequest
            {
                ConversationId = conversationId,
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Content = $"Follow-up topic #{i}: I really love mountain hiking and photography."
            }, headers: AuthHeaders(ownerToken));
        }

        // Verify Outbox Consumer: AiMemoryExtractionConsumer extracts memory and updates DB
        var memoryExtracted = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

            var vector = await db.Set<UserIdentityVector>()
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.UserId == owner);

            var conversation = await db.Set<AIConversation>()
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == Guid.Parse(conversationId));

            return vector != null &&
                   !string.IsNullOrWhiteSpace(vector.AiPersonaSummary) &&
                   conversation?.LastMemoryExtractedAtUtc != null;
        }, TimeSpan.FromSeconds(10));

        Assert.True(memoryExtracted, "AiMemoryExtractionConsumer did not create/update UserIdentityVector with persona summary.");

        // 8. Keyset Pagination & Messages Inspection
        var messagesResponse = await aiClient.GetAiConversationMessagesAsync(new GetAiConversationMessagesGrpcRequest
        {
            ConversationId = conversationId,
            PageSize = 5
        }, headers: AuthHeaders(ownerToken));
        Assert.True(messagesResponse.HasMore);
        Assert.Equal(5, messagesResponse.Items.Count);
        Assert.NotEmpty(messagesResponse.NextCursor);

        // 9. Conversations List Query
        var conversationsResponse = await aiClient.GetUserAiConversationsAsync(new GetUserAiConversationsGrpcRequest
        {
            PageSize = 10
        }, headers: AuthHeaders(ownerToken));
        Assert.False(conversationsResponse.HasMore);
        var listedConv = Assert.Single(conversationsResponse.Items);
        Assert.Equal(conversationId, listedConv.Id);
        Assert.Equal("Updated AI Companion Chat", listedConv.Title);

        // 10. Soft Delete Conversation & Guards
        var deleteResponse = await aiClient.DeleteAiConversationAsync(new DeleteAiConversationGrpcRequest
        {
            ConversationId = conversationId
        }, headers: AuthHeaders(ownerToken));
        Assert.True(deleteResponse.Success);

        var sendAfterDeleteEx = await Assert.ThrowsAsync<RpcException>(() =>
            aiClient.SendAiMessageAsync(new SendAiMessageGrpcRequest
            {
                ConversationId = conversationId,
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Content = "Sending to deleted chat"
            }, headers: AuthHeaders(ownerToken)).ResponseAsync);
        AssertRpcError(sendAfterDeleteEx, StatusCode.NotFound, AiErrors.ConversationNotFound.Code);
    }

    [Fact]
    public async Task AiCompanion_ValidationGuards_ShouldThrowRpcException()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var aiClient = new AiGrpc.AiGrpcClient(channel);

        var (_, token) = await RegisterAndLoginTestUserAsync(userClient, "ai_val");

        // 1. Invalid Context Mode
        var badModeEx = await Assert.ThrowsAsync<RpcException>(() =>
            aiClient.StartAiConversationAsync(new StartAiConversationGrpcRequest
            {
                ContextMode = 999
            }, headers: AuthHeaders(token)).ResponseAsync);
        AssertRpcError(badModeEx, StatusCode.InvalidArgument, AiErrors.InvalidContextMode.Code);

        // 2. Empty Content Message
        var emptyContentEx = await Assert.ThrowsAsync<RpcException>(() =>
            aiClient.SendAiMessageAsync(new SendAiMessageGrpcRequest
            {
                ConversationId = Guid.CreateVersion7().ToString("D"),
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Content = "   "
            }, headers: AuthHeaders(token)).ResponseAsync);
        AssertRpcError(emptyContentEx, StatusCode.InvalidArgument, AiErrors.InvalidMessageContent.Code);

        // 3. Invalid PageSize in Messages Query
        var badPageSizeEx = await Assert.ThrowsAsync<RpcException>(() =>
            aiClient.GetAiConversationMessagesAsync(new GetAiConversationMessagesGrpcRequest
            {
                ConversationId = Guid.CreateVersion7().ToString("D"),
                PageSize = 0
            }, headers: AuthHeaders(token)).ResponseAsync);
        AssertRpcError(badPageSizeEx, StatusCode.InvalidArgument, AiErrors.InvalidPageSize.Code);
    }
}