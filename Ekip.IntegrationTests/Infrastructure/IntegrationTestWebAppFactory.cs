using Ekip.Persistence.Context;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MassTransit;
using Npgsql;
using Xunit;

namespace Ekip.IntegrationTests.Infrastructure;

public class IntegrationTestWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly IntegrationTestTargets targets;
    private bool started;

    public IntegrationTestWebAppFactory()
    {
        targets = IntegrationTestTargets.FromEnvironment();
        targets.AcquireLeases();
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("ConnectionStrings__EkipDatabase", targets.Postgres);
        Environment.SetEnvironmentVariable("ConnectionStrings__redis", targets.Redis);
        Environment.SetEnvironmentVariable("ConnectionStrings__rabbitmq", targets.RabbitMq);
        Environment.SetEnvironmentVariable("ObjectStorage__ServiceUrl", targets.Storage);
        Environment.SetEnvironmentVariable("ObjectStorage__PublicServiceUrl", targets.Storage);
        Environment.SetEnvironmentVariable("ObjectStorage__PublicCdnBaseUrl", "");
        Environment.SetEnvironmentVariable("ObjectStorage__AccessKey", targets.StorageAccessKey);
        Environment.SetEnvironmentVariable("ObjectStorage__SecretKey", targets.StorageSecretKey);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.Configure<MassTransitHostOptions>(o =>
            {
                o.WaitUntilStarted = true;
                o.StopTimeout = TimeSpan.FromSeconds(30);
            });
            services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(45));
        });
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ObjectStorage:ServiceUrl"] = targets.Storage,
                ["ObjectStorage:PublicServiceUrl"] = targets.Storage,
                ["ObjectStorage:PublicCdnBaseUrl"] = "",
                ["ObjectStorage:AccessKey"] = targets.StorageAccessKey,
                ["ObjectStorage:SecretKey"] = targets.StorageSecretKey,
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
        var optionsBuilder = new DbContextOptionsBuilder<EkipDbContext>();
        optionsBuilder.UseNpgsql(targets.Postgres, options =>
        {
            options.UseVector();
            options.UseNetTopologySuite();
        });
        optionsBuilder.UseSnakeCaseNamingConvention();
        await using var dbContext = new EkipDbContext(optionsBuilder.Options);
        // The runner provides fresh containers. Never delete or reset a target here.
        await dbContext.Database.MigrateAsync();
        _ = Services;
        started = true;
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            if (started)
            {
                started = false;
                // Keep the bus, delivery service and logging providers alive until
                // transactional work has committed. Stop the bus only via its host.
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
                await using var connection = new NpgsqlConnection(targets.Postgres);
                await connection.OpenAsync(timeout.Token);
                await using var pending = new NpgsqlCommand("""
                    SELECT EXISTS (SELECT FROM outbox_message)
                        OR EXISTS (SELECT FROM outbox_state)
                        OR EXISTS (SELECT FROM inbox_state WHERE delivered IS NULL)
                    """, connection);
                while ((bool)(await pending.ExecuteScalarAsync(timeout.Token))!)
                    await Task.Delay(50, timeout.Token);
            }
        }
        finally
        {
            try { await base.DisposeAsync(); }
            finally { targets.Dispose(); }
        }
    }
}
