using Ekip.Domain.Results;

namespace Ekip.Domain.Errors.Support;

public static class SupportErrors
{
    public static readonly Error InvalidTicketId = Error.Validation(
        "SUPPORT.INVALID_TICKET_ID",
        "TicketId is required and cannot be empty.");

    public static readonly Error InvalidSubject = Error.Validation(
        "SUPPORT.INVALID_SUBJECT",
        "Ticket subject must be between 3 and 250 characters.");

    public static readonly Error InvalidCategory = Error.Validation(
        "SUPPORT.INVALID_CATEGORY",
        "The specified ticket category is invalid.");

    public static readonly Error InvalidPriority = Error.Validation(
        "SUPPORT.INVALID_PRIORITY",
        "The specified ticket priority is invalid.");

    public static readonly Error InvalidMessageText = Error.Validation(
        "SUPPORT.INVALID_MESSAGE_TEXT",
        "Ticket message text must be between 1 and 4000 characters.");

    public static readonly Error TooManyAttachments = Error.Validation(
        "SUPPORT.TOO_MANY_ATTACHMENTS",
        "A ticket message cannot attach more than 5 files.");

    public static readonly Error InvalidAttachmentAssetId = Error.Validation(
        "SUPPORT.INVALID_ATTACHMENT_ASSET_ID",
        "Attachment MediaAssetId cannot be an empty GUID.");

    public static readonly Error UnauthorizedTicketAccess = Error.Forbidden(
        "SUPPORT.UNAUTHORIZED_ACCESS",
        "Only the ticket owner can view or reply to this ticket.");

    public static readonly Error TicketAlreadyClosed = Error.Conflict(
        "SUPPORT.TICKET_ALREADY_CLOSED",
        "Cannot modify or reply to a ticket that has already been closed.");

    public static readonly Error TicketNotFound = Error.NotFound(
        "SUPPORT.TICKET_NOT_FOUND",
        "The specified support ticket was not found.");
}