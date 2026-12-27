using Ekip.Persistence.Context;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;
using StackExchange.Redis;
using Xunit;

namespace Ekip.IntegrationTests.Infrastructure;

public sealed class IntegrationTestWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private static readonly string TestDbConnectionString =
        Environment.GetEnvironmentVariable("EKIP_TEST_TESTDB") ??
        "Host=localhost;Port=5432;Database=ekip_integration_tests;Username=postgres;Password=EkipDevPass123!;Include Error Detail=true;";

    private static readonly string RedisConnectionString =
        Environment.GetEnvironmentVariable("EKIP_TEST_REDIS") ??
        "localhost:6379,password=EkipDevPass123!";

    private static readonly string RabbitMqConnectionString =
        Environment.GetEnvironmentVariable("EKIP_TEST_RABBITMQ") ??
        "amqp://ekip:EkipDevPass123!@localhost:5672";

    public IntegrationTestWebAppFactory()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("ConnectionStrings__EkipDatabase", TestDbConnectionString);
        Environment.SetEnvironmentVariable("ConnectionStrings__redis", RedisConnectionString);
        Environment.SetEnvironmentVariable("ConnectionStrings__rabbitmq", RabbitMqConnectionString);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:Policies:read-default:Limit"] = "10000",
                ["RateLimiting:Policies:read-default:Burst"] = "5000",
                ["RateLimiting:Policies:write-default:Limit"] = "10000",
                ["RateLimiting:Policies:write-default:Burst"] = "5000",
                ["RateLimiting:Policies:auth-public:Limit"] = "10000",
                ["RateLimiting:Policies:auth-public:Burst"] = "5000",
                ["RateLimiting:Policies:otp-dispatch:Limit"] = "10000",
                ["RateLimiting:Policies:otp-dispatch:Burst"] = "5000",
                ["RateLimiting:Policies:billing-sensitive:Limit"] = "10000",
                ["RateLimiting:Policies:billing-sensitive:Burst"] = "5000",
                ["RateLimiting:Policies:admin-default:Limit"] = "10000",
                ["RateLimiting:Policies:expensive-ai:Limit"] = "20",
                ["RateLimiting:Policies:expensive-ai:Burst"] = "8",
                ["RateLimiting:Policies:admin-default:Burst"] = "5000"
            });
        });
    }

    public async ValueTask InitializeAsync()
    {
        await InitializeDatabaseAsync();

        await ResetRabbitMqQueuesAsync();

        await ResetRedisDatabaseAsync();

        _ = Services;
    }

    private static async Task InitializeDatabaseAsync()
    {
        var optionsBuilder = new DbContextOptionsBuilder<EkipDbContext>();
        optionsBuilder.UseNpgsql(TestDbConnectionString, npgsqlOptions =>
        {
            npgsqlOptions.UseVector();
            npgsqlOptions.UseNetTopologySuite();
        });
        optionsBuilder.UseSnakeCaseNamingConvention();

        await using var dbContext = new EkipDbContext(optionsBuilder.Options);
        await dbContext.Database.EnsureDeletedAsync();
        await dbContext.Database.MigrateAsync();
    }

    private static async Task ResetRabbitMqQueuesAsync()
    {
        try
        {
            var factory = new ConnectionFactory { Uri = new Uri(RabbitMqConnectionString) };
            await using var connection = await factory.CreateConnectionAsync();

            await TryPurgeQueueAsync(connection, "user-registered");
            await TryPurgeQueueAsync(connection, "user-registered_error");

            await TryPurgeQueueAsync(connection, "media-uploaded-nsfw-scan");
            await TryPurgeQueueAsync(connection, "media-uploaded-nsfw-scan_error");
            await TryPurgeQueueAsync(connection, "media-moderation-completed");
            await TryPurgeQueueAsync(connection, "media-moderation-completed_error");
        }
        catch
        {
        }
    }

    private static async Task TryPurgeQueueAsync(IConnection connection, string queueName)
    {
        try
        {
            await using var channel = await connection.CreateChannelAsync();
            await channel.QueuePurgeAsync(queueName);
        }
        catch
        {
        }
    }

    private static async Task ResetRedisDatabaseAsync()
    {
        try
        {
            var options = ConfigurationOptions.Parse(RedisConnectionString);
            options.AllowAdmin = true;

            await using var redis = await ConnectionMultiplexer.ConnectAsync(options);
            var endpoint = redis.GetEndPoints().FirstOrDefault();
            if (endpoint is not null)
            {
                var server = redis.GetServer(endpoint);
                await server.FlushDatabaseAsync();
            }
        }
        catch
        {
        }
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
    }
}