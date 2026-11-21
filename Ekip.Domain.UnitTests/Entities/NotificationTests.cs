using Ekip.Domain.Enums.Notification;
using Ekip.Domain.Errors.Notification;
using Ekip.Domain.UnitTests.Helpers;
using NotificationEntity = Ekip.Domain.Entities.Notification.Notification;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class NotificationTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_GuardClauses_Should_Throw_On_Empty_Guids()
    {
        var id = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            NotificationEntity.Create(Guid.Empty, NotificationType.SystemBroadcast, "Title", "Body", UtcNow));

        Assert.Throws<ArgumentException>(() =>
            NotificationEntity.Create(id, NotificationType.FollowRequestReceived, "Title", "Body", UtcNow, actorId: Guid.Empty));

        Assert.Throws<ArgumentException>(() =>
            NotificationEntity.Create(id, NotificationType.EkipCanceled, "Title", "Body", UtcNow, referenceEntityId: Guid.Empty));
    }

    [Theory]
    [InlineData("/ekips/123")]
    [InlineData("ekip://ekips/123")]
    [InlineData("EKIP://profile/456")]
    [InlineData("https://ekip.app/events/789")]
    public void Create_With_Valid_Inputs_And_Safe_DeepLinks_Should_Succeed(string safeDeepLink)
    {
        var recipientId = Guid.CreateVersion7();
        var actorId = Guid.CreateVersion7();
        var refId = Guid.CreateVersion7();

        var notification = ResultAssert.Success(NotificationEntity.Create(
            recipientId,
            NotificationType.FollowRequestReceived,
            "  New Follower  ",
            "  Ali wants to follow you.  ",
            UtcNow,
            actorId: actorId,
            referenceEntityId: refId,
            deepLink: $"  {safeDeepLink}  "));

        Assert.Equal(recipientId, notification.RecipientId);
        Assert.Equal(actorId, notification.ActorId);
        Assert.Equal(refId, notification.ReferenceEntityId);
        Assert.Equal("New Follower", notification.Title);
        Assert.Equal("Ali wants to follow you.", notification.Body);
        Assert.Equal(safeDeepLink, notification.DeepLink);
        Assert.False(notification.IsRead);
        Assert.Null(notification.ReadAtUtc);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("http://insecure.example.com/test")]
    [InlineData("//evil-open-redirect.com/phish")]
    [InlineData("/\\evil-open-redirect.com")]
    [InlineData("/valid\r\nInjected-Header: true")]
    [InlineData("relative/without/leading/slash")]
    public void Create_Should_Reject_Unsafe_Or_Malformed_DeepLinks(string unsafeDeepLink)
    {
        var result = NotificationEntity.Create(
            Guid.CreateVersion7(),
            NotificationType.SystemBroadcast,
            "Alert",
            "Message body",
            UtcNow,
            deepLink: unsafeDeepLink);

        ResultAssert.Failure(result, NotificationErrors.InvalidDeepLink);
    }

    [Fact]
    public void Create_Should_Enforce_SelfNotify_Enum_And_Length_Boundaries()
    {
        var userId = Guid.CreateVersion7();

        ResultAssert.Failure(
            NotificationEntity.Create(userId, (NotificationType)999, "Title", "Body", UtcNow),
            NotificationErrors.InvalidType);

        ResultAssert.Failure(
            NotificationEntity.Create(userId, NotificationType.FollowRequestReceived, "Title", "Body", UtcNow, actorId: userId),
            NotificationErrors.CannotNotifySelf);

        ResultAssert.Failure(
            NotificationEntity.Create(userId, NotificationType.SystemBroadcast, "   ", "Body", UtcNow),
            NotificationErrors.InvalidTitle);

        ResultAssert.Failure(
            NotificationEntity.Create(userId, NotificationType.SystemBroadcast, new string('t', NotificationEntity.MaxTitleLength + 1), "Body", UtcNow),
            NotificationErrors.InvalidTitle);

        ResultAssert.Failure(
            NotificationEntity.Create(userId, NotificationType.SystemBroadcast, "Title", "   ", UtcNow),
            NotificationErrors.InvalidBody);

        ResultAssert.Failure(
            NotificationEntity.Create(userId, NotificationType.SystemBroadcast, "Title", new string('b', NotificationEntity.MaxBodyLength + 1), UtcNow),
            NotificationErrors.InvalidBody);

        ResultAssert.Failure(
            NotificationEntity.Create(
                userId,
                NotificationType.SystemBroadcast,
                "Title",
                "Body",
                UtcNow,
                deepLink: "/" + new string('a', NotificationEntity.MaxDeepLinkLength)),
            NotificationErrors.InvalidDeepLink);
    }

    [Fact]
    public void MarkAsRead_Should_Be_Idempotent_And_Preserve_First_ReadAtUtc()
    {
        var notification = ResultAssert.Success(NotificationEntity.Create(
            Guid.CreateVersion7(),
            NotificationType.SystemBroadcast,
            "Welcome",
            "Welcome to Ekip!",
            UtcNow));

        var firstReadTime = UtcNow.AddMinutes(5);
        notification.MarkAsRead(firstReadTime);

        Assert.True(notification.IsRead);
        Assert.Equal(firstReadTime, notification.ReadAtUtc);

        notification.MarkAsRead(firstReadTime.AddMinutes(10));
        Assert.Equal(firstReadTime, notification.ReadAtUtc);
    }
}