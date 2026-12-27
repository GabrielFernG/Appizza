using System.Text.Json;
using Appizza.Modules.Establishments;
using Appizza.Modules.Identity;
using Appizza.Modules.Catalog;
using Appizza.Modules.Payments;
using Appizza.Modules.Tables;
using Appizza.Modules.Devices;
using Appizza.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var connection = args.FirstOrDefault() ?? Environment.GetEnvironmentVariable("ConnectionStrings__Appizza") ?? throw new InvalidOperationException("A PostgreSQL connection string is required.");
var options = new DbContextOptionsBuilder<AppizzaDbContext>().UseNpgsql(connection, n => n.MigrationsHistoryTable("__ef_migrations_history", "integration")).Options;
await using var db = new AppizzaDbContext(options);
await db.Database.MigrateAsync();
var now = DateTimeOffset.UtcNow;
var establishmentId = Guid.Parse("10000000-0000-0000-0000-000000000001");
if (!await db.Establishments.AnyAsync(x => x.Id == establishmentId)) db.Add(new Establishment { Id = establishmentId, PublicCode = "APPIZZA-DEV", TradeName = "Appizza E2E", Timezone = "America/Sao_Paulo", CurrencyCode = "BRL", CreatedAt = now, UpdatedAt = now });
if (!await db.Set<EstablishmentSetting>().AnyAsync(x => x.EstablishmentId == establishmentId && x.SettingKey == Phase1SettingKeys.MaximumTableDevices))
    db.Add(new EstablishmentSetting { Id = Guid.NewGuid(), EstablishmentId = establishmentId, SettingKey = Phase1SettingKeys.MaximumTableDevices, SettingValue = "2", ValueType = "integer", UpdatedAt = now });

