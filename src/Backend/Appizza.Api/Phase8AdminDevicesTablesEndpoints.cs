using System.Security.Claims;
using Appizza.Modules.Devices;
using Appizza.Modules.Identity;
using Appizza.Modules.Tables;
using Appizza.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api;

/// <summary>Read-only administrative projections for the current establishment.</summary>
public static class Phase8AdminDevicesTablesEndpoints
{
    public static IEndpointRouteBuilder MapPhase8AdminDevicesTablesEndpoints(this IEndpointRouteBuilder app)
    {
        var operations = app.MapGroup("/api/v1/operations").RequireAuthorization();
        operations.MapGet("/devices", ListDevices);
        operations.MapGet("/tables", ListTables);
        return app;
    }

    private static async Task<IResult> ListDevices(ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var denied = await Authorize(principal, db, "devices.view", ct);
        if (denied is not null) return denied;
        var establishmentId = principal.RequiredGuid("establishment_id");

        var devices = await db.Set<Device>().AsNoTracking()
            .Where(x => x.EstablishmentId == establishmentId)
            .OrderBy(x => x.Name).ThenBy(x => x.Id)
            .ToListAsync(ct);
        var deviceIds = devices.Select(x => x.Id).ToArray();
        var bindings = await (from binding in db.Set<DeviceTableBinding>().AsNoTracking()
                              join table in db.Set<DiningTable>().AsNoTracking() on binding.DiningTableId equals table.Id
                              where deviceIds.Contains(binding.DeviceId) && binding.UnboundAt == null && table.EstablishmentId == establishmentId
                              select new { binding, table }).ToListAsync(ct);
        var byDevice = bindings.ToDictionary(x => x.binding.DeviceId, x => new AdminDeviceBindingDto(
            x.binding.Id, x.table.Id, x.table.Name, x.table.InternalCode, x.binding.BoundAt, x.binding.Version));

        return Results.Ok(devices.Select(device => new AdminDeviceDto(
            device.Id, device.Name, device.InstallationId, device.DeviceType, device.Platform,
            device.Model, device.AppVersion, device.OperatingSystemVersion, device.Status,
            device.RegisteredAt, device.LastSeenAt, device.BlockedAt, device.Version,
            byDevice.GetValueOrDefault(device.Id))));
    }

    private static async Task<IResult> ListTables(ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var denied = await Authorize(principal, db, "tables.view", ct);
        if (denied is not null) return denied;
        var establishmentId = principal.RequiredGuid("establishment_id");

        var tables = await (from table in db.Set<DiningTable>().AsNoTracking()
                            join sector in db.Set<Sector>().AsNoTracking() on table.SectorId equals sector.Id into sectors
                            from sector in sectors.DefaultIfEmpty()
                            where table.EstablishmentId == establishmentId
                            select new { table, sector }).ToListAsync(ct);
        var tableIds = tables.Select(x => x.table.Id).ToArray();
        var bindings = await (from binding in db.Set<DeviceTableBinding>().AsNoTracking()
                              join device in db.Set<Device>().AsNoTracking() on binding.DeviceId equals device.Id
                              where tableIds.Contains(binding.DiningTableId) && binding.UnboundAt == null && device.EstablishmentId == establishmentId
                              select new { binding, device }).ToListAsync(ct);
        var byTable = bindings.ToDictionary(x => x.binding.DiningTableId, x => new AdminTableBindingDto(
            x.binding.Id, x.device.Id, x.device.Name, x.device.Status, x.binding.BoundAt, x.binding.Version));

        return Results.Ok(tables
            .OrderBy(x => x.sector?.DisplayOrder ?? int.MaxValue)
            .ThenBy(x => x.table.DisplayOrder).ThenBy(x => x.table.Name).ThenBy(x => x.table.Id)
            .Select(x => new AdminTableDto(
                x.table.Id, x.table.Name, x.table.InternalCode, x.table.Capacity, x.table.Status,
                x.table.DisplayOrder, x.table.Version,
                x.sector is null ? null : new AdminSectorDto(x.sector.Id, x.sector.Name, x.sector.DisplayOrder, x.sector.Status),
                byTable.GetValueOrDefault(x.table.Id))));
    }

    private static async Task<IResult?> Authorize(ClaimsPrincipal principal, AppizzaDbContext db, string permission, CancellationToken ct)
    {
        if (!principal.IsTokenType("user")) return Problem(403, "INVALID_TOKEN_TYPE", "Token de funcionário necessário.");
        var userId = principal.RequiredGuid("sub");
        var establishmentId = principal.RequiredGuid("establishment_id");
        if (!await db.Set<User>().AnyAsync(x => x.Id == userId && x.EstablishmentId == establishmentId && x.Status == "active", ct))
            return Results.NotFound();
        var permissions = await PermissionResolver.ResolveAsync(db, userId, DateTimeOffset.UtcNow, ct);
        return permissions.Contains(permission) ? null : Problem(403, "INSUFFICIENT_PERMISSION", "Permissão insuficiente.");
    }

    private static IResult Problem(int status, string code, string detail) => Results.Problem(statusCode: status, title: code, detail: detail, extensions: new Dictionary<string, object?> { ["errorCode"] = code });
}

public sealed record AdminDeviceDto(Guid Id, string Name, Guid InstallationId, string DeviceType, string Platform,
    string? Model, string AppVersion, string? OperatingSystemVersion, string Status, DateTimeOffset RegisteredAt,
    DateTimeOffset? LastSeenAt, DateTimeOffset? BlockedAt, long Version, AdminDeviceBindingDto? ActiveBinding);

public sealed record AdminDeviceBindingDto(Guid BindingId, Guid TableId, string TableName, string? TableInternalCode,
    DateTimeOffset BoundAt, long Version);

public sealed record AdminTableDto(Guid Id, string Name, string? InternalCode, int? Capacity, string Status,
    int DisplayOrder, long Version, AdminSectorDto? Sector, AdminTableBindingDto? ActiveDeviceBinding);

public sealed record AdminSectorDto(Guid Id, string Name, int DisplayOrder, string Status);

public sealed record AdminTableBindingDto(Guid BindingId, Guid DeviceId, string DeviceName, string DeviceStatus,
    DateTimeOffset BoundAt, long Version);
