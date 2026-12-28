using System.Reflection;
using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Ekip.ArchitectureTests;

public sealed class ApiRulesTests : ArchitectureTestBase
{
    // Fail-closed allowlist of intentionally unauthenticated (or optionally authenticated) gRPC RPCs.
    // Every other gRPC method must require [Authorize] on either the class or the method.
    private static readonly HashSet<string> ExplicitlyPublicGrpcMethods = new(StringComparer.Ordinal)
    {
        // UserGrpcService (auth/OAuth/OTP public entry points)
        "UserGrpcService.RegisterUser",
        "UserGrpcService.Login",
        "UserGrpcService.RefreshToken",
        "UserGrpcService.LoginWithOAuth",
        "UserGrpcService.CompleteOAuthRegistration",
        "UserGrpcService.RequestOtp",
        "UserGrpcService.VerifyRegisterOtp",
        "UserGrpcService.LoginWithOtp",
        "UserGrpcService.ResetPasswordWithOtp",
        "UserGrpcService.CompleteTwoFactorLogin",
        "UserGrpcService.CheckUsernameAvailability",

        // EkipGrpcService (public reads with optional JWT)
        "EkipGrpcService.GetEkipDetails",
        "EkipGrpcService.GetEkipFeed",

        // LocationGrpcService (public geography catalog)
        "LocationGrpcService.GetActiveCountries",
        "LocationGrpcService.GetCountryByIsoCode",
        "LocationGrpcService.GetProvincesByCountry",
        "LocationGrpcService.GetCitiesByProvince",
        "LocationGrpcService.SearchCities",
        "LocationGrpcService.FindNearestCity",

        // AdminGrpcService (admin login/refresh entry points)
        "AdminGrpcService.AdminLogin",
        "AdminGrpcService.AdminRefreshToken",

        // ConfigurationGrpcService (public settings)
        "ConfigurationGrpcService.GetPublicSettings",
        "ConfigurationGrpcService.GetPublicSettingByKey",

        // TrendGrpcService (public trends with optional JWT logging)
        "TrendGrpcService.GetCityTrends",
        "TrendGrpcService.GetPopularSearchQueries",
        "TrendGrpcService.LogSearchQuery",

        // MediaGrpcService (public reads with optional JWT)
        "MediaGrpcService.GetMediaAsset",
        "MediaGrpcService.GetMediaReadUrl"
    };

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

    [Fact]
    public void Grpc_Service_Methods_Must_Require_Authorize_Or_Be_Explicitly_Public()
    {
        var grpcServiceTypes = ApiAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && t.Name.EndsWith("GrpcService", StringComparison.Ordinal))
            .ToList();

        var unprotectedUnexpected = new List<string>();
        var staleAllowlistEntries = new HashSet<string>(ExplicitlyPublicGrpcMethods, StringComparer.Ordinal);

        foreach (var serviceType in grpcServiceTypes)
        {
            var classHasAuthorize = serviceType.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any();

            var rpcMethods = serviceType
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.IsVirtual && m.GetBaseDefinition().DeclaringType != serviceType);

            foreach (var method in rpcMethods)
            {
                var key = $"{serviceType.Name}.{method.Name}";
                var methodHasAllowAnonymous = method.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any();
                var methodHasAuthorize = method.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any();
                var isProtected = (classHasAuthorize || methodHasAuthorize) && !methodHasAllowAnonymous;

                if (isProtected)
                    continue;

                if (ExplicitlyPublicGrpcMethods.Contains(key))
                    staleAllowlistEntries.Remove(key);
                else
                    unprotectedUnexpected.Add(key);
            }
        }

        Assert.Empty(unprotectedUnexpected);
        Assert.Empty(staleAllowlistEntries);
    }

    [Fact]
    public void Controllers_Must_Be_Sealed_And_Not_Depend_On_Repositories_Or_Persistence()
    {
        var writeRepositories = ArchRuleDefinition.Types()
            .That().ResideInNamespaceMatching("^Ekip\\.Application\\.Interfaces\\.Repositories(\\..+)?$")
            .As("Write Repositories");

        ArchRuleDefinition.Classes()
            .That().Are(ApiLayer)
            .And().AreAssignableTo(typeof(ControllerBase))
            .Should().BeSealed()
            .AndShould().NotDependOnAny(writeRepositories)
            .AndShould().NotDependOnAny(PersistenceLayer)
            .WithoutRequiringPositiveResults()
            .Check(EkipArchitecture);
    }
}
