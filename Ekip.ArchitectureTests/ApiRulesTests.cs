using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using Xunit;

namespace Ekip.ArchitectureTests;

public sealed class ApiRulesTests : ArchitectureTestBase
{
    [Fact]
    public void Grpc_Services_Must_Be_Sealed()
    {
        ArchRuleDefinition.Classes()
            .That().Are(ApiLayer)
            .And().HaveNameEndingWith("GrpcService")
            .Should().BeSealed()
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }

    [Fact]
    public void Grpc_Services_Must_Not_Depend_On_Repositories_Or_Persistence()
    {
        var writeRepositories = ArchRuleDefinition.Types()
            .That().ResideInNamespaceMatching("^Ekip\\.Application\\.Interfaces\\.Repositories(\\..+)?$")
            .As("Write Repositories");

        ArchRuleDefinition.Classes()
            .That().Are(ApiLayer)
            .And().HaveNameEndingWith("GrpcService")
            .Should().NotDependOnAny(writeRepositories)
            .AndShould().NotDependOnAny(PersistenceLayer)
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }
}