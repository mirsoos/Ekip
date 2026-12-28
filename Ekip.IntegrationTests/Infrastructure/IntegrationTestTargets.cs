using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Npgsql;
using StackExchange.Redis;

namespace Ekip.IntegrationTests.Infrastructure;

// Only the Docker runner's per-run loopback endpoints are supported. Validate every
// setting before opening any connection, including when a single value is missing.
internal sealed class IntegrationTestTargets : IDisposable
{
    private readonly List<FileStream> leases = [];
    public string Postgres { get; }
    public string Redis { get; }
    public string RabbitMq { get; }
    public string Storage { get; }
    public string StorageAccessKey { get; }
    public string StorageSecretKey { get; }

    private IntegrationTestTargets(string postgres, string redis, string rabbitMq, string storage, string accessKey, string secretKey)
        => (Postgres, Redis, RabbitMq, Storage, StorageAccessKey, StorageSecretKey) = (postgres, redis, rabbitMq, storage, accessKey, secretKey);

    public static IntegrationTestTargets FromEnvironment() => Create(
        Environment.GetEnvironmentVariable("EKIP_TEST_TESTDB"),
        Environment.GetEnvironmentVariable("EKIP_TEST_REDIS"),
        Environment.GetEnvironmentVariable("EKIP_TEST_RABBITMQ"),
        Environment.GetEnvironmentVariable("EKIP_TEST_STORAGE"),
        Environment.GetEnvironmentVariable("EKIP_TEST_STORAGE_ACCESS_KEY"),
        Environment.GetEnvironmentVariable("EKIP_TEST_STORAGE_SECRET_KEY"));

    internal static IntegrationTestTargets Create(string? postgres, string? redis, string? rabbitMq, string? storage, string? accessKey, string? secretKey)
    {
        if (string.IsNullOrWhiteSpace(postgres) || string.IsNullOrWhiteSpace(redis) || string.IsNullOrWhiteSpace(rabbitMq) || string.IsNullOrWhiteSpace(storage) || string.IsNullOrWhiteSpace(accessKey) || string.IsNullOrWhiteSpace(secretKey))
            throw new InvalidOperationException("Set EKIP_TEST_TESTDB, EKIP_TEST_REDIS, EKIP_TEST_RABBITMQ, EKIP_TEST_STORAGE, EKIP_TEST_STORAGE_ACCESS_KEY and EKIP_TEST_STORAGE_SECRET_KEY explicitly using the Docker test runner; no local defaults are allowed.");

        var pg = new NpgsqlConnectionStringBuilder(postgres);
        if (!Regex.IsMatch(pg.Database ?? "", "^ekip_test_[0-9a-f]{32}$", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("The PostgreSQL database name must be ekip_test_ followed by a 32-character lowercase run ID.");
        CheckEndpoint(pg.Host, pg.Port, 5432, "PostgreSQL");

        var redisOptions = ConfigurationOptions.Parse(redis);
        if (redisOptions.EndPoints.Count != 1)
            throw new InvalidOperationException("Redis must have exactly one dedicated loopback endpoint.");
        var redisEndpoint = redisOptions.EndPoints[0];
        var (redisHost, redisPort) = redisEndpoint switch
        {
            DnsEndPoint dns => (dns.Host, dns.Port),
            IPEndPoint ip => (ip.Address.ToString(), ip.Port),
            _ => throw new InvalidOperationException("Unsupported Redis endpoint.")
        };
        CheckEndpoint(redisHost, redisPort, 6379, "Redis");
        if (!Uri.TryCreate(rabbitMq, UriKind.Absolute, out var rabbitUri) ||
            rabbitUri.Scheme != "amqp")
            throw new InvalidOperationException("RabbitMQ must be an explicit amqp URI.");
        CheckEndpoint(rabbitUri.Host, rabbitUri.Port, 5672, "RabbitMQ");
        if (!Uri.TryCreate(storage, UriKind.Absolute, out var storageUri) || storageUri.Scheme != "http" || storageUri.AbsolutePath != "/" || !string.IsNullOrEmpty(storageUri.Query) || !string.IsNullOrEmpty(storageUri.UserInfo) || !string.IsNullOrEmpty(storageUri.Fragment))
            throw new InvalidOperationException("Object storage must be an explicit dedicated HTTP endpoint.");
        CheckEndpoint(storageUri.Host, storageUri.Port, 9000, "Object storage");
        if (new[] { pg.Port, redisPort, rabbitUri.Port, storageUri.Port }.Distinct().Count() != 4)
            throw new InvalidOperationException("Each test service must use its own dedicated port.");
        return new IntegrationTestTargets(postgres, redis, rabbitMq, storage, accessKey, secretKey);
    }

    private static void CheckEndpoint(string? host, int port, int defaultPort, string service)
    {
        if (host != "127.0.0.1" || port <= 0 || port == defaultPort)
            throw new InvalidOperationException($"{service} must use a dedicated 127.0.0.1 endpoint on a non-default port supplied by the Docker runner.");
    }

    // Prevent accidental concurrent reuse even if a caller manually reuses one
    // service endpoint with a different database or other connection strings.
    public void AcquireLeases()
    {
        var pg = new NpgsqlConnectionStringBuilder(Postgres);
        var redis = ConfigurationOptions.Parse(Redis).EndPoints[0];
        var rabbit = new Uri(RabbitMq);
        var storage = new Uri(Storage);
        var keys = new[] { $"postgres:{pg.Port}", $"redis:{redis}", $"rabbit:{rabbit.Port}", $"storage:{storage.Port}" };
        try
        {
            foreach (var key in keys.Order(StringComparer.Ordinal))
            {
                var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
                var path = Path.Combine(Path.GetTempPath(), $"ekip-integration-{hash}.lock");
                leases.Add(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
            }
        }
        catch (IOException ex)
        {
            Dispose();
            throw new InvalidOperationException("A test run already owns one of these service endpoints. Start a separate Docker test run.", ex);
        }
    }

    public void Dispose()
    {
        foreach (var lease in leases) lease.Dispose();
        leases.Clear();
    }
}
