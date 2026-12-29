using System.IdentityModel.Tokens.Jwt;
using Ekip.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Ekip.Api.Realtime;

[Authorize]
public sealed class EkipHub(
    IPresenceService presenceService,
    ILogger<EkipHub> logger) : Hub
{
    public const string HubPath = "/hubs/ekip";

    public static string UserGroup(Guid userId) => $"user:{userId:D}";

    public override async Task OnConnectedAsync()
    {
        if (TryGetUserId(out var userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
            await presenceService.TrackConnectedAsync(userId, Context.ConnectionId);
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (TryGetUserId(out var userId))
        {
            try
            {
                await presenceService.TrackDisconnectedAsync(userId, Context.ConnectionId);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to update presence on disconnect for user '{UserId}'.", userId);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task Heartbeat()
    {
        if (TryGetUserId(out var userId))
            await presenceService.TrackConnectedAsync(userId, Context.ConnectionId, Context.ConnectionAborted);
    }

    private bool TryGetUserId(out Guid userId)
    {
        var raw = Context.User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        return Guid.TryParse(raw, out userId) && userId != Guid.Empty;
    }
}