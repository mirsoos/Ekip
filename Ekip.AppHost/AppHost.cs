var builder = DistributedApplication.CreateBuilder(args);

var postgresPassword = builder.AddParameter("postgres-password", "EkipDevPass123!", secret: true);
var redisPassword = builder.AddParameter("redis-password", "EkipDevPass123!", secret: true);
var rabbitUser = builder.AddParameter("rabbitmq-user", "ekip");
var rabbitPassword = builder.AddParameter("rabbitmq-password", "EkipDevPass123!", secret: true);

var postgres = builder.AddPostgres("postgres", password: postgresPassword, port: 5432)
    .WithDockerfile("docker/postgres")
    .WithVolume("ekip-postgres-data", "/var/lib/postgresql")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithPgWeb();

var storageUser = builder.AddParameter("storage-user", "ekipstorage");
var storagePassword = builder.AddParameter("storage-password", "EkipDevPass123!", secret: true);

var ekipDb = postgres.AddDatabase("EkipDatabase");

#pragma warning disable ASPIRECERTIFICATES001
var redis = builder.AddRedis("redis", port: 6379, password: redisPassword)
    .WithoutHttpsCertificate()
    .WithDataVolume("ekip-redis-data")
    .WithLifetime(ContainerLifetime.Persistent);
#pragma warning restore ASPIRECERTIFICATES001

var rabbitmq = builder.AddRabbitMQ("rabbitmq", userName: rabbitUser, password: rabbitPassword, port: 5672)
    .WithDataVolume("ekip-rabbitmq-data")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithManagementPlugin();

var rustfs = builder.AddContainer("rustfs", "rustfs/rustfs", "latest")
    .WithHttpEndpoint(port: 9000, targetPort: 9000, name: "api", isProxied: false)
    .WithHttpEndpoint(port: 9001, targetPort: 9001, name: "console", isProxied: false)
    .WithEnvironment("RUSTFS_ACCESS_KEY", storageUser)
    .WithEnvironment("RUSTFS_SECRET_KEY", storagePassword)
    .WithEnvironment("RUSTFS_ADDRESS", ":9000")
    .WithEnvironment("RUSTFS_CONSOLE_ENABLE", "true")
    .WithEnvironment("RUSTFS_CONSOLE_ADDRESS", ":9001")
    .WithArgs("/data")
    .WithVolume("ekip-rustfs-data", "/data")
    .WithLifetime(ContainerLifetime.Persistent);

builder.AddProject<Projects.Ekip_Api>("ekip-api")
    .WithReference(ekipDb)
    .WithReference(redis)
    .WithReference(rabbitmq)
    .WaitFor(ekipDb)
    .WaitFor(redis)
    .WaitFor(rabbitmq)
    .WaitFor(rustfs);

builder.Build().Run();