using System.Security.Claims;
using Grpc.Core;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Ekip.Api.gRPC;

internal static class ServerCallContextExtensions
{
    public static Guid GetAuthenticatedUserId(this ServerCallContext context)
    {
        var sub = context.GetHttpContext().User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        if (Guid.TryParseExact(sub, "D", out var userId) && userId != Guid.Empty)
            return userId;

        throw new RpcException(new Status(StatusCode.Unauthenticated, "Authenticated user claim is missing or invalid."));
    }

    public static Guid? TryGetAuthenticatedUserId(this ServerCallContext context)
    {
        var user = context.GetHttpContext().User;
        if (user.Identity?.IsAuthenticated != true)
            return null;

        var actorType = user.FindFirst(AdminAuthConstants.ActorTypeClaim)?.Value;
        if (string.Equals(actorType, AdminAuthConstants.AdminActorTypeValue, StringComparison.Ordinal))
            return null;

        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParseExact(sub, "D", out var userId) && userId != Guid.Empty
            ? userId
            : null;
    }

    public static Guid GetAuthenticatedSessionId(this ServerCallContext context)
    {
        var sid = context.GetHttpContext().User.FindFirst(JwtRegisteredClaimNames.Sid)?.Value;
        if (Guid.TryParseExact(sid, "D", out var sessionId) && sessionId != Guid.Empty)
            return sessionId;

        throw new RpcException(new Status(StatusCode.Unauthenticated, "Authenticated session claim is missing or invalid."));
    }

    public static string? ResolveClientIpAddress(this ServerCallContext context, string? requestedIpAddress)
    {
        if (!string.IsNullOrWhiteSpace(requestedIpAddress))
            return requestedIpAddress;

        return context.GetHttpContext().Connection.RemoteIpAddress?.ToString();
    }
}