var scenarios = new Dictionary<string, object>();
foreach (var name in new[] { "cash", "providerSuccess", "unknown", "failed", "multiplePartial", "permission" })
{
    var table = new DiningTable { Id = Guid.NewGuid(), EstablishmentId = establishmentId, Name = $"E2E {name}", CreatedAt = now, UpdatedAt = now };
    var session = new TableSession { Id = Guid.NewGuid(), EstablishmentId = establishmentId, DiningTableId = table.Id, SessionNumber = $"E2E-{name}-{Guid.NewGuid():N}", Status = name == "cash" ? "closed" : "open", OpenedAt = now, ClosedAt = name == "cash" ? now : null, CreatedAt = now, UpdatedAt = now };
    var method = name == "cash" ? PaymentMethod.Cash : name == "failed" ? PaymentMethod.Debit : PaymentMethod.Pix;
    var attempt = new PaymentAttempt { Id = Guid.NewGuid(), EstablishmentId = establishmentId, TableSessionId = session.Id, Method = method, Status = PaymentAttemptStatus.Approved, Amount = 100m, ReservedAmount = 0m, Provider = method == PaymentMethod.Cash ? null : name, ProviderReference = method == PaymentMethod.Cash ? null : $"e2e-{name}", ApprovedAt = now, CreatedAt = now, UpdatedAt = now };
    db.AddRange(table, session, attempt);
    if (name == "multiplePartial")
    {
        var completed = new Refund { Id = Guid.NewGuid(), EstablishmentId = establishmentId, PaymentAttemptId = attempt.Id, Amount = 20m, Reason = "seed completed", Status = RefundStatus.Completed, CreatedAt = now, UpdatedAt = now };
        var processing = new Refund { Id = Guid.NewGuid(), EstablishmentId = establishmentId, PaymentAttemptId = attempt.Id, Amount = 15m, Reason = "seed processing", Status = RefundStatus.Processing, CreatedAt = now, UpdatedAt = now };
        var execution = new RefundProviderExecution { Id = Guid.NewGuid(), EstablishmentId = establishmentId, RefundId = processing.Id, Provider = "multiplePartial", ProviderIdempotencyKey = $"e2e-multiplePartial-{processing.Id:N}", Status = RefundProviderExecutionStatus.Processing, CreatedAt = now, UpdatedAt = now };
        db.AddRange(completed, processing, execution);
    }
    else if (name == "unknown")
    {
        var refund = new Refund { Id = Guid.NewGuid(), EstablishmentId = establishmentId, PaymentAttemptId = attempt.Id, Amount = 1m, Reason = "seed unknown", Status = RefundStatus.Processing, CreatedAt = now, UpdatedAt = now };
        db.Add(refund);
        db.Add(new RefundProviderExecution { Id = Guid.NewGuid(), EstablishmentId = establishmentId, RefundId = refund.Id, Provider = name, ProviderIdempotencyKey = $"e2e-{name}-{refund.Id:N}", Status = RefundProviderExecutionStatus.Unknown, ReconciliationRequired = true, CreatedAt = now, UpdatedAt = now });
    }
    else if (name == "failed")
    {
        db.Add(new Refund { Id = Guid.NewGuid(), EstablishmentId = establishmentId, PaymentAttemptId = attempt.Id, Amount = 1m, Reason = "seed failed", Status = RefundStatus.Failed, CreatedAt = now, UpdatedAt = now });
    }
    scenarios[name] = new { sessionId = session.Id, paymentAttemptId = attempt.Id };
}
var noRefundLogin = $"e2e-no-refund-{Guid.NewGuid():N}"[..24];
var noRefundUser = new User { Id = Guid.NewGuid(), EstablishmentId = establishmentId, Name = "E2E sem refund", Login = noRefundLogin, Status = "active", CreatedAt = now, UpdatedAt = now };
noRefundUser.PasswordHash = new PasswordHasher<User>().HashPassword(noRefundUser, "E2ePassword!123");
var viewerRole = new Role { Id = Guid.NewGuid(), EstablishmentId = establishmentId, Name = "E2E Viewer", IsSystemRole = false, CreatedAt = now, UpdatedAt = now };
var viewerPermissions = new List<Permission>
{
    new() { Id = Guid.NewGuid(), Code = "closing.view", Module = "closing", Name = "closing.view" },
    new() { Id = Guid.NewGuid(), Code = "payments.view", Module = "payments", Name = "payments.view" }
};
db.AddRange(noRefundUser, viewerRole);
db.AddRange(viewerPermissions);
db.AddRange(viewerPermissions.Select(permission => new RolePermission { Id = Guid.NewGuid(), RoleId = viewerRole.Id, PermissionId = permission.Id, CreatedAt = now }));
db.Add(new UserRole { Id = Guid.NewGuid(), UserId = noRefundUser.Id, RoleId = viewerRole.Id, CreatedAt = now });

