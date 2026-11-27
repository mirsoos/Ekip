using Ekip.Api.Grpc.Admin;
using Ekip.Api.Grpc.Discount;
using Ekip.Api.Grpc.Moderation;
using Ekip.Api.Grpc.Notification;
using Ekip.Api.Grpc.Support;
using Ekip.Api.Grpc.User;
using Ekip.Domain.Enums.Admin;
using Ekip.Domain.Enums.Moderation;
using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Enums.Support;
using Ekip.Domain.Errors.Ekip;
using Ekip.Domain.Errors.Notification;
using Ekip.IntegrationTests.Infrastructure;
using Grpc.Core;
using Xunit;

namespace Ekip.IntegrationTests.Features.Notification;

[Collection("IntegrationTests")]
public sealed class NotificationTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task NotificationCenter_MultiDomainEvents_KeysetPagination_PartialIndex_Idor_And_BulkRead_ShouldWorkEndToEnd()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var adminClient = new AdminGrpc.AdminGrpcClient(channel);
        var promoClient = new PromoCodeGrpc.PromoCodeGrpcClient(channel);
        var moderationClient = new ModerationGrpc.ModerationGrpcClient(channel);
        var supportClient = new SupportGrpc.SupportGrpcClient(channel);
        var notifClient = new NotificationGrpc.NotificationGrpcClient(channel);

        var (user, userToken) = await RegisterAndLoginTestUserAsync(userClient, "notif_owner");
        var (otherUser, otherToken) = await RegisterAndLoginTestUserAsync(userClient, "notif_other");
        var (_, commercialToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.CommercialAgent);
        var (_, moderatorToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.Moderator);
        var (_, supportToken) = await SeedAndLoginMfaAdminAsync(adminClient, AdminRole.SupportAgent);

        var unauthEx = await Assert.ThrowsAsync<RpcException>(async () =>
            await notifClient.GetUnreadNotificationsCountAsync(new GetUnreadNotificationsCountGrpcRequest()));
        Assert.Equal(StatusCode.Unauthenticated, unauthEx.StatusCode);

        // Trigger 3 distinct real event-driven notifications for the same user (+1 NewDeviceLogin from login = 4):
        // Event 1: Exclusive PromoCode gift
        await promoClient.CreatePromoCodeAsync(new CreatePromoCodeGrpcRequest
        {
            Code = $"GIFT_{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}",
            DiscountPercent = 20,
            MaxUses = 1,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(5).ToString("O"),
            TargetUserId = user.ToString("D")
        }, headers: AuthHeaders(commercialToken));

        // Event 2: AbuseReport resolved by Admin
        var reportRes = await moderationClient.SubmitAbuseReportAsync(new SubmitAbuseReportGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            TargetId = otherUser.ToString("D"),
            TargetType = (int)ReportTargetType.UserProfile,
            Reason = (int)ReportReasonCategory.Spam
        }, headers: AuthHeaders(userToken));
        await moderationClient.ResolveAbuseReportAsync(new ResolveAbuseReportGrpcRequest
        {
            ReportId = reportRes.ReportId,
            PenalizeTarget = false,
            AdminNote = "Reviewed and dismissed after audit."
        }, headers: AuthHeaders(moderatorToken));

        // Event 3: Support Ticket answered by Admin
        var ticketRes = await supportClient.CreateTicketAsync(new CreateTicketGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Subject = "Notification verification ticket",
            Category = (int)TicketCategory.Other,
            Priority = (int)TicketPriority.Low,
            InitialMessageText = "Checking end-to-end notification pipeline."
        }, headers: AuthHeaders(userToken));
        await supportClient.ReplyToTicketByAdminAsync(new ReplyToTicketByAdminGrpcRequest
        {
            TicketId = ticketRes.TicketId,
            MessageText = "All systems operational."
        }, headers: AuthHeaders(supportToken));

        // Wait until all 4 notifications arrive via MassTransit Outbox/Consumers
        var allArrived = await WaitUntilAsync(async () =>
        {
            var countRes = await notifClient.GetUnreadNotificationsCountAsync(
                new GetUnreadNotificationsCountGrpcRequest(),
                headers: AuthHeaders(userToken));
            return countRes.UnreadCount == 4;
        }, TimeSpan.FromSeconds(15));

        Assert.True(allArrived, "Expected 4 unread event-driven notifications to be persisted.");

        // 1. Keyset Pagination on full feed (PageSize = 2 => 2 items + 2 items, strictly UUIDv7 DESC)
        var page1 = await notifClient.GetUserNotificationsAsync(
            new GetUserNotificationsGrpcRequest { UnreadOnly = false, PageSize = 2 },
            headers: AuthHeaders(userToken));
        Assert.True(page1.HasMore);
        Assert.Equal(2, page1.Items.Count);

        var page2 = await notifClient.GetUserNotificationsAsync(
            new GetUserNotificationsGrpcRequest { UnreadOnly = false, Cursor = page1.NextCursor, PageSize = 2 },
            headers: AuthHeaders(userToken));
        Assert.False(page2.HasMore);
        Assert.Equal(2, page2.Items.Count);

        var allItems = page1.Items.Concat(page2.Items).ToList();
        Assert.Contains(allItems, n => n.Type == (int)NotificationType.PromoCodeGiftReceived);
        Assert.Contains(allItems, n => n.Type == (int)NotificationType.AbuseReportStatusUpdated);
        Assert.Contains(allItems, n => n.Type == (int)NotificationType.SupportTicketReplied);

        var newestNotificationId = page1.Items[0].Id;

        // 2. IDOR Protection: otherUser cannot mark user's notification as read
        var idorEx = await Assert.ThrowsAsync<RpcException>(() =>
            notifClient.MarkNotificationAsReadAsync(
                new MarkNotificationAsReadGrpcRequest { NotificationId = newestNotificationId },
                headers: AuthHeaders(otherToken)).ResponseAsync);
        AssertRpcError(idorEx, StatusCode.PermissionDenied, NotificationErrors.UnauthorizedAccess.Code);

        // 3. Single MarkNotificationAsRead + Idempotency (preserves first ReadAtUtc)
        await notifClient.MarkNotificationAsReadAsync(
            new MarkNotificationAsReadGrpcRequest { NotificationId = newestNotificationId },
            headers: AuthHeaders(userToken));

        var afterFirstRead = await notifClient.GetUserNotificationsAsync(
            new GetUserNotificationsGrpcRequest { UnreadOnly = false, PageSize = 1 },
            headers: AuthHeaders(userToken));
        var firstReadTimestamp = Assert.Single(afterFirstRead.Items).ReadAtUtc;
        Assert.NotNull(firstReadTimestamp);

        await Task.Delay(50);

        await notifClient.MarkNotificationAsReadAsync(
            new MarkNotificationAsReadGrpcRequest { NotificationId = newestNotificationId },
            headers: AuthHeaders(userToken));

        var afterSecondRead = await notifClient.GetUserNotificationsAsync(
            new GetUserNotificationsGrpcRequest { UnreadOnly = false, PageSize = 1 },
            headers: AuthHeaders(userToken));
        Assert.Equal(firstReadTimestamp, Assert.Single(afterSecondRead.Items).ReadAtUtc);

        // 4. UnreadOnly = true (uses Partial Index ix_notification_recipient_id_id_unread) with PageSize = 1
        var unreadCountMid = await notifClient.GetUnreadNotificationsCountAsync(
            new GetUnreadNotificationsCountGrpcRequest(),
            headers: AuthHeaders(userToken));
        Assert.Equal(3, unreadCountMid.UnreadCount);

        var unreadPage1 = await notifClient.GetUserNotificationsAsync(
            new GetUserNotificationsGrpcRequest { UnreadOnly = true, PageSize = 1 },
            headers: AuthHeaders(userToken));
        Assert.True(unreadPage1.HasMore);
        Assert.False(Assert.Single(unreadPage1.Items).IsRead);
        Assert.NotEqual(newestNotificationId, unreadPage1.Items[0].Id);

        var unreadPage2 = await notifClient.GetUserNotificationsAsync(
            new GetUserNotificationsGrpcRequest { UnreadOnly = true, Cursor = unreadPage1.NextCursor, PageSize = 1 },
            headers: AuthHeaders(userToken));
        Assert.True(unreadPage2.HasMore);
        Assert.False(Assert.Single(unreadPage2.Items).IsRead);

        // 5. Concurrent Bulk MarkAllNotificationsAsRead (Set-Based ExecuteUpdateAsync -> Zero xmin crashes)
        var bulkTasks = Enumerable.Range(0, 5).Select(_ =>
            notifClient.MarkAllNotificationsAsReadAsync(
                new MarkAllNotificationsAsReadGrpcRequest(),
                headers: AuthHeaders(userToken)).ResponseAsync);

        var bulkResults = await Task.WhenAll(bulkTasks);

        // Across all 5 concurrent bulk calls, the sum of MarkedCount must be strictly 3 (no double counting!)
        Assert.Equal(3, bulkResults.Sum(r => r.MarkedCount));

        var unreadCountAfterBulk = await notifClient.GetUnreadNotificationsCountAsync(
            new GetUnreadNotificationsCountGrpcRequest(),
            headers: AuthHeaders(userToken));
        Assert.Equal(0, unreadCountAfterBulk.UnreadCount);

        var unreadFeedEmpty = await notifClient.GetUserNotificationsAsync(
            new GetUserNotificationsGrpcRequest { UnreadOnly = true },
            headers: AuthHeaders(userToken));
        Assert.Empty(unreadFeedEmpty.Items);

        // 6. Validation & NotFound guards
        var badCursorEx = await Assert.ThrowsAsync<RpcException>(() =>
            notifClient.GetUserNotificationsAsync(
                new GetUserNotificationsGrpcRequest { Cursor = "tampered-cursor" },
                headers: AuthHeaders(userToken)).ResponseAsync);
        AssertRpcError(badCursorEx, StatusCode.InvalidArgument, EkipErrors.InvalidCursor.Code);

        var emptyNotifIdEx = await Assert.ThrowsAsync<RpcException>(() =>
            notifClient.MarkNotificationAsReadAsync(
                new MarkNotificationAsReadGrpcRequest { NotificationId = Guid.Empty.ToString("D") },
                headers: AuthHeaders(userToken)).ResponseAsync);
        AssertRpcError(emptyNotifIdEx, StatusCode.InvalidArgument, NotificationErrors.InvalidNotificationId.Code);

        var notFoundEx = await Assert.ThrowsAsync<RpcException>(() =>
            notifClient.MarkNotificationAsReadAsync(
                new MarkNotificationAsReadGrpcRequest { NotificationId = Guid.CreateVersion7().ToString("D") },
                headers: AuthHeaders(userToken)).ResponseAsync);
        AssertRpcError(notFoundEx, StatusCode.NotFound, NotificationErrors.NotificationNotFound.Code);
    }
}