using System.Security.Claims;
using Appizza.Modules.Establishments;
using Appizza.Modules.Identity;
using Appizza.Modules.Ordering;
using Appizza.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api;

public static class Phase8AdminEstablishmentEndpoints
{
    private static readonly string[] OperationalSettingKeys =
    [
        Phase1SettingKeys.MaximumTableDevices,
        Phase1SettingKeys.SessionOpeningMode,
        Phase1SettingKeys.TableReleaseMode,
        Phase1SettingKeys.CpfRetentionDays,
        Phase1SettingKeys.DeliveryAutoConfirmationEnabled,
        Phase1SettingKeys.DeliveryAutoConfirmationMinutes,
        Phase1SettingKeys.DeliveryAutoContestationWindowMinutes,
        Phase4Ordering.SimulationValiditySetting
    ];

    public static IEndpointRouteBuilder MapPhase8AdminEstablishmentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/operations/establishment", Get).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> Get(ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        if (!principal.IsTokenType("user")) return Results.Problem(statusCode: 403, title: "INVALID_TOKEN_TYPE");
        var tenant = principal.RequiredGuid("establishment_id");
        var user = principal.RequiredGuid("sub");
        if (!await db.Set<User>().AnyAsync(x => x.Id == user && x.EstablishmentId == tenant && x.Status == "active", ct)) return Results.NotFound();
        var permissions = await PermissionResolver.ResolveAsync(db, user, DateTimeOffset.UtcNow, ct);
        if (!permissions.Contains("establishments.view")) return Results.Problem(statusCode: 403, title: "INSUFFICIENT_PERMISSION");

        var establishment = await db.Set<Establishment>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == tenant, ct);
        if (establishment is null) return Results.NotFound();
        var address = await db.Set<Address>().AsNoTracking().Where(x => x.EstablishmentId == tenant).OrderBy(x => x.Id).Select(x => new { x.Id, x.Street, x.Number, x.Complement, x.District, x.City, x.State, x.PostalCode, x.CountryCode }).FirstOrDefaultAsync(ct);
        var hours = await db.Set<BusinessHour>().AsNoTracking().Where(x => x.EstablishmentId == tenant).OrderBy(x => x.DayOfWeek).ThenBy(x => x.DisplayOrder).Select(x => new { x.Id, x.DayOfWeek, x.OpeningTime, x.ClosingTime, x.Active, x.DisplayOrder }).ToListAsync(ct);
        var settings = await db.Set<EstablishmentSetting>().AsNoTracking().Where(x => x.EstablishmentId == tenant && OperationalSettingKeys.Contains(x.SettingKey)).OrderBy(x => x.SettingKey).Select(x => new { x.SettingKey, x.SettingValue, x.ValueType, x.UpdatedAt }).ToListAsync(ct);

        return Results.Ok(new
        {
            establishment = new { establishment.Id, establishment.PublicCode, establishment.LegalName, establishment.TradeName, establishment.TaxIdentifier, establishment.Timezone, establishment.CurrencyCode, establishment.Status, establishment.Version },
            address,
            businessHours = hours,
            settings = settings.Select(x => new { key = x.SettingKey, valueType = x.ValueType, value = ParseSetting(x.SettingValue, x.ValueType), x.UpdatedAt })
        });
    }

    private static object? ParseSetting(string? value, string valueType) => value is null ? null : valueType switch
    {
        "integer" when int.TryParse(value, out var number) => number,
        "boolean" when bool.TryParse(value, out var flag) => flag,
        _ => value
    };
}