var personaPermissions = await db.Set<Permission>().ToDictionaryAsync(x => x.Code);
foreach (var code in new[] { "catalog.read", "catalog.availability.manage", "catalog.publish" })
{
    if (!personaPermissions.ContainsKey(code))
    {
        var permission = new Permission { Id = Guid.NewGuid(), Code = code, Module = "catalog", Name = code };
        db.Add(permission); personaPermissions[code] = permission;
    }
}
foreach (var code in new[] { "devices.view", "tables.view", "devices.table.configure" })
{
    if (!personaPermissions.ContainsKey(code))
    {
        var permission = new Permission { Id = Guid.NewGuid(), Code = code, Module = code.StartsWith("tables", StringComparison.Ordinal) ? "tables" : "devices", Name = code };
        db.Add(permission); personaPermissions[code] = permission;
    }
}
foreach (var code in new[] { "identity.users.view", "identity.users.manage", "identity.roles.manage", "establishments.settings.manage", "reporting.view" })
{
    if (!personaPermissions.ContainsKey(code))
    {
        var permission = new Permission { Id = Guid.NewGuid(), Code = code, Module = code.Split('.')[0], Name = code };
        db.Add(permission); personaPermissions[code] = permission;
    }
}
if (!personaPermissions.ContainsKey("establishments.view"))
{
    var permission = new Permission { Id = Guid.NewGuid(), Code = "establishments.view", Module = "establishments", Name = "establishments.view" };
    db.Add(permission); personaPermissions[permission.Code] = permission;
}
var personaCredentials = new Dictionary<string, object>();
async Task AddPersona(string name, params string[] codes)
{
    var login = $"e2e-{name}-{Guid.NewGuid():N}"[..24]; var password = "E2eCatalog!123";
    var user = new User { Id = Guid.NewGuid(), EstablishmentId = establishmentId, Name = $"E2E {name}", Login = login, Status = "active", CreatedAt = now, UpdatedAt = now };
    user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
    var role = new Role { Id = Guid.NewGuid(), EstablishmentId = establishmentId, Name = $"E2E {name} role", IsSystemRole = false, CreatedAt = now, UpdatedAt = now };
    db.AddRange(user, role);
    foreach (var code in codes) db.Add(new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionId = personaPermissions[code].Id, CreatedAt = now });
    db.Add(new UserRole { Id = Guid.NewGuid(), UserId = user.Id, RoleId = role.Id, CreatedAt = now });
    personaCredentials[name] = new { login, password };
}
await AddPersona("reader", "catalog.read");
await AddPersona("no-read");
await AddPersona("availability", "catalog.read", "catalog.availability.manage");
await AddPersona("publisher", "catalog.read", "catalog.publish");
await AddPersona("devices-configure", "devices.view", "tables.view", "devices.table.configure");
await AddPersona("devices-read-only", "devices.view", "tables.view");
await AddPersona("establishment-viewer", "establishments.view");
await AddPersona("identity-admin", "identity.users.view", "identity.users.manage", "identity.roles.manage", "establishments.settings.manage", "reporting.view");
await AddPersona("establishment-no-read");

