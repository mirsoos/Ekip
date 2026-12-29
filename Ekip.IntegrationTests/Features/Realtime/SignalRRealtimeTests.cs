using Ekip.Api.Grpc.Messaging;
using Ekip.Api.Grpc.User;
using Ekip.Api.Grpc.UserRelation;
using Ekip.Api.Realtime;
using Ekip.Application.DTOs.Realtime;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.Messaging;
using Ekip.Domain.Enums.Notification;
using Ekip.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Realtime;

[Collection("IntegrationTests")]
public sealed class SignalRRealtimeTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task SignalR_ShouldTrackPresence_DeliverLiveNotifications_And_LiveChatMessages()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var relationClient = new UserRelationGrpc.UserRelationGrpcClient(channel);
        var messagingClient = new MessagingGrpc.MessagingGrpcClient(channel);

        var (userA, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "rt_user_a");
        var (userB, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "rt_user_b");

        var notifTcs = new TaskCompletionSource<RealtimeNotificationPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        var chatTcs = new TaskCompletionSource<RealtimeChatMessagePayload>(TaskCreationOptions.RunContinuationsAsynchronously);

        var hubUrl = new Uri(Factory.Server.BaseAddress, EkipHub.HubPath);
        await using var connection = new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.AccessTokenProvider = () => Task.FromResult<string?>(tokenA);
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => Factory.Server.CreateHandler();
            })
            .Build();

        connection.On<RealtimeNotificationPayload>(
                    "notification_received",
                    payload => notifTcs.TrySetResult(payload));

        connection.On<RealtimeChatMessagePayload>(
                    "chat_message_received",
                    payload => chatTcs.TrySetResult(payload));

        await connection.StartAsync();

        // 1. Online presence must be tracked in Redis
        using (var scope = Factory.Services.CreateScope())
        {
            var presence = scope.ServiceProvider.GetRequiredService<IPresenceService>();
            Assert.True(await presence.IsOnlineAsync(userA));
        }

        // 2. Sending a direct message from B to A triggers live chat_message_received
        var direct = await messagingClient.StartDirectConversationAsync(
            new StartDirectConversationGrpcRequest { TargetUserId = userA.ToString("D") },
            headers: AuthHeaders(tokenB));

        var sentMsg = await messagingClient.SendMessageAsync(new SendMessageGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            ConversationId = direct.ConversationId,
            Type = (int)ChatMessageType.Text,
            ContentText = "Live hello over SignalR!"
        }, headers: AuthHeaders(tokenB));

        var liveChat = await chatTcs.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(Guid.Parse(direct.ConversationId), liveChat.ConversationId);
        Assert.Equal(Guid.Parse(sentMsg.MessageId), liveChat.MessageId);
        Assert.Equal(userB, liveChat.SenderId);
        Assert.Contains("Live hello", liveChat.PreviewText);

        // 3. Creating any Notification triggers NotificationCreatedDomainEvent -> live SignalR event
        using (var scope = Factory.Services.CreateScope())
        {
            var notificationRepo = scope.ServiceProvider.GetRequiredService<Application.Interfaces.Repositories.Notification.INotificationRepository>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var notif = Domain.Entities.Notification.Notification.Create(
                recipientId: userA,
                type: NotificationType.SystemBroadcast,
                title: "Live Alert",
                body: "Testing live SignalR notification delivery.",
                utcNow: DateTime.UtcNow).Value;

            notificationRepo.Add(notif);
            await uow.SaveChangesAsync();
        }

        var liveNotif = await notifTcs.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Equal(NotificationType.SystemBroadcast, liveNotif.Type);
        Assert.Equal("Live Alert", liveNotif.Title);

        // 4. Stopping the connection marks the user offline in Redis
        await connection.StopAsync();

        var wentOffline = await WaitUntilAsync(async () =>
        {
            using var scope = Factory.Services.CreateScope();
            var presence = scope.ServiceProvider.GetRequiredService<IPresenceService>();
            return !await presence.IsOnlineAsync(userA);
        }, TimeSpan.FromSeconds(10));
        Assert.True(wentOffline, "User presence remained online after disconnecting.");
    }
}