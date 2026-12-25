using System.Net;
using System.Text.Json;
using Appizza.Modules.Devices;
using Appizza.Modules.Tables;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api.IntegrationTests;

public sealed class Phase8AdminDeviceBindingApiTests(Phase1ApiFixture fixture) : IClassFixture<Phase1ApiFixture>
{
    [Fact]
    public async Task AdministrativeBindUsesDeviceIdentityWithoutConfigurationToken()
    {
        var tenant = await fixture.CreateTenantAsync(2, 2);
        var deviceId = Guid.NewGuid();
        await using (var db = fixture.CreateDbContext())
        {
            db.Add(new Device { Id = deviceId, EstablishmentId = tenant.EstablishmentId, InstallationId = Guid.NewGuid(), Name = "Admin device", Platform = "android", AppVersion = "1", Status = "active", RegisteredAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "devices.table.configure");
        var response = await fixture.PostAsync($"api/v1/operations/table-devices/{deviceId}/bind", new { tableId = tenant.TableIds[0] }, token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var verify = fixture.CreateDbContext();
        Assert.True(await verify.Set<DeviceTableBinding>().AnyAsync(x => x.DeviceId == deviceId && x.DiningTableId == tenant.TableIds[0] && x.UnboundAt == null));
    }

    [Fact]
    public async Task AdministrativeBindRequiresPermissionAndRejectsForeignResources()
    {
        var local = await fixture.CreateTenantAsync(2, 1); var foreign = await fixture.CreateTenantAsync(2, 1);
        var deviceId = Guid.NewGuid();
        await using (var db = fixture.CreateDbContext()) { db.Add(new Device { Id = deviceId, EstablishmentId = foreign.EstablishmentId, InstallationId = Guid.NewGuid(), Name = "Foreign", Platform = "android", AppVersion = "1", Status = "active", RegisteredAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow }); await db.SaveChangesAsync(); }
        var denied = await fixture.PostAsync($"api/v1/operations/table-devices/{deviceId}/bind", new { tableId = local.TableIds[0] }, await fixture.CreateUserTokenAsync(local.EstablishmentId));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var allowed = await fixture.CreateUserTokenAsync(local.EstablishmentId, "devices.table.configure");
        var foreignDevice = await fixture.PostAsync($"api/v1/operations/table-devices/{deviceId}/bind", new { tableId = local.TableIds[0] }, allowed);
        Assert.Equal(HttpStatusCode.NotFound, foreignDevice.StatusCode);
        var localDevice = await AddActiveDevice(local.EstablishmentId, "Local");
        var foreignTable = await fixture.PostAsync($"api/v1/operations/table-devices/{localDevice}/bind", new { tableId = foreign.TableIds[0] }, allowed);
        Assert.Equal(HttpStatusCode.NotFound, foreignTable.StatusCode);
    }

    [Fact]
    public async Task AdministrativeBindRejectsUnauthenticatedAlreadyBoundAndInvalidStates()
    {
        var tenant = await fixture.CreateTenantAsync(2, 2);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.PostAsync($"api/v1/operations/table-devices/{Guid.NewGuid()}/bind", new { tableId = tenant.TableIds[0] })).StatusCode);
        var bound = await fixture.RegisterAndBindAsync(tenant.AccessToken, tenant.TableIds[0]);
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "devices.table.configure");
        var repeated = await fixture.PostAsync($"api/v1/operations/table-devices/{bound.DeviceId}/bind", new { tableId = tenant.TableIds[0] }, token);
        Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
        var invalidDevice = Guid.NewGuid();
        await using (var db = fixture.CreateDbContext()) { db.Add(new Device { Id = invalidDevice, EstablishmentId = tenant.EstablishmentId, InstallationId = Guid.NewGuid(), Name = "Blocked", Platform = "android", AppVersion = "1", Status = "blocked", RegisteredAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow }); await db.SaveChangesAsync(); }
        var invalid = await fixture.PostAsync($"api/v1/operations/table-devices/{invalidDevice}/bind", new { tableId = tenant.TableIds[1] }, token);
        Assert.Equal(HttpStatusCode.Conflict, invalid.StatusCode);
        await using (var db = fixture.CreateDbContext()) { var table = await db.Set<DiningTable>().SingleAsync(x => x.Id == tenant.TableIds[1]); table.Status = "blocked"; await db.SaveChangesAsync(); }
        var tableInvalid = await fixture.PostAsync($"api/v1/operations/table-devices/{invalidDevice}/bind", new { tableId = tenant.TableIds[1] }, token);
        Assert.Equal(HttpStatusCode.Conflict, tableInvalid.StatusCode);
    }

    [Fact]
    public async Task AdministrativeBindSerializesActiveBindingConflicts()
    {
        var tenant = await fixture.CreateTenantAsync(2, 2);
        var first = await AddActiveDevice(tenant.EstablishmentId, "First");
        var second = await AddActiveDevice(tenant.EstablishmentId, "Second");
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "devices.table.configure");
        var responses = await fixture.ConcurrentAsync(
            () => fixture.PostAsync($"api/v1/operations/table-devices/{first}/bind", new { tableId = tenant.TableIds[0] }, token),
            () => fixture.PostAsync($"api/v1/operations/table-devices/{second}/bind", new { tableId = tenant.TableIds[0] }, token));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.NoContent);
        Assert.All(responses, x => Assert.Contains(x.StatusCode, new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict }));
        await using var db = fixture.CreateDbContext(); Assert.Equal(1, await db.Set<DeviceTableBinding>().CountAsync(x => x.DiningTableId == tenant.TableIds[0] && x.UnboundAt == null));
    }

    [Fact]
    public async Task AdministrativeBindSameDeviceConcurrentToDifferentTablesLeavesOneBinding()
    {
        var tenant = await fixture.CreateTenantAsync(2, 2); var device = await AddActiveDevice(tenant.EstablishmentId, "Concurrent"); var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "devices.table.configure");
        var responses = await fixture.ConcurrentAsync(() => fixture.PostAsync($"api/v1/operations/table-devices/{device}/bind", new { tableId = tenant.TableIds[0] }, token), () => fixture.PostAsync($"api/v1/operations/table-devices/{device}/bind", new { tableId = tenant.TableIds[1] }, token));
        Assert.Single(responses, x => x.StatusCode == HttpStatusCode.NoContent); Assert.All(responses, x => Assert.Contains(x.StatusCode, new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict }));
        await using var db = fixture.CreateDbContext(); Assert.Equal(1, await db.Set<DeviceTableBinding>().CountAsync(x => x.DeviceId == device && x.UnboundAt == null));
    }

    private async Task<Guid> AddActiveDevice(Guid establishmentId, string name)
    {
        var id = Guid.NewGuid(); await using var db = fixture.CreateDbContext(); db.Add(new Device { Id = id, EstablishmentId = establishmentId, InstallationId = Guid.NewGuid(), Name = name, Platform = "android", AppVersion = "1", Status = "active", RegisteredAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow }); await db.SaveChangesAsync(); return id;
    }
}
