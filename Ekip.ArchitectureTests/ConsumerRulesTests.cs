using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using Ekip.Application.Interfaces;
using MassTransit;
using Xunit;

namespace Ekip.ArchitectureTests;

public sealed class ConsumerRulesTests : ArchitectureTestBase
{
    [Fact]
    public void MassTransit_Consumers_Must_Be_Sealed_And_Reside_In_Consumers_Namespace()
    {
        ArchRuleDefinition.Classes()
            .That().Are(ApplicationLayer)
            .And().ImplementInterface(typeof(IConsumer<>))
            .Should().BeSealed()
            .AndShould().ResideInNamespaceMatching("^Ekip\\.Application\\.Consumers(\\..+)?$")
            .AndShould().HaveNameEndingWith("Consumer")
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }

    [Fact]
    public void Consumers_Must_Not_Call_ExecuteInTransactionAsync_Because_Outbox_Already_Provides_Transaction()
    {
        var executeInTransactionMethods = ArchRuleDefinition.MethodMembers()
            .That().AreDeclaredIn(typeof(IUnitOfWork))
            .And().HaveNameStartingWith("ExecuteInTransactionAsync")
            .As("IUnitOfWork.ExecuteInTransactionAsync");

        ArchRuleDefinition.Classes()
            .That().Are(ApplicationLayer)
            .And().ResideInNamespaceMatching("^Ekip\\.Application\\.Consumers(\\..+)?$")
            .Should().NotCallAny(executeInTransactionMethods)
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }
}