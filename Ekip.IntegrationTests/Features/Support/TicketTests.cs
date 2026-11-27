using Ekip.Api.Grpc.Admin;
using Ekip.Api.Grpc.Notification;
using Ekip.Api.Grpc.Support;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Support;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Enums.Support;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Support;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.Support;

[Collection("IntegrationTests")]
public sealed class TicketTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task TicketLifecycle_Idempotency_AdminNotification_IdorProtection_And_CloseGuards_ShouldWorkEndToEnd()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var supportClient = new SupportGrpc.SupportGrpcClient(channel);
        var notifClient = new NotificationGrpc.NotificationGrpcClient(channel);

        var (_, ownerToken) = await RegisterAndLoginTestUserAsync(userClient, "sup_owner");
        var (_, strangerToken) = await RegisterAndLoginTestUserAsync(userClient, "sup_stranger");
        var (adminId, supportToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.SupportAgent);

        var idempotencyKey = Guid.CreateVersion7();
        var initialAttachment = Guid.CreateVersion7();

        var createReq = new CreateTicketGrpcRequest
        {
            IdempotencyKey = idempotencyKey.ToString("D"),
            Subject = "Wallet top-up delayed",
            Category = (int)TicketCategory.Billing,
            Priority = (int)TicketPriority.High,
            InitialMessageText = "My card was charged 20 minutes ago but balance has not updated."
        };
        createReq.AttachmentAssetIds.Add(initialAttachment.ToString("D"));

        // 1. CreateTicket Idempotency
        var res1 = await supportClient.CreateTicketAsync(createReq, headers: AuthHeaders(ownerToken));
        var res2 = await supportClient.CreateTicketAsync(createReq, headers: AuthHeaders(ownerToken));
        Assert.Equal(res1.TicketId, res2.TicketId);
        var ticketId = res1.TicketId;

        // 2. IDOR Protection: Stranger cannot view, reply, or close owner's ticket
        var strangerViewEx = await Assert.ThrowsAsync<RpcException>(() =>
            supportClient.GetTicketDetailsAsync(
                new GetTicketDetailsGrpcRequest { TicketId = ticketId },
                headers: AuthHeaders(strangerToken)).ResponseAsync);
        AssertRpcError(strangerViewEx, StatusCode.PermissionDenied, SupportErrors.UnauthorizedTicketAccess.Code);

        var strangerReplyEx = await Assert.ThrowsAsync<RpcException>(() =>
            supportClient.ReplyToTicketByUserAsync(new ReplyToTicketByUserGrpcRequest
            {
                TicketId = ticketId,
                MessageText = "Hijacked reply attempt"
            }, headers: AuthHeaders(strangerToken)).ResponseAsync);
        AssertRpcError(strangerReplyEx, StatusCode.PermissionDenied, SupportErrors.UnauthorizedTicketAccess.Code);

        var strangerCloseEx = await Assert.ThrowsAsync<RpcException>(() =>
            supportClient.CloseTicketAsync(
                new CloseTicketGrpcRequest { TicketId = ticketId },
                headers: AuthHeaders(strangerToken)).ResponseAsync);
        AssertRpcError(strangerCloseEx, StatusCode.PermissionDenied, SupportErrors.UnauthorizedTicketAccess.Code);

        // 3. Admin replies -> transitions to AnsweredByAdmin, sets AssignedAdminId, emits notification
        var adminReplyAttachment = Guid.CreateVersion7();
        var adminReplyReq = new ReplyToTicketByAdminGrpcRequest
        {
            TicketId = ticketId,
            MessageText = "We verified the bank settlement and credited your wallet."
        };
        adminReplyReq.AttachmentAssetIds.Add(adminReplyAttachment.ToString("D"));

        var adminMsgRes = await supportClient.ReplyToTicketByAdminAsync(
            adminReplyReq,
            headers: AuthHeaders(supportToken));

        // Wait for TicketAnsweredNotificationConsumer
        var notifArrived = await WaitUntilAsync(async () =>
        {
            var res = await notifClient.GetUserNotificationsAsync(
                new GetUserNotificationsGrpcRequest { UnreadOnly = true },
                headers: AuthHeaders(ownerToken));
            return res.Items.Any(n =>
                n.Type == (int)NotificationType.SupportTicketReplied &&
                n.ReferenceEntityId == adminMsgRes.MessageId &&
                n.DeepLink == $"/support/tickets/{ticketId}");
        }, TimeSpan.FromSeconds(10));

        Assert.True(notifArrived, "TicketAnsweredNotificationConsumer did not deliver reply notification.");

        // 4. Owner replies back -> status transitions AnsweredByAdmin -> InProgress
        var ownerReplyRes = await supportClient.ReplyToTicketByUserAsync(new ReplyToTicketByUserGrpcRequest
        {
            TicketId = ticketId,
            MessageText = "Confirmed, I see the balance now. Thank you!"
        }, headers: AuthHeaders(ownerToken));
        Assert.NotEqual(Guid.Empty, Guid.Parse(ownerReplyRes.MessageId));

        // 5. Admin inspects GetTicketDetailsByAdmin via Dapper (verifies ordered messages + uuid[] attachments)
        var details = await supportClient.GetTicketDetailsByAdminAsync(
            new GetTicketDetailsGrpcRequest { TicketId = ticketId },
            headers: AuthHeaders(supportToken));
        Assert.Equal((int)TicketStatus.InProgress, details.Status);
        Assert.Equal(adminId.ToString("D"), details.AssignedAdminId);
        Assert.Equal(3, details.Messages.Count);
        Assert.False(details.Messages[0].IsFromAdmin);
        Assert.Equal(initialAttachment.ToString("D"), Assert.Single(details.Messages[0].AttachmentAssetIds));
        Assert.True(details.Messages[1].IsFromAdmin);
        Assert.Equal(adminReplyAttachment.ToString("D"), Assert.Single(details.Messages[1].AttachmentAssetIds));
        Assert.False(details.Messages[2].IsFromAdmin);

        // 6. Owner closes ticket -> Closed + ClosedAtUtc set; further replies/closes rejected
        await supportClient.CloseTicketAsync(
            new CloseTicketGrpcRequest { TicketId = ticketId },
            headers: AuthHeaders(ownerToken));

        var closedDetails = await supportClient.GetTicketDetailsAsync(
            new GetTicketDetailsGrpcRequest { TicketId = ticketId },
            headers: AuthHeaders(ownerToken));
        Assert.Equal((int)TicketStatus.Closed, closedDetails.Status);
        Assert.NotNull(closedDetails.ClosedAtUtc);

        var replyAfterCloseEx = await Assert.ThrowsAsync<RpcException>(() =>
            supportClient.ReplyToTicketByUserAsync(new ReplyToTicketByUserGrpcRequest
            {
                TicketId = ticketId,
                MessageText = "Trying after close"
            }, headers: AuthHeaders(ownerToken)).ResponseAsync);
        AssertRpcError(replyAfterCloseEx, StatusCode.FailedPrecondition, SupportErrors.TicketAlreadyClosed.Code);

        var adminReplyAfterCloseEx = await Assert.ThrowsAsync<RpcException>(() =>
            supportClient.ReplyToTicketByAdminAsync(new ReplyToTicketByAdminGrpcRequest
            {
                TicketId = ticketId,
                MessageText = "Admin trying after close"
            }, headers: AuthHeaders(supportToken)).ResponseAsync);
        AssertRpcError(adminReplyAfterCloseEx, StatusCode.FailedPrecondition, SupportErrors.TicketAlreadyClosed.Code);
    }

    [Fact]
    public async Task TicketConcurrency_KeysetPagination_And_ValidationGuards_ShouldHoldUnderLoad()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var supportClient = new SupportGrpc.SupportGrpcClient(channel);

        var (_, userToken) = await RegisterAndLoginTestUserAsync(userClient, "sup_load");
        var (_, supportToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.SupportAgent);

        // Create 3 tickets sequentially (UUIDv7 ascending)
        var createdIds = new List<string>(3);
        for (var i = 1; i <= 3; i++)
        {
            var res = await supportClient.CreateTicketAsync(new CreateTicketGrpcRequest
            {
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Subject = $"Support Ticket #{i}",
                Category = (int)TicketCategory.Technical,
                Priority = (int)TicketPriority.Medium,
                InitialMessageText = $"Issue description #{i}"
            }, headers: AuthHeaders(userToken));
            createdIds.Add(res.TicketId);
            await Task.Delay(5);
        }

        // 1. Concurrent reply storm (3 user + 3 admin replies simultaneously on ticket #3)
        var targetTicketId = createdIds[2];
        var tasks = Enumerable.Range(0, 6).Select(async i =>
        {
            try
            {
                if (i % 2 == 0)
                {
                    await supportClient.ReplyToTicketByUserAsync(new ReplyToTicketByUserGrpcRequest
                    {
                        TicketId = targetTicketId,
                        MessageText = $"Concurrent user reply #{i}"
                    }, headers: AuthHeaders(userToken));
                }
                else
                {
                    await supportClient.ReplyToTicketByAdminAsync(new ReplyToTicketByAdminGrpcRequest
                    {
                        TicketId = targetTicketId,
                        MessageText = $"Concurrent admin reply #{i}"
                    }, headers: AuthHeaders(supportToken));
                }

                return true;
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
            {
                AssertRpcError(ex, StatusCode.FailedPrecondition, EkipErrors.CreationInProgress.Code);
                return false;
            }
        });

        var replyResults = await Task.WhenAll(tasks);
        var succeededReplies = replyResults.Count(ok => ok);
        Assert.True(succeededReplies >= 1);

        using (var scope = Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            var msgCount = await db.Set<TicketMessage>()
                .CountAsync(m => m.TicketId == Guid.Parse(targetTicketId));
            Assert.Equal(1 + succeededReplies, msgCount);
        }

        // 2. Keyset Pagination on GetUserTickets (PageSize = 2 => Page 1: [3, 2], Page 2: [1])
        var page1 = await supportClient.GetUserTicketsAsync(
            new GetUserTicketsGrpcRequest { PageSize = 2 },
            headers: AuthHeaders(userToken));
        Assert.True(page1.HasMore);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal(createdIds[2], page1.Items[0].Id);
        Assert.Equal(createdIds[1], page1.Items[1].Id);

        var page2 = await supportClient.GetUserTicketsAsync(
            new GetUserTicketsGrpcRequest { Cursor = page1.NextCursor, PageSize = 2 },
            headers: AuthHeaders(userToken));
        Assert.False(page2.HasMore);
        Assert.Equal(createdIds[0], Assert.Single(page2.Items).Id);

        // 3. Validation guards: tampered cursor & invalid attachment GUID in gRPC array
        var badCursorEx = await Assert.ThrowsAsync<RpcException>(() =>
            supportClient.GetUserTicketsAsync(
                new GetUserTicketsGrpcRequest { Cursor = "invalid-base64-cursor" },
                headers: AuthHeaders(userToken)).ResponseAsync);
        AssertRpcError(badCursorEx, StatusCode.InvalidArgument, EkipErrors.InvalidCursor.Code);

        var badAttachmentReq = new ReplyToTicketByUserGrpcRequest
        {
            TicketId = targetTicketId,
            MessageText = "Attaching invalid id"
        };
        badAttachmentReq.AttachmentAssetIds.Add("corrupt-guid");

        var badAttEx = await Assert.ThrowsAsync<RpcException>(() =>
            supportClient.ReplyToTicketByUserAsync(badAttachmentReq, headers: AuthHeaders(userToken)).ResponseAsync);
        AssertRpcError(badAttEx, StatusCode.InvalidArgument, SupportErrors.InvalidAttachmentAssetId.Code);
    }
}