var category = new Category { Id = Guid.NewGuid(), EstablishmentId = establishmentId, Name = "E2E Categoria", DisplayOrder = 1, Status = "active", CreatedAt = now, UpdatedAt = now };
var product = new Product { Id = Guid.NewGuid(), EstablishmentId = establishmentId, ProductType = "simple", Name = "E2E Produto", PrimaryCategoryId = category.Id, DisplayOrder = 1, Status = "active", CreatedAt = now, UpdatedAt = now };
var variant = new ProductVariant { Id = Guid.NewGuid(), ProductId = product.Id, Name = "E2E Variante", BasePrice = 10m, DisplayOrder = 1, Status = "active", CreatedAt = now, UpdatedAt = now };
var otherEstablishment = new Establishment { Id = Guid.NewGuid(), PublicCode = $"APPIZZA-E2E-{Guid.NewGuid():N}"[..20], TradeName = "Appizza E2E Other", Timezone = "America/Sao_Paulo", CurrencyCode = "BRL", CreatedAt = now, UpdatedAt = now };
var otherCategory = new Category { Id = Guid.NewGuid(), EstablishmentId = otherEstablishment.Id, Name = "E2E Categoria Outro Tenant", DisplayOrder = 1, Status = "active", CreatedAt = now, UpdatedAt = now };
var otherProduct = new Product { Id = Guid.NewGuid(), EstablishmentId = otherEstablishment.Id, ProductType = "simple", Name = "E2E Produto Outro Tenant", PrimaryCategoryId = otherCategory.Id, DisplayOrder = 1, Status = "active", CreatedAt = now, UpdatedAt = now };
var devicesTableA1 = new DiningTable { Id = Guid.NewGuid(), EstablishmentId = establishmentId, Name = "E2E Mesa A1", InternalCode = "E2E-A1", Status = "available", DisplayOrder = 10, CreatedAt = now, UpdatedAt = now };
var devicesTableA2 = new DiningTable { Id = Guid.NewGuid(), EstablishmentId = establishmentId, Name = "E2E Mesa A2", InternalCode = "E2E-A2", Status = "available", DisplayOrder = 20, CreatedAt = now, UpdatedAt = now };
var devicesTableB1 = new DiningTable { Id = Guid.NewGuid(), EstablishmentId = otherEstablishment.Id, Name = "E2E Mesa B1", InternalCode = "E2E-B1", Status = "available", DisplayOrder = 10, CreatedAt = now, UpdatedAt = now };
var deviceA1 = new Device { Id = Guid.NewGuid(), EstablishmentId = establishmentId, InstallationId = Guid.NewGuid(), Name = "E2E Device A1", DeviceType = "table", Platform = "android", Model = "E2E", AppVersion = "1.0.0", Status = "active", RegisteredAt = now, LastSeenAt = now, CreatedAt = now, UpdatedAt = now };
var deviceA2 = new Device { Id = Guid.NewGuid(), EstablishmentId = establishmentId, InstallationId = Guid.NewGuid(), Name = "E2E Device A2", DeviceType = "table", Platform = "android", Model = "E2E", AppVersion = "1.0.0", Status = "active", RegisteredAt = now, LastSeenAt = now, CreatedAt = now };
var deviceB1 = new Device { Id = Guid.NewGuid(), EstablishmentId = otherEstablishment.Id, InstallationId = Guid.NewGuid(), Name = "E2E Device B1", DeviceType = "table", Platform = "android", Model = "E2E", AppVersion = "1.0.0", Status = "active", RegisteredAt = now, LastSeenAt = now, CreatedAt = now };
var deviceA2Binding = new DeviceTableBinding { Id = Guid.NewGuid(), DeviceId = deviceA2.Id, DiningTableId = devicesTableA2.Id, BoundAt = now, BoundByUserId = Guid.Empty, CreatedAt = now };
db.Add(otherEstablishment);
db.AddRange(category, product, variant,
    new ProductAvailability { ProductId = product.Id, EstablishmentId = establishmentId, ExplicitlyAvailable = true, EffectivelyAvailable = true, UpdatedAt = now },
    new ProductVariantAvailability { ProductVariantId = variant.Id, EstablishmentId = establishmentId, ExplicitlyAvailable = true, EffectivelyAvailable = true, UpdatedAt = now },
    otherCategory, otherProduct);
db.AddRange(devicesTableA1, devicesTableA2, devicesTableB1, deviceA1, deviceA2, deviceB1, deviceA2Binding);
await db.SaveChangesAsync();
await db.Database.ExecuteSqlRawAsync("create schema if not exists e2e_control");
await db.Database.ExecuteSqlRawAsync("create table if not exists e2e_control.refund_provider_scenario (provider text primary key, refund_outcome text not null, lookup_outcome text not null, released boolean not null default true)");
await db.Database.ExecuteSqlRawAsync("alter table e2e_control.refund_provider_scenario add column if not exists released boolean not null default true");
await db.Database.ExecuteSqlInterpolatedAsync($"insert into e2e_control.refund_provider_scenario(provider, refund_outcome, lookup_outcome, released) values ('providerSuccess','completed','completed',true), ('unknown','unknown','completed',false), ('failed','failed','failed',true), ('multiplePartial','completed','completed',false) on conflict (provider) do update set refund_outcome = excluded.refund_outcome, lookup_outcome = excluded.lookup_outcome, released = excluded.released");
Console.WriteLine(JsonSerializer.Serialize(new { establishmentId, scenarios, personaCredentials, noRefundLogin, noRefundPassword = "E2ePassword!123", devices = new { deviceA1Id = deviceA1.Id, deviceA2Id = deviceA2.Id, deviceB1Id = deviceB1.Id, tableA1Id = devicesTableA1.Id, tableA2Id = devicesTableA2.Id, tableB1Id = devicesTableB1.Id } }));
