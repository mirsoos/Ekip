using Ekip.Api.Grpc.User;
using Ekip.Domain.Entities.Admin;
using Ekip.Domain.Entities.Location;
using Ekip.Domain.Entities.Subscription;
using Ekip.Domain.Enums.User;
using Ekip.Domain.ValueObjects.Ekip;
using Ekip.Domain.ValueObjects.Subscription;
using Ekip.Persistence.Context;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ekip.IntegrationTests.Infrastructure;

public abstract class IntegrationTestBase(IntegrationTestWebAppFactory factory)
{
    protected IntegrationTestWebAppFactory Factory { get; } = factory;

    protected GrpcChannel CreateGrpcChannel() =>
        GrpcChannel.ForAddress(
            "http://localhost",
            new GrpcChannelOptions { HttpClient = Factory.CreateDefaultClient() });

    protected async Task<Guid> RegisterTestUserAsync(
        UserGrpc.UserGrpcClient userClient,
        string prefix = "user",
        Gender gender = Gender.Male,
        string birthDate = "1995-01-01")
    {
        await EnsureFreeTierSubscriptionPlanExistsAsync();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var response = await userClient.RegisterUserAsync(new RegisterUserGrpcRequest
        {
            IdempotencyKey = Guid.CreateVersion7().ToString("D"),
            Username = $"{prefix}_{suffix}",
            Password = "StrongPassword123!",
            FirstName = "Test",
            LastName = prefix,
            UserGender = (int)gender,
            BirthDate = birthDate,
            Email = $"{prefix}_{suffix}@ekip.app"
        });

        return Guid.Parse(response.UserId);
    }

    protected async Task EnsureFreeTierSubscriptionPlanExistsAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var exists = await db.Set<SubscriptionPlan>()
            .AnyAsync(p => p.Code == "FREE_TIER" && p.IsActive);

        if (exists)
            return;

        var price = SubscriptionPrice.Free("IRR");
        var entitlements = PlanEntitlements.Create(
            maxActiveEkips: 3,
            dailyAiMessagesQuota: 10,
            canCreateRecurringEkips: false,
            canCreateBusinessEkips: false).Value;

        var plan = SubscriptionPlan.Create(
            code: "FREE_TIER",
            title: "Free Plan",
            price: price,
            entitlements: entitlements,
            durationDays: 0,
            isActive: true).Value;

        db.Set<SubscriptionPlan>().Add(plan);
        await db.SaveChangesAsync();
    }

    protected async Task<Guid> GetOrCreateTestCityIdAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var existingCityId = await db.Set<City>()
            .Where(c => c.IsActive)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync();

        if (existingCityId.HasValue)
            return existingCityId.Value;

        var nowUtc = DateTime.UtcNow;
        var country = Country.Create("ایران", "Iran", "IR", "+98", "IRR", "Asia/Tehran", nowUtc).Value;
        var province = Province.Create(country.Id, "تهران", "Tehran", nowUtc).Value;
        var cityCenter = GeoLocation.Create(35.6892, 51.3890).Value;
        var city = City.Create(country.Id, province.Id, "تهران", "Tehran", cityCenter, nowUtc).Value;

        db.Set<Country>().Add(country);
        db.Set<Province>().Add(province);
        db.Set<City>().Add(city);
        await db.SaveChangesAsync();

        return city.Id;
    }

    protected static void AssertRpcError(RpcException ex, StatusCode expectedStatus, string expectedErrorCode)
    {
        Assert.True(
            ex.StatusCode == expectedStatus,
            $"Expected status '{expectedStatus}' for error '{expectedErrorCode}', but got '{ex.StatusCode}'. Detail: '{ex.Status.Detail}', x-error-code: '{ex.Trailers.GetValue("x-error-code")}'");

        var actualCode = ex.Trailers.GetValue("x-error-code");
        var errorsJson = ex.Trailers.GetValue("x-errors-json");

        var matched = actualCode == expectedErrorCode ||
                      (errorsJson is not null && errorsJson.Contains(expectedErrorCode));

        Assert.True(
            matched,
            $"Expected error code '{expectedErrorCode}' was not found. actual x-error-code: '{actualCode}', x-errors-json: '{errorsJson}'");
    }

    protected async Task<Guid> GetOrCreateTestAdminIdAsync()
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EkipDbContext>();

        var existingAdminId = await db.Set<AdminAccount>()
            .Where(a => a.IsActive)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync();

        if (existingAdminId.HasValue)
            return existingAdminId.Value;

        var adminId = Guid.CreateVersion7();
        var nowUtc = DateTime.UtcNow;

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO admin_account (
                id, user_name, email, first_name, last_name, password_hash,
                role, is_two_factor_activated, failed_login_attempts,
                is_active, created_at_utc, is_deleted, allowed_ips, permissions
            )
            VALUES (
                {adminId}, {"super_admin_test"}, {"admin@ekip.app"}, {"Super"}, {"Admin"}, {"hashed_secret_placeholder"},
                {1}, {false}, {0},
                {true}, {nowUtc}, {false}, ARRAY[]::varchar(64)[], ARRAY[]::varchar(100)[]
            );
            """);

        return adminId;
    }

    protected static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
                return true;

            await Task.Delay(250);
        }

        return false;
    }
}