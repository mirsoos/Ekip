using Dapper;
using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Support;
using Ekip.Application.Helpers;
using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Support;
using Ekip.Domain.Enums.Support;

namespace Ekip.Persistence.Queries.Support;

internal sealed class TicketQueries(ISqlConnectionFactory connectionFactory) : ITicketQueries
{
    private const string TicketsSelectClause = """
        SELECT
            id AS Id,
            user_id AS UserId,
            subject AS Subject,
            category AS Category,
            priority AS Priority,
            status AS Status,
            assigned_admin_id AS AssignedAdminId,
            created_at_utc AS CreatedAtUtc,
            updated_at_utc AS UpdatedAtUtc,
            closed_at_utc AS ClosedAtUtc
        FROM ticket
        WHERE user_id = @UserId
        """;

    private const string TicketsOrderLimit = """

        ORDER BY id DESC
        LIMIT @FetchLimit;
        """;

    private const string TicketsFirstPageSql =
        TicketsSelectClause + TicketsOrderLimit;

    private const string TicketsNextPageSql =
        TicketsSelectClause + "\n  AND id < @CursorId" + TicketsOrderLimit;

    private const string GetTicketByIdSql = """
        SELECT
            id AS Id,
            user_id AS UserId,
            subject AS Subject,
            category AS Category,
            priority AS Priority,
            status AS Status,
            assigned_admin_id AS AssignedAdminId,
            created_at_utc AS CreatedAtUtc,
            updated_at_utc AS UpdatedAtUtc,
            closed_at_utc AS ClosedAtUtc
        FROM ticket
        WHERE id = @TicketId;
        """;

    private const string GetTicketMessagesSql = """
        SELECT
            id AS Id,
            ticket_id AS TicketId,
            sender_id AS SenderId,
            is_from_admin AS IsFromAdmin,
            message_text AS MessageText,
            attachment_asset_ids AS AttachmentAssetIds,
            created_at_utc AS CreatedAtUtc
        FROM ticket_message
        WHERE ticket_id = @TicketId
        ORDER BY created_at_utc ASC, id ASC;
        """;

    public async Task<CursorPagedResult<TicketSummaryDto>> GetUserTicketsAsync(
        Guid userId,
        string? cursor,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!CursorCodec.TryDecodeId(cursor, out var cursorId))
            return CursorPagedResult<TicketSummaryDto>.Empty;

        var sql = cursorId.HasValue ? TicketsNextPageSql : TicketsFirstPageSql;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new
            {
                UserId = userId,
                CursorId = cursorId ?? Guid.Empty,
                FetchLimit = pageSize + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<TicketRow>(command);
        var items = rows.Select(r => new TicketSummaryDto(
            r.Id,
            r.UserId,
            r.Subject,
            (TicketCategory)r.Category,
            (TicketPriority)r.Priority,
            (TicketStatus)r.Status,
            r.AssignedAdminId,
            r.CreatedAtUtc,
            r.UpdatedAtUtc,
            r.ClosedAtUtc)).ToList();

        return CursorPagedResult<TicketSummaryDto>.Create(
            items,
            pageSize,
            item => CursorCodec.EncodeId(item.Id));
    }

    public async Task<TicketDetailsDto?> GetTicketDetailsByIdAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);

        var ticketRow = await connection.QuerySingleOrDefaultAsync<TicketRow>(
            new CommandDefinition(GetTicketByIdSql, new { TicketId = ticketId }, cancellationToken: cancellationToken));

        if (ticketRow is null)
            return null;

        var messageRows = await connection.QueryAsync<TicketMessageRow>(
            new CommandDefinition(GetTicketMessagesSql, new { TicketId = ticketId }, cancellationToken: cancellationToken));

        var messages = messageRows.Select(m => new TicketMessageDto(
            m.Id,
            m.TicketId,
            m.SenderId,
            m.IsFromAdmin,
            m.MessageText,
            m.AttachmentAssetIds ?? [],
            m.CreatedAtUtc)).ToList().AsReadOnly();

        return new TicketDetailsDto(
            ticketRow.Id,
            ticketRow.UserId,
            ticketRow.Subject,
            (TicketCategory)ticketRow.Category,
            (TicketPriority)ticketRow.Priority,
            (TicketStatus)ticketRow.Status,
            ticketRow.AssignedAdminId,
            ticketRow.CreatedAtUtc,
            ticketRow.UpdatedAtUtc,
            ticketRow.ClosedAtUtc,
            messages);
    }

    private sealed class TicketRow
    {
        public Guid Id { get; init; }
        public Guid UserId { get; init; }
        public string Subject { get; init; } = null!;
        public int Category { get; init; }
        public int Priority { get; init; }
        public int Status { get; init; }
        public Guid? AssignedAdminId { get; init; }
        public DateTime CreatedAtUtc { get; init; }
        public DateTime? UpdatedAtUtc { get; init; }
        public DateTime? ClosedAtUtc { get; init; }
    }

    private sealed class TicketMessageRow
    {
        public Guid Id { get; init; }
        public Guid TicketId { get; init; }
        public Guid SenderId { get; init; }
        public bool IsFromAdmin { get; init; }
        public string MessageText { get; init; } = null!;
        public Guid[]? AttachmentAssetIds { get; init; }
        public DateTime CreatedAtUtc { get; init; }
    }
}