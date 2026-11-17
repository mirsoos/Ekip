using Xunit;

namespace Ekip.IntegrationTests.Infrastructure;

[CollectionDefinition("IntegrationTests", DisableParallelization = true)]
public sealed class IntegrationTestCollection : ICollectionFixture<IntegrationTestWebAppFactory>
{
}