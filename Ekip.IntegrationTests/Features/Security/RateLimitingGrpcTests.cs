using Ekip.Api.gRPC;
using Ekip.Api.Grpc.Ai;
using Ekip.Api.Grpc.User;
using Ekip.Api.Options;
using Ekip.Application.Interfaces;
using Ekip.IntegrationTests.Infrastructure;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Ekip.IntegrationTests.Features.Security;

[Collection("IntegrationTests")]
public sealed class RateLimitingGrpcTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task RedisGcraRateLimiter_ShouldEnforceBurst_IsolateSubjects_And_RefillOverTime()
    {
        using var scope = Factory.Services.CreateScope();
        var limiter = scope.ServiceProvider.GetRequiredService<IRateLimiterService>();

        var policy = $"test_gcra_{Guid.NewGuid():N}";
        var userA = $"u:{Guid.CreateVersion7():N}";
        var userB = $"u:{Guid.CreateVersion7():N}";

        // Limit=1/s, Burst=3 -> 3 immediate allowed, 4th rejected
        var r1 = await limiter.CheckAsync(policy, userA, limit: 1, windowSeconds: 1, burst: 3);
        var r2 = await limiter.CheckAsync(policy, userA, limit: 1, windowSeconds: 1, burst: 3);
        var r3 = await limiter.CheckAsync(policy, userA, limit: 1, windowSeconds: 1, burst: 3);
        var r4 = await limiter.CheckAsync(policy, userA, limit: 1, windowSeconds: 1, burst: 3);

        Assert.True(r1.Allowed);
        Assert.Equal(2, r1.Remaining);
        Assert.True(r2.Allowed);
        Assert.Equal(1, r2.Remaining);
        Assert.True(r3.Allowed);
        Assert.Equal(0, r3.Remaining);

        Assert.False(r4.Allowed);
        Assert.True(r4.RetryAfterSeconds >= 1);

        // User B behind the same NAT/IP is unaffected
        var rB = await limiter.CheckAsync(policy, userB, limit: 1, windowSeconds: 1, burst: 3);
        Assert.True(rB.Allowed);

        // Wait just over 1 emission interval (1s) -> 1 token refills
        await Task.Delay(1100);
        var refilled = await limiter.CheckAsync(policy, userA, limit: 1, windowSeconds: 1, burst: 3);
        Assert.True(refilled.Allowed);
    }

    [Fact]
    public async Task GrpcRateLimitInterceptor_SendAiMessage_ShouldReturnResourceExhausted_WithTrailers()
    {
        using var channel = CreateGrpcChannel();
        var userClient = new UserGrpc.UserGrpcClient(channel);
        var aiClient = new AiGrpc.AiGrpcClient(channel);

        var (_, tokenA) = await RegisterAndLoginTestUserAsync(userClient, "rl_ai_a");
        var (_, tokenB) = await RegisterAndLoginTestUserAsync(userClient, "rl_ai_b");

        var convA = await aiClient.StartAiConversationAsync(
            new StartAiConversationGrpcRequest { ContextMode = 1, Title = "Rate limit test A" },
            headers: AuthHeaders(tokenA));

        var convB = await aiClient.StartAiConversationAsync(
            new StartAiConversationGrpcRequest { ContextMode = 1, Title = "Rate limit test B" },
            headers: AuthHeaders(tokenB));

        var rateLimitOptions = Factory.Services.GetRequiredService<IOptions<RateLimitOptions>>().Value;
        var burst = rateLimitOptions.Policies["expensive-ai"].Burst;

        // Allow up to configured Burst immediate calls for user A
        for (var i = 1; i <= burst; i++)
        {
            var reply = await aiClient.SendAiMessageAsync(new SendAiMessageGrpcRequest
            {
                ConversationId = convA.ConversationId,
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Content = $"Hello #{i}"
            }, headers: AuthHeaders(tokenA));

            Assert.NotEmpty(reply.ReplyContent);
        }

        // Next immediate call for user A must hit ResourceExhausted with standard trailers
        var ex = await Assert.ThrowsAsync<RpcException>(async () =>
        {
            await aiClient.SendAiMessageAsync(new SendAiMessageGrpcRequest
            {
                ConversationId = convA.ConversationId,
                IdempotencyKey = Guid.CreateVersion7().ToString("D"),
                Content = $"Hello #{burst + 1}"
            }, headers: AuthHeaders(tokenA));
        });
        Assert.Equal(StatusCode.ResourceExhausted, ex.StatusCode);
        Assert.Equal(GrpcRateLimitInterceptor.RateLimitExceededCode, ex.Trailers.GetValue(GrpcRateLimitInterceptor.ErrorCodeTrailer));
        Assert.Equal("expensive-ai", ex.Trailers.GetValue(GrpcRateLimitInterceptor.PolicyTrailer));
        Assert.True(int.TryParse(ex.Trailers.GetValue(GrpcRateLimitInterceptor.RetryAfterSecondsTrailer), out var retryAfter) && retryAfter >= 1);

        // User B on the same IP must still succeed immediately
        var replyB = await aiClient.SendAiMessageAsync(new SendAiMessageGrpcRequest
        {
            ConversationId = convB.ConversationId,
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Content = "Hello from user B"
        }, headers: AuthHeaders(tokenB));
        Assert.NotEmpty(replyB.ReplyContent);
    }

    [Fact]
    public void RateLimitOptionsValidator_ShouldRejectMissingDefaultPolicy_AndInvalidMethodReferences()
    {
        var validator = new RateLimitOptionsValidator();
        var options = new RateLimitOptions
        {
            Enabled = true,
            DefaultPolicy = "missing-default",
            Policies = new Dictionary<string, RateLimitPolicyOptions>
            {
                ["ok"] = new() { Limit = 10, WindowSeconds = 60, Burst = 3, KeyStrategy = RateLimitKeyStrategy.UserId }
            },
            MethodPolicies = new Dictionary<string, string>
            {
                ["/ekip.ai.v1.AiGrpc/SendAiMessage"] = "unknown-policy"
            }
        };

        var result = validator.Validate(null, options);
        Assert.True(result.Failed);
        Assert.Contains(result.Failures, f => f.Contains("DefaultPolicy"));
        Assert.Contains(result.Failures, f => f.Contains("unknown-policy"));
    }
}