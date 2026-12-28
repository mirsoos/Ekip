using Xunit;

namespace Ekip.IntegrationTests.Infrastructure;

public sealed class IntegrationTestTargetsTests
{
    private const string Pg = "Host=127.0.0.1;Port=15432;Database=ekip_test_0123456789abcdef0123456789abcdef;Username=postgres;Password=test";
    private const string Redis = "127.0.0.1:16379";
    private const string Rabbit = "amqp://test:test@127.0.0.1:15672";
    private const string Storage = "http://127.0.0.1:19000";
    private const string Access = "test-access";
    private const string Secret = "test-secret";

    [Theory]
    [InlineData(null, Redis, Rabbit)]
    [InlineData(Pg, null, Rabbit)]
    [InlineData(Pg, Redis, null)]
    public void MissingTargetsFailBeforeConnecting(string? pg, string? redis, string? rabbit)
    {
        var error = Assert.Throws<InvalidOperationException>(() => IntegrationTestTargets.Create(pg, redis, rabbit, Storage, Access, Secret));
        Assert.Contains("explicitly", error.Message);
    }

    [Theory]
    [InlineData("postgres")]
    [InlineData("ekip_integration_tests")]
    [InlineData("ekip_test_0123456789abcdef0123456789abcdeg")]
    public void RejectsNonRunDatabase(string database)
    {
        var pg = new Npgsql.NpgsqlConnectionStringBuilder(Pg) { Database = database };
        Assert.Throws<InvalidOperationException>(() => IntegrationTestTargets.Create(pg.ConnectionString, Redis, Rabbit, Storage, Access, Secret));
    }

    [Theory]
    [InlineData("127.0.0.1:6379", Rabbit)]
    [InlineData("example.com:16379", Rabbit)]
    [InlineData(Redis, "amqp://test:test@127.0.0.1:5672")]
    [InlineData(Redis, "amqp://test:test@example.com:15672")]
    public void RejectsSharedOrNonLocalServiceDestinations(string redis, string rabbit)
        => Assert.Throws<InvalidOperationException>(() => IntegrationTestTargets.Create(Pg, redis, rabbit, Storage, Access, Secret));

    [Theory]
    [InlineData(null, Access, Secret)]
    [InlineData(Storage, null, Secret)]
    [InlineData(Storage, Access, null)]
    [InlineData("http://localhost:9000", Access, Secret)]
    [InlineData("http://127.0.0.1:9000", Access, Secret)]
    [InlineData("http://127.0.0.1:16379", Access, Secret)]
    public void RejectsMissingOrUnsafeStorage(string? storage, string? access, string? secret)
        => Assert.Throws<InvalidOperationException>(() => IntegrationTestTargets.Create(Pg, Redis, Rabbit, storage, access, secret));

    [Fact]
    public void DedicatedDestinationsAreAcceptedAndConcurrentReuseIsBlocked()
    {
        using var first = IntegrationTestTargets.Create(Pg, Redis, Rabbit, Storage, Access, Secret);
        using var second = IntegrationTestTargets.Create(Pg, Redis, Rabbit, Storage, Access, Secret);
        using var other = IntegrationTestTargets.Create(Pg.Replace("15432", "25432"), "127.0.0.1:26379", "amqp://test:test@127.0.0.1:25672", "http://127.0.0.1:29000", Access, Secret);
        first.AcquireLeases();
        Assert.Throws<InvalidOperationException>(() => second.AcquireLeases());
        other.AcquireLeases();
    }
}
