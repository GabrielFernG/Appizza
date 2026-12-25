using System.Net;
using System.Text.Json;
using Appizza.Modules.Establishments;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api.IntegrationTests;

public sealed class Phase8AdminEstablishmentApiTests(Phase1ApiFixture fixture) : IClassFixture<Phase1ApiFixture>
{
    [Fact]
    public async Task AuthorizedReadReturnsTenantEstablishmentAndOperationalSettings()
    {
        var tenant = await fixture.CreateTenantAsync(2, 1);
        var now = DateTimeOffset.UtcNow;
        await using (var db = fixture.CreateDbContext())
        {
            db.Add(new Address { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, Street = "Rua A", City = "São Paulo", State = "SP", CreatedAt = now, UpdatedAt = now });
            db.Add(new BusinessHour { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, DayOfWeek = 1, OpeningTime = new TimeOnly(18, 0), ClosingTime = new TimeOnly(23, 0), Active = true, DisplayOrder = 1 });
            var deviceSetting = await db.Set<EstablishmentSetting>().SingleAsync(x => x.EstablishmentId == tenant.EstablishmentId && x.SettingKey == Phase1SettingKeys.MaximumTableDevices);
            deviceSetting.SettingValue = "3";
            deviceSetting.UpdatedAt = now;
            await db.SaveChangesAsync();
        }
        var response = await fixture.GetAsync("api/v1/operations/establishment", await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "establishments.view"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(tenant.EstablishmentId, json.RootElement.GetProperty("establishment").GetProperty("id").GetGuid());
        Assert.Equal("Rua A", json.RootElement.GetProperty("address").GetProperty("street").GetString());
        Assert.Equal(3, json.RootElement.GetProperty("settings").EnumerateArray().Single(x => x.GetProperty("key").GetString() == Phase1SettingKeys.MaximumTableDevices).GetProperty("value").GetInt32());
        Assert.DoesNotContain("passwordHash", json.RootElement.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("connectionString", json.RootElement.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EstablishmentReadRequiresAuthenticationAndPermission()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.GetAsync("api/v1/operations/establishment", null!)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await fixture.GetAsync("api/v1/operations/establishment", await fixture.CreateUserTokenAsync(tenant.EstablishmentId))).StatusCode);
    }

    [Fact]
    public async Task OptionalDataCanBeAbsentWithoutInventedDefaults()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var response = await fixture.GetAsync("api/v1/operations/establishment", await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "establishments.view"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("address").ValueKind);
        Assert.Empty(json.RootElement.GetProperty("businessHours").EnumerateArray());
    }
}
