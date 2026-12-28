using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Appizza.Modules.Establishments;
using Appizza.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api.IntegrationTests;

public sealed class Phase8IdentitySettingsCertificationTests(Phase1ApiFixture fixture) : IClassFixture<Phase1ApiFixture>
{
    [Fact]
    public async Task RolesEndpointReturnsTenantScopedRolesAndPermissions()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        await using var db = fixture.CreateDbContext();
        var role = new Role { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, Name = "Custom Role", Description = "Regression", CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow };
        db.Set<Role>().Add(role);
        await db.SaveChangesAsync();
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "identity.roles.manage");
        var response = await fixture.GetAsync("api/v1/operations/roles", token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(body.EnumerateArray(), item => item.GetProperty("name").GetString() == "Custom Role");
        Assert.All(body.EnumerateArray(), item => Assert.True(item.TryGetProperty("permissionIds", out _)));
    }

    [Fact]
    public async Task IdentityMutationsRequirePermissionAndStayTenantScoped()
    {
        var tenantA = await fixture.CreateTenantAsync(1, 0);
        var tenantB = await fixture.CreateTenantAsync(1, 0);
        var noPermission = await fixture.PostAsync("api/v1/operations/roles", new { name = "Escalated", permissionIds = Array.Empty<Guid>() }, await fixture.CreateUserTokenAsync(tenantA.EstablishmentId));
        Assert.Equal(HttpStatusCode.Forbidden, noPermission.StatusCode);
        var crossTenant = await fixture.PostAsync("api/v1/operations/users", new { name = "Cross", login = "cross", password = "A-strong-password-123", roleId = (Guid?)null }, await fixture.CreateUserTokenAsync(tenantA.EstablishmentId, "identity.users.manage"));
        Assert.True(crossTenant.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
        await using var db = fixture.CreateDbContext();
        Assert.False(await db.Users.AnyAsync(x => x.EstablishmentId == tenantB.EstablishmentId && x.Login == "cross"));
    }

    [Fact]
    public async Task SettingsRejectStaleVersionAndDoNotSilentlyOverwrite()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        await using var db = fixture.CreateDbContext();
        var setting = await db.Set<EstablishmentSetting>().SingleAsync(x => x.EstablishmentId == tenant.EstablishmentId && x.SettingKey == Phase1SettingKeys.MaximumTableDevices);
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "establishments.settings.manage");
        var response = await fixture.PutAsync($"api/v1/operations/establishment/settings/{setting.SettingKey}", new { value = "4", version = (setting.UpdatedAt.UtcDateTime.Ticks - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) }, token);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await db.Entry(setting).ReloadAsync();
        Assert.NotEqual("4", setting.SettingValue);
    }

    [Fact]
    public async Task SettingsValidationDoesNotWriteValueOrAuditAndRemainsTenantScoped()
    {
        var tenantA = await fixture.CreateTenantAsync(1, 0);
        var tenantB = await fixture.CreateTenantAsync(1, 0);
        await using var db = fixture.CreateDbContext();
        var setting = await db.Set<EstablishmentSetting>().SingleAsync(x => x.EstablishmentId == tenantA.EstablishmentId && x.SettingKey == Phase1SettingKeys.MaximumTableDevices);
        var auditBefore = await db.AuditEntries.CountAsync(x => x.EstablishmentId == tenantA.EstablishmentId && x.AggregateId == setting.Id);
        var token = await fixture.CreateUserTokenAsync(tenantA.EstablishmentId, "establishments.settings.manage");
        var response = await fixture.PutAsync($"api/v1/operations/establishment/settings/{setting.SettingKey}", new { value = "999", version = setting.UpdatedAt.UtcDateTime.Ticks }, token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await db.Entry(setting).ReloadAsync();
        Assert.NotEqual("999", setting.SettingValue);
        Assert.Equal(auditBefore, await db.AuditEntries.CountAsync(x => x.EstablishmentId == tenantA.EstablishmentId && x.AggregateId == setting.Id));
        Assert.False(await db.Set<EstablishmentSetting>().AnyAsync(x => x.EstablishmentId == tenantB.EstablishmentId && x.SettingKey == setting.SettingKey && x.SettingValue == "999"));
    }

    [Fact]
    public async Task EffectiveAdministrativePermissionProtectsTheLastAdministratorWithoutRoleName()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var operatorToken = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "identity.users.manage");
        await using var db = fixture.CreateDbContext();
        var admin = await db.Users.SingleAsync(x => x.Id == tenant.UserId);
        var response = await fixture.PostAsync($"api/v1/operations/users/{admin.Id}/status", new { status = "inactive", version = admin.Version }, operatorToken);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("LAST_ADMINISTRATOR_PROTECTED", await fixture.ErrorCodeAsync(response));
    }
}
