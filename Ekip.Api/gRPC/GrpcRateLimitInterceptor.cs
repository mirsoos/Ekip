using Ekip.Api.Options;
using Ekip.Application.DTOs.RateLimiting;
using Ekip.Application.Interfaces;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.Extensions.Options;
using System.Globalization;

namespace Ekip.Api.gRPC;

public sealed class GrpcRateLimitInterceptor(
    IRateLimiterService rateLimiter,
    IOptions<RateLimitOptions> optionsAccessor,
    ILogger<GrpcRateLimitInterceptor> logger) : Interceptor
{
    public const string ErrorCodeTrailer = "x-error-code";
    public const string RetryAfterSecondsTrailer = "x-retry-after-seconds";
    public const string PolicyTrailer = "x-rate-limit-policy";

    public const string RateLimitExceededCode = "GENERAL.RATE_LIMIT_EXCEEDED";
    public const string RateLimitUnavailableCode = "GENERAL.RATE_LIMIT_UNAVAILABLE";

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        await EnforceAsync(context);
        return await continuation(request, context);
    }

    public override async Task<TResponse> ClientStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream,
        ServerCallContext context,
        ClientStreamingServerMethod<TRequest, TResponse> continuation)
    {
        await EnforceAsync(context);
        return await continuation(requestStream, context);
    }

    public override async Task ServerStreamingServerHandler<TRequest, TResponse>(
        TRequest request,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        ServerStreamingServerMethod<TRequest, TResponse> continuation)
    {
        await EnforceAsync(context);
        await continuation(request, responseStream, context);
    }

    public override async Task DuplexStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        DuplexStreamingServerMethod<TRequest, TResponse> continuation)
    {
        await EnforceAsync(context);
        await continuation(requestStream, responseStream, context);
    }

    private async Task EnforceAsync(ServerCallContext context)
    {
        var options = optionsAccessor.Value;
        if (!options.Enabled)
            return;

        var (policyName, policy) = ResolvePolicy(options, context.Method);
        if (policy is null)
            return;

        var subjectKey = ResolveSubjectKey(context, policy.KeyStrategy);

        RateLimitResultDto result;
        try
        {
            result = await rateLimiter.CheckAsync(
                policyName,
                subjectKey,
                policy.Limit,
                policy.WindowSeconds,
                policy.Burst,
                context.CancellationToken);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (policy.FailClosed)
            {
                logger.LogError(
                    ex,
                    "Rate limiter backend failed for Fail-Closed policy '{Policy}' on method '{Method}'. Blocking request.",
                    policyName,
                    context.Method);

                var trailers = new Metadata
                {
                    { ErrorCodeTrailer, RateLimitUnavailableCode },
                    { PolicyTrailer, policyName }
                };

                throw new RpcException(
                    new Status(StatusCode.Unavailable, "Service is temporarily unavailable. Please try again shortly."),
                    trailers);
            }

            logger.LogWarning(
                ex,
                "Rate limiter backend failed for Fail-Open policy '{Policy}' on method '{Method}'. Allowing request.",
                policyName,
                context.Method);

            return;
        }

        if (result.Allowed)
            return;

        var exceededTrailers = new Metadata
        {
            { ErrorCodeTrailer, RateLimitExceededCode },
            { RetryAfterSecondsTrailer, result.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture) },
            { PolicyTrailer, policyName }
        };

        throw new RpcException(
            new Status(StatusCode.ResourceExhausted, "Too many requests. Please slow down and try again shortly."),
            exceededTrailers);
    }

    private static (string PolicyName, RateLimitPolicyOptions? Policy) ResolvePolicy(
        RateLimitOptions options,
        string method)
    {
        if (options.MethodPolicies.TryGetValue(method, out var exactPolicyName) &&
            options.Policies.TryGetValue(exactPolicyName, out var exactPolicy))
        {
            return (exactPolicyName, exactPolicy);
        }

        // Longest matching prefix wins (e.g. "/ekip.admin.v1.AdminGrpc/" matches all admin RPCs).
        string? bestPattern = null;
        string? bestPolicyName = null;
        foreach (var (pattern, candidatePolicyName) in options.MethodPolicies)
        {
            if (!method.StartsWith(pattern, StringComparison.OrdinalIgnoreCase))
                continue;

            if (bestPattern is null || pattern.Length > bestPattern.Length)
            {
                bestPattern = pattern;
                bestPolicyName = candidatePolicyName;
            }
        }

        if (bestPolicyName is not null && options.Policies.TryGetValue(bestPolicyName, out var prefixPolicy))
            return (bestPolicyName, prefixPolicy);

        return options.Policies.TryGetValue(options.DefaultPolicy, out var defaultPolicy)
            ? (options.DefaultPolicy, defaultPolicy)
            : (options.DefaultPolicy, null);
    }

    private static string ResolveSubjectKey(ServerCallContext context, RateLimitKeyStrategy strategy)
    {
        var httpContext = context.GetHttpContext();
        var userId = httpContext.User.Identity?.IsAuthenticated == true
            ? httpContext.User.FindFirst("sub")?.Value
            : null;

        if (strategy is RateLimitKeyStrategy.UserId or RateLimitKeyStrategy.UserOrIp &&
            !string.IsNullOrWhiteSpace(userId))
        {
            return $"u:{userId}";
        }

        var remoteIp = httpContext.Connection.RemoteIpAddress;
        if (remoteIp is null)
            return "ip:unknown";

        var normalized = remoteIp.IsIPv4MappedToIPv6
            ? remoteIp.MapToIPv4().ToString()
            : remoteIp.ToString();

        return $"ip:{normalized}";
    }
}