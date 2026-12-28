using Ekip.Api.Grpc.User;
using Ekip.Application.DTOs.AI;
using Ekip.Application.Interfaces;
using Ekip.Domain.Entities.AI;
using Ekip.Domain.Enums.User;
using Ekip.Domain.Errors.AI;
using Ekip.Domain.Events.User;
using Ekip.Domain.Results;
using Ekip.IntegrationTests.Infrastructure;
using Ekip.Persistence.Context;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Features.User;

[Collection("Shutdown")]
public sealed class EmbeddingRetryTests
{
    [Fact]
    public async Task ProviderFailure_PreservesPreviousMetadataUntilVectorCommits()
    {
        var provider = new FlakyProvider();
        await using var host = new TestHost(provider);
        await host.InitializeAsync();
        await new Scenario(host).RunAsync(provider);
    }

    private sealed class TestHost(FlakyProvider provider) : IntegrationTestWebAppFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureServices(s => s.AddSingleton<IEmbeddingService>(provider));
        }
    }

    private sealed class FlakyProvider : IEmbeddingService
    {
        public string ActiveModel => "test";
        public TaskCompletionSource Retrying { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int attempts;

        public async Task<Result<EmbeddingResultDto>> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref attempts) == 1)
                return AiErrors.ProviderUnavailable;
            Retrying.TrySetResult();
            await Resume.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            var vector = new float[UserIdentityVector.VectorDimensions];
            vector[0] = 1;
            return new EmbeddingResultDto(vector, ActiveModel, 1);
        }
    }

    private sealed class Scenario(IntegrationTestWebAppFactory host) : IntegrationTestBase(host)
    {
        public async Task RunAsync(FlakyProvider provider)
        {
            using var channel = CreateGrpcChannel();
            var user = await RegisterTestUserAsync(new UserGrpc.UserGrpcClient(channel), "embed_retry");
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
            await db.UserProfiles.Where(p => p.UserId == user).ExecuteUpdateAsync(s => s.SetProperty(p => p.Bio, "retry"));
            var old = new float[UserIdentityVector.VectorDimensions];
            old[1] = 1;
            db.Add(UserIdentityVector.Create(user, old, Gender.Male, 1990, DateTime.UtcNow).Value);
            await db.SaveChangesAsync();
            var id = Guid.NewGuid();
            var endpoint = await Factory.Services.GetRequiredService<IBus>()
                .GetSendEndpoint(new Uri("queue:user-profile-updated-semantic-vector"));
            await endpoint.Send(new UserProfileUpdatedDomainEvent(user, DateTime.UtcNow), ctx => ctx.MessageId = id);
            try
            {
                await provider.Retrying.Task.WaitAsync(TimeSpan.FromSeconds(15));
                var previous = await db.UserIdentityVectors.AsNoTracking().SingleAsync(v => v.UserId == user);
                Assert.Equal(1990, previous.BirthYear);
                Assert.Equal(old, previous.PersonalityVector);
            }
            finally { provider.Resume.TrySetResult(); }

            Assert.True(await WaitUntilAsync(() => db.Set<InboxState>().AsNoTracking()
                .AnyAsync(x => x.MessageId == id && x.Delivered != null), TimeSpan.FromSeconds(15)));
            var current = await db.UserIdentityVectors.AsNoTracking().SingleAsync(v => v.UserId == user);
            Assert.Equal(1995, current.BirthYear);
            Assert.Equal(1f, current.PersonalityVector[0]);
        }
    }
}
