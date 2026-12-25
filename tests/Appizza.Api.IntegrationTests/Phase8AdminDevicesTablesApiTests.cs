using System.Net;
using System.Text.Json;
using Appizza.Modules.Devices;
using Appizza.Modules.Tables;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api.IntegrationTests;

public sealed class Phase8AdminDevicesTablesApiTests(Phase1ApiFixture fixture) : IClassFixture<Phase1ApiFixture>
{
    [Fact]
    public async Task DevicesAreAuthorizedTenantScopedAndComposeActiveAndUnboundBindings()
    {
        var a = await fixture.CreateTenantAsync(2, 2);
        var b = await fixture.CreateTenantAsync(2, 1);
        var bound = await fixture.RegisterAndBindAsync(a.AccessToken, a.TableIds[0]);
        var unbound = await fixture.RegisterAsync();
        var foreign = await fixture.RegisterAndBindAsync(b.AccessToken, b.TableIds[0]);
        await using (var db = fixture.CreateDbContext())
        {
            var device = await db.Set<Device>().SingleAsync(x => x.Id == bound.DeviceId);
            device.Name = "Same"; device.Status = "active"; device.LastSeenAt = DateTimeOffset.UtcNow.AddMinutes(-2);
            var idle = await db.Set<Device>().SingleAsync(x => x.Id == unbound.DeviceId);
            idle.Name = "Same"; idle.EstablishmentId = a.EstablishmentId; idle.Status = "active";
            await db.SaveChangesAsync();
        }
        var response = await fixture.GetAsync("api/v1/operations/devices", await fixture.CreateUserTokenAsync(a.EstablishmentId, "devices.view"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var rows = json.RootElement.EnumerateArray().ToArray();
        Assert.Equal(2, rows.Length); Assert.Equal("Same", rows[0].GetProperty("name").GetString());
        Assert.Equal(rows.OrderBy(x => x.GetProperty("name").GetString()).ThenBy(x => x.GetProperty("id").GetGuid()).Select(x => x.GetProperty("id").GetGuid()), rows.Select(x => x.GetProperty("id").GetGuid()));
        Assert.DoesNotContain(rows, x => x.GetProperty("id").GetGuid() == foreign.DeviceId);
        var active = rows.Single(x => x.GetProperty("id").GetGuid() == bound.DeviceId).GetProperty("activeBinding");
        Assert.Equal(a.TableIds[0], active.GetProperty("tableId").GetGuid());
        Assert.Equal("M1", active.GetProperty("tableInternalCode").GetString());
        Assert.Equal("active", rows.Single(x => x.GetProperty("id").GetGuid() == bound.DeviceId).GetProperty("status").GetString());
        Assert.True(rows.Single(x => x.GetProperty("id").GetGuid() == bound.DeviceId).GetProperty("lastSeenAt").ValueKind != JsonValueKind.Null);
        Assert.Equal(JsonValueKind.Null, rows.Single(x => x.GetProperty("id").GetGuid() == unbound.DeviceId).GetProperty("activeBinding").ValueKind);
    }

    [Fact]
    public async Task DevicesRequireAuthenticationAndPermission()
    {
        var tenant = await fixture.CreateTenantAsync(1, 1);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.GetAsync("api/v1/operations/devices", null!)).StatusCode);
        var denied = await fixture.GetAsync("api/v1/operations/devices", await fixture.CreateUserTokenAsync(tenant.EstablishmentId));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task TablesAreAuthorizedTenantScopedAndComposeSectorAndBinding()
    {
        var a = await fixture.CreateTenantAsync(2, 2);
        var b = await fixture.CreateTenantAsync(2, 1);
        var bound = await fixture.RegisterAndBindAsync(a.AccessToken, a.TableIds[0]);
        await fixture.RegisterAndBindAsync(b.AccessToken, b.TableIds[0]);
        var sectorId = Guid.NewGuid();
        await using (var db = fixture.CreateDbContext())
        {
            db.Add(new Sector { Id = sectorId, EstablishmentId = a.EstablishmentId, Name = "Sala A", DisplayOrder = 1, Status = "active", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            var table = await db.Set<DiningTable>().SingleAsync(x => x.Id == a.TableIds[0]); table.SectorId = sectorId; table.Status = "occupied";
            await db.SaveChangesAsync();
        }
        var response = await fixture.GetAsync("api/v1/operations/tables", await fixture.CreateUserTokenAsync(a.EstablishmentId, "tables.view"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var rows = json.RootElement.EnumerateArray().ToArray();
        Assert.Equal(2, rows.Length); Assert.DoesNotContain(rows, x => x.GetProperty("id").GetGuid() == b.TableIds[0]);
        Assert.Equal(a.TableIds[0], rows[0].GetProperty("id").GetGuid());
        Assert.Equal(a.TableIds[1], rows[1].GetProperty("id").GetGuid());
        var first = rows.Single(x => x.GetProperty("id").GetGuid() == a.TableIds[0]);
        Assert.Equal(sectorId, first.GetProperty("sector").GetProperty("id").GetGuid());
        Assert.Equal("Sala A", first.GetProperty("sector").GetProperty("name").GetString());
        Assert.Equal("occupied", first.GetProperty("status").GetString());
        Assert.Equal(bound.DeviceId, first.GetProperty("activeDeviceBinding").GetProperty("deviceId").GetGuid());
        Assert.Equal(JsonValueKind.Null, rows.Single(x => x.GetProperty("id").GetGuid() == a.TableIds[1]).GetProperty("sector").ValueKind);
    }

    [Fact]
    public async Task TablesRequireAuthenticationAndPermission()
    {
        var tenant = await fixture.CreateTenantAsync(1, 1);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.GetAsync("api/v1/operations/tables", null!)).StatusCode);
        var denied = await fixture.GetAsync("api/v1/operations/tables", await fixture.CreateUserTokenAsync(tenant.EstablishmentId));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    [Fact]
    public async Task EmptyTenantReadsReturnEmptyCollections()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var deviceResponse = await fixture.GetAsync("api/v1/operations/devices", await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "devices.view"));
        var tableResponse = await fixture.GetAsync("api/v1/operations/tables", await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "tables.view"));
        Assert.Equal(HttpStatusCode.OK, deviceResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, tableResponse.StatusCode);
        using var devices = JsonDocument.Parse(await deviceResponse.Content.ReadAsStringAsync());
        using var tables = JsonDocument.Parse(await tableResponse.Content.ReadAsStringAsync());
        Assert.Empty(devices.RootElement.EnumerateArray());
        Assert.Empty(tables.RootElement.EnumerateArray());
    }
}
