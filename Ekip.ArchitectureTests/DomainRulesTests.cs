using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using Ekip.Domain.Base;
using Ekip.Domain.Results;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace Ekip.ArchitectureTests;

public sealed partial class DomainRulesTests : ArchitectureTestBase
{
    [GeneratedRegex(@"^[A-Z0-9_]+\.[A-Z0-9_]+$", RegexOptions.CultureInvariant)]
    private static partial Regex ErrorCodePattern();

    [Fact]
    public void AppendOnly_Entities_Must_Be_AggregateRoots_And_Immutable()
    {
        ArchRuleDefinition.Classes()
            .That().Are(DomainLayer)
            .And().ImplementInterface(typeof(IAppendOnlyEntity))
            .Should().ImplementInterface(typeof(IAggregateRoot))
            .AndShould().NotImplementInterface(typeof(ISoftDeletable))
            .AndShould().NotImplementInterface(typeof(IAuditableEntity))
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }

    [Fact]
    public void All_Domain_Errors_Must_Have_Unique_Valid_Codes()
    {
        var errorFields = DomainAssembly.GetTypes()
            .Where(t => t.IsClass)
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(f => typeof(Error).IsAssignableFrom(f.FieldType))
            .ToList();

        var seenCodes = new HashSet<string>(StringComparer.Ordinal);
        var invalidCodes = new List<string>();
        var duplicateCodes = new List<string>();

        foreach (var field in errorFields)
        {
            if (field.GetValue(null) is not Error error || error == Error.None)
                continue;

            if (!ErrorCodePattern().IsMatch(error.Code))
                invalidCodes.Add($"{field.DeclaringType?.Name}.{field.Name} => '{error.Code}'");

            if (!seenCodes.Add(error.Code))
                duplicateCodes.Add($"{field.DeclaringType?.Name}.{field.Name} => '{error.Code}'");
        }

        Assert.Empty(invalidCodes);
        Assert.Empty(duplicateCodes);
    }

    [Fact]
    public void ValueObjects_Must_Be_Sealed()
    {
        var valueObjectTypes = ArchRuleDefinition.Types()
            .That().ResideInNamespaceMatching("^Ekip\\.Domain\\.ValueObjects(\\..+)?$")
            .As("ValueObjects");

        ArchRuleDefinition.Classes()
            .That().Are(valueObjectTypes)
            .Should().BeSealed()
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }

    [Fact]
    public void Domain_Events_Must_Be_Sealed_And_Implement_IDomainEvent()
    {
        var domainEventTypes = ArchRuleDefinition.Types()
            .That().ResideInNamespaceMatching("^Ekip\\.Domain\\.Events(\\..+)?$")
            .As("DomainEvents");

        ArchRuleDefinition.Classes()
            .That().Are(domainEventTypes)
            .Should().ImplementInterface(typeof(IDomainEvent))
            .AndShould().BeSealed()
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }

    [Fact]
    public void Entity_Properties_Must_Not_Have_Public_Setters()
    {
        var entityTypes = DomainAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(Entity).IsAssignableFrom(t));

        var violatingProperties = new List<string>();

        foreach (var entityType in entityTypes)
        {
            var publicProperties = entityType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (var prop in publicProperties)
            {
                var setter = prop.GetSetMethod(nonPublic: false);
                if (setter != null)
                {
                    violatingProperties.Add($"{entityType.Name}.{prop.Name}");
                }
            }
        }

        Assert.Empty(violatingProperties);
    }

    [Fact]
    public void Entity_Collections_Must_Be_ReadOnly()
    {
        var entityTypes = DomainAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(Entity).IsAssignableFrom(t));

        var violatingProperties = new List<string>();

        foreach (var entityType in entityTypes)
        {
            var publicProperties = entityType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            foreach (var prop in publicProperties)
            {
                var propType = prop.PropertyType;
                if (propType == typeof(string) || propType.IsArray)
                    continue;

                if (typeof(System.Collections.IEnumerable).IsAssignableFrom(propType))
                {
                    var isReadOnly = propType.IsGenericType &&
                        (propType.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>) ||
                         propType.GetGenericTypeDefinition() == typeof(IReadOnlyList<>));

                    if (!isReadOnly && (typeof(System.Collections.ICollection).IsAssignableFrom(propType) ||
                                       typeof(System.Collections.IList).IsAssignableFrom(propType)))
                    {
                        violatingProperties.Add($"{entityType.Name}.{prop.Name} ({propType.Name})");
                    }
                }
            }
        }

        Assert.Empty(violatingProperties);
    }
}