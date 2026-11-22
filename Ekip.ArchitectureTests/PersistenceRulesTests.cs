using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ekip.ArchitectureTests;

public sealed class PersistenceRulesTests : ArchitectureTestBase
{
    [Fact]
    public void Repository_And_Query_Implementations_Must_Be_Internal_And_Sealed()
    {
        ArchRuleDefinition.Classes()
            .That().Are(PersistenceLayer)
            .And().HaveNameEndingWith("Repository")
            .Or().Are(PersistenceLayer)
            .And().HaveNameEndingWith("Queries")
            .Should().BeSealed()
            .AndShould().NotBePublic()
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }

    [Fact]
    public void Entity_Configurations_Must_Be_Sealed_And_Implement_IEntityTypeConfiguration()
    {
        ArchRuleDefinition.Classes()
            .That().Are(PersistenceLayer)
            .And().HaveNameEndingWith("Configuration")
            .Should().BeSealed()
            .AndShould().ImplementInterface(typeof(IEntityTypeConfiguration<>))
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }
}