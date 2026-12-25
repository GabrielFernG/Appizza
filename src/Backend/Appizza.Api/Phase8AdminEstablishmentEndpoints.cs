using System.Globalization;
using System.Security.Claims;
using Appizza.Modules.Auditing;
using Appizza.Modules.Establishments;
using Appizza.Modules.Identity;
using Appizza.Modules.Ordering;
using Appizza.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api;

public static class Phase8AdminEstablishmentEndpoints
{
    private static readonly string[] OperationalSettingKeys = [Phase1SettingKeys.MaximumTableDevices, Phase1SettingKeys.SessionOpeningMode, Phase1SettingKeys.TableReleaseMode, Phase1SettingKeys.CpfRetentionDays, Phase1SettingKeys.DeliveryAutoConfirmationEnabled, Phase1SettingKeys.DeliveryAutoConfirmationMinutes, Phase1SettingKeys.DeliveryAutoContestationWindowMinutes, Phase4Ordering.SimulationValiditySetting];
    public static IEndpointRouteBuilder MapPhase8AdminEstablishmentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/operations/establishment", Get).RequireAuthorization();
        app.MapPut("/api/v1/operations/establishment/settings/{key}", UpdateSetting).RequireAuthorization();
        app.MapGet("/api/v1/operations/users", GetUsers).RequireAuthorization();
        return app;
    }
    private sealed record SettingUpdateRequest(string? Value, long? Version);
    private static async Task<IResult> UpdateSetting(string key, SettingUpdateRequest request, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "establishments.settings.manage", ct);
        if (auth is not null) return auth;
        if (!OperationalSettingKeys.Contains(key, StringComparer.Ordinal)) return Results.NotFound();
        var tenant = principal.RequiredGuid("establishment_id");
        var setting = await db.Set<EstablishmentSetting>().SingleOrDefaultAsync(x => x.EstablishmentId == tenant && x.SettingKey == key, ct);
        if (setting is null) return Results.NotFound();
        var normalized = NormalizeSetting(key, setting.ValueType, request.Value, out var error);
        if (error is not null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["value"] = [error] });
        if (request.Version.HasValue && setting.UpdatedAt != default && request.Version.Value != setting.UpdatedAt.UtcDateTime.Ticks) return Results.Conflict(new { errorCode = "SETTING_VERSION_CONFLICT" });
        var now = DateTimeOffset.UtcNow;
        setting.SettingValue = normalized; setting.UpdatedAt = now; setting.UpdatedBy = principal.RequiredGuid("sub");
        db.AuditEntries.Add(new AuditEntry { Id = Guid.NewGuid(), EstablishmentId = tenant, AggregateType = "EstablishmentSetting", AggregateId = setting.Id, ActorUserId = principal.RequiredGuid("sub"), Action = "establishment.setting.updated", Reason = key, Outcome = "success", OccurredAt = now });
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }
    private static async Task<IResult> GetUsers(ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.users.view", ct);
        if (auth is not null) return auth;
        var tenant = principal.RequiredGuid("establishment_id");
        var users = await db.Set<User>().AsNoTracking().Where(x => x.EstablishmentId == tenant).OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.Email, x.Phone, x.Login, x.Status, x.LastLoginAt, x.CreatedAt, x.Version }).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var assignments = await (from ur in db.Set<UserRole>() join r in db.Set<Role>() on ur.RoleId equals r.Id where r.EstablishmentId == tenant && (ur.ValidFrom == null || ur.ValidFrom <= now) && (ur.ValidUntil == null || ur.ValidUntil > now) select new { ur.UserId, role = r.Name }).ToListAsync(ct);
        return Results.Ok(users.Select(user => new { user.Id, user.Name, user.Email, user.Phone, user.Login, user.Status, user.LastLoginAt, user.CreatedAt, user.Version, roles = assignments.Where(x => x.UserId == user.Id).Select(x => x.role).ToArray() }));
    }
    private static async Task<IResult?> Authorize(ClaimsPrincipal principal, AppizzaDbContext db, string permission, CancellationToken ct)
    {
        if (!principal.IsTokenType("user")) return Results.Problem(statusCode: 403, title: "INVALID_TOKEN_TYPE");
        var tenant = principal.RequiredGuid("establishment_id"); var user = principal.RequiredGuid("sub");
        if (!await db.Set<User>().AnyAsync(x => x.Id == user && x.EstablishmentId == tenant && x.Status == "active", ct)) return Results.NotFound();
        var permissions = await PermissionResolver.ResolveAsync(db, user, DateTimeOffset.UtcNow, ct);
        return permissions.Contains(permission) ? null : Results.Problem(statusCode: 403, title: "INSUFFICIENT_PERMISSION");
    }
    private static async Task<IResult> Get(ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "establishments.view", ct);
        if (auth is not null) return auth;
        var tenant = principal.RequiredGuid("establishment_id");
        var establishment = await db.Set<Establishment>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == tenant, ct);
        if (establishment is null) return Results.NotFound();
        var address = await db.Set<Address>().AsNoTracking().Where(x => x.EstablishmentId == tenant).OrderBy(x => x.Id).Select(x => new { x.Id, x.Street, x.Number, x.Complement, x.District, x.City, x.State, x.PostalCode, x.CountryCode }).FirstOrDefaultAsync(ct);
        var hours = await db.Set<BusinessHour>().AsNoTracking().Where(x => x.EstablishmentId == tenant).OrderBy(x => x.DayOfWeek).ThenBy(x => x.DisplayOrder).Select(x => new { x.Id, x.DayOfWeek, x.OpeningTime, x.ClosingTime, x.Active, x.DisplayOrder }).ToListAsync(ct);
        var settings = await db.Set<EstablishmentSetting>().AsNoTracking().Where(x => x.EstablishmentId == tenant && OperationalSettingKeys.Contains(x.SettingKey)).OrderBy(x => x.SettingKey).Select(x => new { x.SettingKey, x.SettingValue, x.ValueType, x.UpdatedAt }).ToListAsync(ct);
        return Results.Ok(new { establishment = new { establishment.Id, establishment.PublicCode, establishment.LegalName, establishment.TradeName, establishment.TaxIdentifier, establishment.Timezone, establishment.CurrencyCode, establishment.Status, establishment.Version }, address, businessHours = hours, settings = settings.Select(x => new { key = x.SettingKey, valueType = x.ValueType, value = ParseSetting(x.SettingValue, x.ValueType), version = x.UpdatedAt.UtcDateTime.Ticks }) });
    }
    private static string? NormalizeSetting(string key, string valueType, string? value, out string? error)
    {
        error = null;
        if (value is null) { error = "O valor é obrigatório."; return null; }
        var normalized = value.Trim();
        if (valueType == "boolean") { if (!bool.TryParse(normalized, out var flag)) { error = "Valor booleano inválido."; return null; } return flag ? "true" : "false"; }
        if (valueType == "integer")
        {
            if (!int.TryParse(normalized, out var number)) { error = "Valor inteiro inválido."; return null; }
            var range = key switch { Phase1SettingKeys.MaximumTableDevices => (1, 20), Phase1SettingKeys.CpfRetentionDays => (0, 3650), Phase1SettingKeys.DeliveryAutoConfirmationMinutes => (1, 1440), Phase1SettingKeys.DeliveryAutoContestationWindowMinutes => (1, 1440), Phase4Ordering.SimulationValiditySetting => (1, 86400), _ => (int.MinValue, int.MaxValue) };
            if (number < range.Item1 || number > range.Item2) { error = $"Valor deve estar entre {range.Item1} e {range.Item2}."; return null; }
            return number.ToString(CultureInfo.InvariantCulture);
        }
        if (key == Phase1SettingKeys.SessionOpeningMode && normalized != "on_start_ordering") { error = "Modo de abertura inválido."; return null; }
        if (key == Phase1SettingKeys.TableReleaseMode && normalized is not ("manual" or "after_cleaning")) { error = "Modo de liberação inválido."; return null; }
        return normalized;
    }
    private static object? ParseSetting(string? value, string valueType) => value is null ? null : valueType switch { "integer" when int.TryParse(value, out var number) => number, "boolean" when bool.TryParse(value, out var flag) => flag, _ => value };
}
