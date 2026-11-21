using Ekip.Domain.Entities.Support;
using Ekip.Domain.Enums.Support;
using Ekip.Domain.Errors.Support;
using Ekip.Domain.Events.Support;
using Ekip.Domain.UnitTests.Helpers;

namespace Ekip.Domain.UnitTests.Entities;

public sealed class TicketTests
{
    private static readonly DateTime UtcNow = new(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_Should_Validate_Subject_Enums_And_InitialMessage_And_Emit_Event()
    {
        var userId = Guid.CreateVersion7();

        Assert.Throws<ArgumentException>(() =>
            Ticket.Create(Guid.Empty, "Subject", TicketCategory.Technical, TicketPriority.Medium, "Help", UtcNow));

        ResultAssert.Failure(
            Ticket.Create(userId, "ab", TicketCategory.Technical, TicketPriority.Medium, "Help", UtcNow),
            SupportErrors.InvalidSubject);

        ResultAssert.Failure(
            Ticket.Create(userId, new string('s', Ticket.MaxSubjectLength + 1), TicketCategory.Technical, TicketPriority.Medium, "Help", UtcNow),
            SupportErrors.InvalidSubject);

        ResultAssert.Failure(
            Ticket.Create(userId, "Payment issue", (TicketCategory)99, TicketPriority.Medium, "Help", UtcNow),
            SupportErrors.InvalidCategory);

        ResultAssert.Failure(
            Ticket.Create(userId, "Payment issue", TicketCategory.Billing, (TicketPriority)99, "Help", UtcNow),
            SupportErrors.InvalidPriority);

        ResultAssert.Failure(
            Ticket.Create(userId, "Payment issue", TicketCategory.Billing, TicketPriority.High, "   ", UtcNow),
            SupportErrors.InvalidMessageText);

        ResultAssert.Failure(
            Ticket.Create(userId, "Payment issue", TicketCategory.Billing, TicketPriority.High, "Msg", UtcNow, [Guid.Empty]),
            SupportErrors.InvalidAttachmentAssetId);

        ResultAssert.Failure(
            Ticket.Create(
                userId, "Payment issue", TicketCategory.Billing, TicketPriority.High, "Msg", UtcNow,
                Enumerable.Range(1, 6).Select(_ => Guid.CreateVersion7())),
            SupportErrors.TooManyAttachments);

        var attachmentId = Guid.CreateVersion7();
        var ticket = ResultAssert.Success(Ticket.Create(
            userId,
            "  Payment deducted twice  ",
            TicketCategory.Billing,
            TicketPriority.Urgent,
            "  My wallet charge was deducted twice.  ",
            UtcNow,
            [attachmentId, attachmentId]));

        Assert.Equal("Payment deducted twice", ticket.Subject);
        Assert.Equal(TicketStatus.Open, ticket.Status);
        var initialMsg = Assert.Single(ticket.Messages);
        Assert.False(initialMsg.IsFromAdmin);
        Assert.Equal("My wallet charge was deducted twice.", initialMsg.MessageText);
        Assert.Single(initialMsg.AttachmentAssetIds);
        ResultAssert.HasDomainEvent<TicketCreatedDomainEvent>(ticket);
    }

    [Fact]
    public void Lifecycle_Assign_AdminReply_UserReply_Resolve_And_Close_Should_Enforce_State_Machine()
    {
        var ownerId = Guid.CreateVersion7();
        var otherUserId = Guid.CreateVersion7();
        var adminId = Guid.CreateVersion7();

        var ticket = ResultAssert.Success(Ticket.Create(
            ownerId,
            "Cannot check in at venue",
            TicketCategory.Technical,
            TicketPriority.High,
            "GPS check-in button shows error.",
            UtcNow));

        // Non-owner cannot reply
        ResultAssert.Failure(
            ticket.AddUserReply(otherUserId, "Hijack reply", UtcNow.AddMinutes(1)),
            SupportErrors.UnauthorizedTicketAccess);

        // Assign to admin transitions Open -> InProgress
        ResultAssert.Success(ticket.AssignToAdmin(adminId, UtcNow.AddMinutes(5)));
        Assert.Equal(adminId, ticket.AssignedAdminId);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);

        // Admin replies -> transitions to AnsweredByAdmin and emits event
        var adminReply = ResultAssert.Success(
            ticket.AddAdminReply(adminId, "  Please enable high-accuracy location mode.  ", UtcNow.AddMinutes(10)));
        Assert.True(adminReply.IsFromAdmin);
        Assert.Equal(TicketStatus.AnsweredByAdmin, ticket.Status);
        ResultAssert.HasDomainEvent<TicketAnsweredByAdminDomainEvent>(ticket);

        // Owner replies back -> transitions AnsweredByAdmin back to InProgress
        var userReply = ResultAssert.Success(
            ticket.AddUserReply(ownerId, "Tried that, now it works!", UtcNow.AddMinutes(15)));
        Assert.False(userReply.IsFromAdmin);
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(3, ticket.Messages.Count);
        ResultAssert.HasDomainEvent<TicketRepliedByUserDomainEvent>(ticket);

        // Resolve and then Close
        ResultAssert.Success(ticket.Resolve(UtcNow.AddMinutes(20)));
        Assert.Equal(TicketStatus.Resolved, ticket.Status);

        var closeTime = UtcNow.AddMinutes(25);
        ResultAssert.Success(ticket.Close(closeTime));
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Equal(closeTime, ticket.ClosedAtUtc);
        ResultAssert.HasDomainEvent<TicketClosedDomainEvent>(ticket);

        // Closed ticket rejects any further replies or status changes
        ResultAssert.Failure(ticket.AddUserReply(ownerId, "One more thing", closeTime.AddMinutes(1)), SupportErrors.TicketAlreadyClosed);
        ResultAssert.Failure(ticket.AddAdminReply(adminId, "Admin note", closeTime.AddMinutes(1)), SupportErrors.TicketAlreadyClosed);
        ResultAssert.Failure(ticket.AssignToAdmin(adminId, closeTime.AddMinutes(1)), SupportErrors.TicketAlreadyClosed);
        ResultAssert.Failure(ticket.Resolve(closeTime.AddMinutes(1)), SupportErrors.TicketAlreadyClosed);
        ResultAssert.Failure(ticket.Close(closeTime.AddMinutes(1)), SupportErrors.TicketAlreadyClosed);
    }
}