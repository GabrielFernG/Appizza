using System.Security.Claims;
using System.Text.Json;
using Appizza.Modules.Devices;
using Appizza.Modules.Identity;
using Appizza.Modules.Tables;
using Appizza.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api;

public static class Phase8AdminDeviceBindingEndpoints
{
    public static IEndpointRouteBuilder MapPhase8AdminDeviceBindingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/operations/table-devices/{deviceId:guid}/bind", Bind).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> Bind(Guid deviceId, AdminBindDeviceTableRequest request, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var denied = await Authorize(principal, db, ct);
        if (denied is not null) return denied;
        var tenant = principal.RequiredGuid("establishment_id");
        var actor = principal.RequiredGuid("sub");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        var device = await db.Set<Device>().FromSqlInterpolated($"select * from devices.device where id = {deviceId} for update").SingleOrDefaultAsync(ct);
        var table = await db.Set<DiningTable>().FromSqlInterpolated($"select * from tables.dining_table where id = {request.TableId} for update").SingleOrDefaultAsync(ct);
        if (device is null || device.EstablishmentId != tenant) return Results.NotFound();
        if (table is null || table.EstablishmentId != tenant) return Results.NotFound();
        if (device.Status is not "active") return Problem(409, "DEVICE_NOT_ELIGIBLE", "O dispositivo não está elegível para vínculo administrativo.");
        if (table.Status is "inactive" or "blocked") return Problem(409, "TABLE_NOT_ELIGIBLE", "A mesa não está elegível para vínculo.");
        if (await db.Set<DeviceTableBinding>().AnyAsync(x => x.DeviceId == deviceId && x.UnboundAt == null, ct)) return Problem(409, "DEVICE_ALREADY_BOUND", "O dispositivo já possui vínculo ativo.");
        if (await db.Set<DeviceTableBinding>().AnyAsync(x => x.DiningTableId == request.TableId && x.UnboundAt == null, ct)) return Problem(409, "TABLE_ALREADY_BOUND", "A mesa já possui vínculo ativo.");
        var now = DateTimeOffset.UtcNow;
        db.Add(new DeviceTableBinding { Id = Guid.NewGuid(), DeviceId = deviceId, DiningTableId = request.TableId, BoundAt = now, BoundByUserId = actor, CreatedAt = now });
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); }
        catch (DbUpdateException) { await tx.RollbackAsync(ct); return Problem(409, "DEVICE_TABLE_BINDING_CONFLICT", "O vínculo não pôde ser criado porque o estado mudou."); }
        return Results.NoContent();
    }

    private static async Task<IResult?> Authorize(ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        if (!principal.IsTokenType("user")) return Problem(403, "INVALID_TOKEN_TYPE", "Token de funcionário necessário.");
        var user = principal.RequiredGuid("sub"); var tenant = principal.RequiredGuid("establishment_id");
        if (!await db.Set<User>().AnyAsync(x => x.Id == user && x.EstablishmentId == tenant && x.Status == "active", ct)) return Results.NotFound();
        var permissions = await PermissionResolver.ResolveAsync(db, user, DateTimeOffset.UtcNow, ct);
        return permissions.Contains("devices.table.configure") ? null : Problem(403, "INSUFFICIENT_PERMISSION", "Permissão insuficiente.");
    }

    private static IResult Problem(int status, string code, string detail) => Results.Problem(statusCode: status, title: detail, detail: detail, extensions: new Dictionary<string, object?> { ["errorCode"] = code });
}

public sealed record AdminBindDeviceTableRequest(Guid TableId);
