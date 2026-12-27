using System.Globalization;
using System.Security.Claims;
using Appizza.Modules.Auditing;
using Appizza.Modules.Establishments;
using Appizza.Modules.Identity;
using Appizza.Modules.Ordering;
using Appizza.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;

namespace Appizza.Api;

public static class Phase8AdminEstablishmentEndpoints
{
    private static readonly string[] OperationalSettingKeys = [Phase1SettingKeys.MaximumTableDevices, Phase1SettingKeys.SessionOpeningMode, Phase1SettingKeys.TableReleaseMode, Phase1SettingKeys.CpfRetentionDays, Phase1SettingKeys.DeliveryAutoConfirmationEnabled, Phase1SettingKeys.DeliveryAutoConfirmationMinutes, Phase1SettingKeys.DeliveryAutoContestationWindowMinutes, Phase4Ordering.SimulationValiditySetting];
    public static IEndpointRouteBuilder MapPhase8AdminEstablishmentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/operations/establishment", Get).RequireAuthorization();
        app.MapPut("/api/v1/operations/establishment/settings/{key}", UpdateSetting).RequireAuthorization();
        app.MapGet("/api/v1/operations/users", GetUsers).RequireAuthorization();
        app.MapPost("/api/v1/operations/users", CreateUser).RequireAuthorization();
        app.MapPut("/api/v1/operations/users/{id:guid}", UpdateUser).RequireAuthorization();
        app.MapPost("/api/v1/operations/users/{id:guid}/status", ChangeUserStatus).RequireAuthorization();
        app.MapPost("/api/v1/operations/users/{id:guid}/password", ResetPassword).RequireAuthorization();
        app.MapGet("/api/v1/operations/roles", GetRoles).RequireAuthorization();
        app.MapGet("/api/v1/operations/permissions", GetPermissions).RequireAuthorization();
        app.MapPost("/api/v1/operations/roles", CreateRole).RequireAuthorization();
        app.MapPut("/api/v1/operations/roles/{id:guid}", UpdateRole).RequireAuthorization();
        app.MapPost("/api/v1/operations/users/{id:guid}/roles", AssignRole).RequireAuthorization();
        app.MapDelete("/api/v1/operations/users/{id:guid}/roles/{roleId:guid}", RevokeRole).RequireAuthorization();
        return app;
    }
    private sealed record SettingUpdateRequest(string? Value, string? Version);
    private sealed record UserCreateRequest(string Name, string Login, string Password, string? Email, string? Phone, Guid? RoleId);
    private sealed record UserUpdateRequest(string Name, string? Email, string? Phone, long Version);
    private sealed record UserStatusRequest(string Status, long Version);
    private sealed record PasswordResetRequest(string Password, long Version);
    private sealed record RoleRequest(string Name, string? Description, Guid[] PermissionIds, string? Version);
    private sealed record RoleAssignmentRequest(Guid RoleId);
    private static async Task<IResult> UpdateSetting(string key, SettingUpdateRequest request, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "establishments.settings.manage", ct);
        if (auth is not null) return auth;
        if (!OperationalSettingKeys.Contains(key, StringComparer.Ordinal)) return Results.NotFound();
        var tenant = principal.RequiredGuid("establishment_id");
        await using var settingsTx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenant.ToString()}, 0))", ct);
        var setting = await db.Set<EstablishmentSetting>().SingleOrDefaultAsync(x => x.EstablishmentId == tenant && x.SettingKey == key, ct);
        if (setting is null) return Results.NotFound();
        var normalized = NormalizeSetting(key, setting.ValueType, request.Value, out var error);
        if (error is not null) return Results.ValidationProblem(new Dictionary<string, string[]> { ["value"] = [error] });
        if (request.Version is not null && (!long.TryParse(request.Version, NumberStyles.Integer, CultureInfo.InvariantCulture, out var version) || (setting.UpdatedAt != default && version != setting.UpdatedAt.UtcDateTime.Ticks))) return Results.Conflict(new { errorCode = "SETTING_VERSION_CONFLICT" });
        var now = DateTimeOffset.UtcNow;
        setting.SettingValue = normalized; setting.UpdatedAt = now; setting.UpdatedBy = principal.RequiredGuid("sub");
        db.AuditEntries.Add(new AuditEntry { Id = Guid.NewGuid(), EstablishmentId = tenant, AggregateType = "EstablishmentSetting", AggregateId = setting.Id, ActorUserId = principal.RequiredGuid("sub"), Action = "establishment.setting.updated", Reason = key, Outcome = "success", OccurredAt = now });
        await db.SaveChangesAsync(ct);
        await settingsTx.CommitAsync(ct);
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

    private static async Task<IResult> CreateUser(UserCreateRequest request, ClaimsPrincipal principal, AppizzaDbContext db, IPasswordHasher<User> hasher, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.users.manage", ct); if (auth is not null) return auth;
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Login) || request.Password.Length < 12) return Results.ValidationProblem(new Dictionary<string, string[]> { ["user"] = ["Nome, login e senha forte são obrigatórios."] });
        var tenant = principal.RequiredGuid("establishment_id");
        if (await db.Set<User>().AnyAsync(x => x.EstablishmentId == tenant && x.Login == request.Login, ct)) return Results.Conflict(new { errorCode = "LOGIN_ALREADY_EXISTS" });
        if (request.RoleId.HasValue && !await db.Set<Role>().AnyAsync(x => x.Id == request.RoleId && x.EstablishmentId == tenant && x.Status == "active", ct)) return Results.NotFound();
        var now = DateTimeOffset.UtcNow; var user = new User { Id = Guid.NewGuid(), EstablishmentId = tenant, Name = request.Name.Trim(), Login = request.Login.Trim(), Email = request.Email?.Trim(), Phone = request.Phone?.Trim(), CreatedAt = now, UpdatedAt = now, CreatedBy = principal.RequiredGuid("sub") };
        user.PasswordHash = hasher.HashPassword(user, request.Password); db.Add(user);
        if (request.RoleId.HasValue) db.Add(new UserRole { Id = Guid.NewGuid(), UserId = user.Id, RoleId = request.RoleId.Value, CreatedAt = now, CreatedBy = principal.RequiredGuid("sub") });
        AddAudit(db, tenant, user.Id, principal, "identity.user.created", now); await db.SaveChangesAsync(ct); return Results.Created($"/api/v1/operations/users/{user.Id}", new { user.Id, user.Name, user.Login });
    }

    private static async Task<IResult> UpdateUser(Guid id, UserUpdateRequest request, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.users.manage", ct); if (auth is not null) return auth;
        var tenant = principal.RequiredGuid("establishment_id"); await using var continuityTx = await db.Database.BeginTransactionAsync(ct); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenant.ToString()}, 0))", ct); var user = await db.Set<User>().SingleOrDefaultAsync(x => x.Id == id && x.EstablishmentId == tenant, ct); if (user is null) return Results.NotFound();
        if (user.Version != request.Version) return Results.Conflict(new { errorCode = "USER_VERSION_CONFLICT" });
        user.Name = request.Name.Trim(); user.Email = request.Email?.Trim(); user.Phone = request.Phone?.Trim(); user.UpdatedAt = DateTimeOffset.UtcNow; user.UpdatedBy = principal.RequiredGuid("sub"); user.Version++;
        AddAudit(db, tenant, id, principal, "identity.user.updated", user.UpdatedAt); await db.SaveChangesAsync(ct); return Results.NoContent();
    }

    private static async Task<IResult> ChangeUserStatus(Guid id, UserStatusRequest request, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.users.manage", ct); if (auth is not null) return auth;
        var tenant = principal.RequiredGuid("establishment_id"); await using var continuityTx = await db.Database.BeginTransactionAsync(ct); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenant.ToString()}, 0))", ct); var user = await db.Set<User>().SingleOrDefaultAsync(x => x.Id == id && x.EstablishmentId == tenant, ct); if (user is null) return Results.NotFound();
        if (request.Status is not ("active" or "inactive")) return Results.ValidationProblem(new Dictionary<string, string[]> { ["status"] = ["Status inválido."] });
        if (user.Version != request.Version) return Results.Conflict(new { errorCode = "USER_VERSION_CONFLICT" });
        if (request.Status == "inactive" && user.Status == "active" && await IsLastAdministrator(db, tenant, id, ct)) return Results.Conflict(new { errorCode = "LAST_ADMINISTRATOR_PROTECTED" });
        user.Status = request.Status; user.UpdatedAt = DateTimeOffset.UtcNow; user.UpdatedBy = principal.RequiredGuid("sub"); user.Version++;
        if (request.Status == "inactive") await db.Set<UserSession>().Where(x => x.UserId == id && x.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, user.UpdatedAt), ct);
        AddAudit(db, tenant, id, principal, "identity.user.status_changed", user.UpdatedAt); await db.SaveChangesAsync(ct); await continuityTx.CommitAsync(ct); return Results.NoContent();
    }

    private static async Task<IResult> ResetPassword(Guid id, PasswordResetRequest request, ClaimsPrincipal principal, AppizzaDbContext db, IPasswordHasher<User> hasher, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.users.manage", ct); if (auth is not null) return auth;
        var tenant = principal.RequiredGuid("establishment_id"); var user = await db.Set<User>().SingleOrDefaultAsync(x => x.Id == id && x.EstablishmentId == tenant, ct); if (user is null) return Results.NotFound();
        if (request.Password.Length < 12) return Results.ValidationProblem(new Dictionary<string, string[]> { ["password"] = ["A senha deve possuir ao menos 12 caracteres."] });
        if (user.Version != request.Version) return Results.Conflict(new { errorCode = "USER_VERSION_CONFLICT" });
        var now = DateTimeOffset.UtcNow; user.PasswordHash = hasher.HashPassword(user, request.Password); user.UpdatedAt = now; user.UpdatedBy = principal.RequiredGuid("sub"); user.Version++;
        await db.Set<UserSession>().Where(x => x.UserId == id && x.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now), ct); AddAudit(db, tenant, id, principal, "identity.user.password_reset", now); await db.SaveChangesAsync(ct); return Results.NoContent();
    }

    private static async Task<IResult> GetRoles(ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.roles.manage", ct); if (auth is not null) return auth;
        var tenant = principal.RequiredGuid("establishment_id");
        var roles = await db.Set<Role>().AsNoTracking().Where(x => x.EstablishmentId == tenant).OrderBy(x => x.Name).ToListAsync(ct);
        var roleIds = roles.Select(x => x.Id).ToArray();
        var permissions = await db.Set<RolePermission>().AsNoTracking().Where(x => roleIds.Contains(x.RoleId) && x.ScopeId == null).ToListAsync(ct);
        return Results.Ok(roles.Select(role => new { role.Id, role.Name, role.Description, role.Status, role.IsSystemRole, version = role.UpdatedAt.UtcDateTime.Ticks.ToString(CultureInfo.InvariantCulture), permissionIds = permissions.Where(x => x.RoleId == role.Id).Select(x => x.PermissionId).ToArray() }));
    }

    private static async Task<IResult> GetPermissions(ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.roles.manage", ct);
        if (auth is not null) return auth;
        var permissions = await db.Set<Permission>().AsNoTracking().OrderBy(x => x.Code)
            .Select(x => new { x.Id, x.Code, x.Description }).ToListAsync(ct);
        var caller = await PermissionResolver.ResolveAsync(db, principal.RequiredGuid("sub"), DateTimeOffset.UtcNow, ct);
        return Results.Ok(permissions.Where(x => caller.Contains(x.Code)));
    }

    private static async Task<IResult> CreateRole(RoleRequest request, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.roles.manage", ct); if (auth is not null) return auth;
        var tenant = principal.RequiredGuid("establishment_id"); var allowed = await AllowedPermissionIds(principal, db, request.PermissionIds, ct); if (!allowed) return Results.Forbid();
        if (string.IsNullOrWhiteSpace(request.Name)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Nome obrigatório."] });
        var now = DateTimeOffset.UtcNow; var role = new Role { Id = Guid.NewGuid(), EstablishmentId = tenant, Name = request.Name.Trim(), Description = request.Description?.Trim(), CreatedAt = now, UpdatedAt = now, CreatedBy = principal.RequiredGuid("sub") }; db.Add(role);
        foreach (var permissionId in request.PermissionIds.Distinct()) db.Add(new RolePermission { Id = Guid.NewGuid(), RoleId = role.Id, PermissionId = permissionId, CreatedAt = now });
        AddAudit(db, tenant, role.Id, principal, "identity.role.created", now); await db.SaveChangesAsync(ct); return Results.Created($"/api/v1/operations/roles/{role.Id}", new { role.Id, role.Name });
    }

    private static async Task<IResult> UpdateRole(Guid id, RoleRequest request, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.roles.manage", ct); if (auth is not null) return auth;
        var tenant = principal.RequiredGuid("establishment_id"); await using var continuityTx = await db.Database.BeginTransactionAsync(ct); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenant.ToString()}, 0))", ct); var role = await db.Set<Role>().SingleOrDefaultAsync(x => x.Id == id && x.EstablishmentId == tenant, ct); if (role is null) return Results.NotFound(); if (role.IsSystemRole) return Results.Conflict(new { errorCode = "SYSTEM_ROLE_IMMUTABLE" }); if (request.Version is null || !long.TryParse(request.Version, NumberStyles.Integer, CultureInfo.InvariantCulture, out var roleVersion) || roleVersion != role.UpdatedAt.UtcDateTime.Ticks) return Results.Conflict(new { errorCode = "ROLE_VERSION_CONFLICT" }); if (!await AllowedPermissionIds(principal, db, request.PermissionIds, ct)) return Results.Forbid();
        var requestedCodes = await db.Set<Permission>().Where(x => request.PermissionIds.Contains(x.Id)).Select(x => x.Code).ToListAsync(ct);
        var removesAdministrativeCapability = !requestedCodes.Contains("identity.users.manage") && !requestedCodes.Contains("identity.roles.manage");
        if (removesAdministrativeCapability)
        {
            var assignedUsers = await db.Set<UserRole>().Where(x => x.RoleId == id && (x.ValidUntil == null || x.ValidUntil > DateTimeOffset.UtcNow)).Select(x => x.UserId).ToListAsync(ct);
            foreach (var assignedUser in assignedUsers)
                if (!await HasAdministrativePermissionWithoutRole(db, tenant, assignedUser, id, ct) && await IsLastAdministrator(db, tenant, assignedUser, ct))
                    return Results.Conflict(new { errorCode = "LAST_ADMINISTRATOR_PROTECTED" });
        }
        role.Name = request.Name.Trim(); role.Description = request.Description?.Trim(); role.UpdatedAt = DateTimeOffset.UtcNow; role.UpdatedBy = principal.RequiredGuid("sub"); db.RemoveRange(db.Set<RolePermission>().Where(x => x.RoleId == id)); foreach (var permissionId in request.PermissionIds.Distinct()) db.Add(new RolePermission { Id = Guid.NewGuid(), RoleId = id, PermissionId = permissionId, CreatedAt = role.UpdatedAt }); AddAudit(db, tenant, id, principal, "identity.role.updated", role.UpdatedAt); await db.SaveChangesAsync(ct); await continuityTx.CommitAsync(ct); return Results.NoContent();
    }

    private static async Task<IResult> AssignRole(Guid id, RoleAssignmentRequest request, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.users.manage", ct); if (auth is not null) return auth; var tenant = principal.RequiredGuid("establishment_id"); var role = await db.Set<Role>().SingleOrDefaultAsync(x => x.Id == request.RoleId && x.EstablishmentId == tenant, ct); var user = await db.Set<User>().SingleOrDefaultAsync(x => x.Id == id && x.EstablishmentId == tenant, ct); if (role is null || user is null) return Results.NotFound(); if (!await AllowedPermissionIds(principal, db, await db.Set<RolePermission>().Where(x => x.RoleId == role.Id).Select(x => x.PermissionId).ToArrayAsync(ct), ct)) return Results.Forbid(); var now = DateTimeOffset.UtcNow; if (!await db.Set<UserRole>().AnyAsync(x => x.UserId == id && x.RoleId == role.Id && (x.ValidUntil == null || x.ValidUntil > now), ct)) db.Add(new UserRole { Id = Guid.NewGuid(), UserId = id, RoleId = role.Id, CreatedAt = now, CreatedBy = principal.RequiredGuid("sub") }); AddAudit(db, tenant, id, principal, "identity.user.role_assigned", now); await db.SaveChangesAsync(ct); return Results.NoContent();
    }

    private static async Task<IResult> RevokeRole(Guid id, Guid roleId, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        var auth = await Authorize(principal, db, "identity.users.manage", ct); if (auth is not null) return auth; var tenant = principal.RequiredGuid("establishment_id"); await using var continuityTx = await db.Database.BeginTransactionAsync(ct); await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenant.ToString()}, 0))", ct); var assignment = await (from ur in db.Set<UserRole>() join role in db.Set<Role>() on ur.RoleId equals role.Id where ur.UserId == id && ur.RoleId == roleId && role.EstablishmentId == tenant && ur.ValidUntil == null select ur).SingleOrDefaultAsync(ct); if (assignment is null) return Results.NotFound();
        if (!await HasAdministrativePermissionWithoutRole(db, tenant, id, roleId, ct) && await IsLastAdministrator(db, tenant, id, ct)) return Results.Conflict(new { errorCode = "LAST_ADMINISTRATOR_PROTECTED" });
        assignment.ValidUntil = DateTimeOffset.UtcNow; AddAudit(db, tenant, id, principal, "identity.user.role_revoked", assignment.ValidUntil.Value); await db.SaveChangesAsync(ct); await continuityTx.CommitAsync(ct); return Results.NoContent();
    }

    private static async Task<bool> AllowedPermissionIds(ClaimsPrincipal principal, AppizzaDbContext db, IEnumerable<Guid> permissionIds, CancellationToken ct)
    {
        var caller = await PermissionResolver.ResolveAsync(db, principal.RequiredGuid("sub"), DateTimeOffset.UtcNow, ct); var codes = await db.Set<Permission>().Where(x => permissionIds.Contains(x.Id)).Select(x => x.Code).ToListAsync(ct); return codes.Count == permissionIds.Distinct().Count() && codes.All(caller.Contains);
    }

    private static async Task<bool> IsLastAdministrator(AppizzaDbContext db, Guid tenant, Guid excluded, CancellationToken ct)
    {
        var candidates = await db.Set<User>().AsNoTracking()
            .Where(x => x.EstablishmentId == tenant && x.Id != excluded && x.Status == "active")
            .Select(x => x.Id).ToListAsync(ct);

        foreach (var candidate in candidates)
        {
            var permissions = await PermissionResolver.ResolveAsync(db, candidate, DateTimeOffset.UtcNow, ct);
            if (permissions.Contains("identity.users.manage") || permissions.Contains("identity.roles.manage"))
                return false;
        }

        return true;
    }

    private static async Task<bool> HasAdministrativePermissionWithoutRole(AppizzaDbContext db, Guid tenant, Guid userId, Guid excludedRoleId, CancellationToken ct)
    {
        var roleIds = await db.Set<UserRole>().Where(x => x.UserId == userId && x.RoleId != excludedRoleId && (x.ValidUntil == null || x.ValidUntil > DateTimeOffset.UtcNow)).Select(x => x.RoleId).ToListAsync(ct);
        var permissions = await (from rp in db.Set<RolePermission>() join p in db.Set<Permission>() on rp.PermissionId equals p.Id where roleIds.Contains(rp.RoleId) select p.Code).ToListAsync(ct);
        return permissions.Contains("identity.users.manage") || permissions.Contains("identity.roles.manage");
    }

    private static void AddAudit(AppizzaDbContext db, Guid tenant, Guid aggregate, ClaimsPrincipal principal, string action, DateTimeOffset now) => db.AuditEntries.Add(new AuditEntry { Id = Guid.NewGuid(), EstablishmentId = tenant, AggregateType = "User", AggregateId = aggregate, ActorUserId = principal.RequiredGuid("sub"), Action = action, Outcome = "success", OccurredAt = now });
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
        return Results.Ok(new { establishment = new { establishment.Id, establishment.PublicCode, establishment.LegalName, establishment.TradeName, establishment.TaxIdentifier, establishment.Timezone, establishment.CurrencyCode, establishment.Status, establishment.Version }, address, businessHours = hours, settings = settings.Select(x => new { key = x.SettingKey, valueType = x.ValueType, value = ParseSetting(x.SettingValue, x.ValueType), version = x.UpdatedAt.UtcDateTime.Ticks.ToString(CultureInfo.InvariantCulture) }) });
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
