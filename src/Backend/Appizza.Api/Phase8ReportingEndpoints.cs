using System.Security.Claims;
using Appizza.Modules.Identity;
using Appizza.Modules.Ordering;
using Appizza.Modules.Payments;
using Appizza.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api;

public static class Phase8ReportingEndpoints
{
    public static IEndpointRouteBuilder MapPhase8ReportingEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/operations/reporting/summary", GetSummary).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> GetSummary(DateOnly? from, DateOnly? to, ClaimsPrincipal principal, AppizzaDbContext db, CancellationToken ct)
    {
        if (!principal.IsTokenType("user")) return Results.Problem(statusCode: 403, title: "INVALID_TOKEN_TYPE");
        var tenant = principal.RequiredGuid("establishment_id"); var user = principal.RequiredGuid("sub");
        if (!await db.Set<User>().AnyAsync(x => x.Id == user && x.EstablishmentId == tenant && x.Status == "active", ct)) return Results.NotFound();
        var permissions = await PermissionResolver.ResolveAsync(db, user, DateTimeOffset.UtcNow, ct);
        if (!permissions.Contains("establishments.view")) return Results.Problem(statusCode: 403, title: "INSUFFICIENT_PERMISSION");
        var start = from?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) ?? DateTime.UtcNow.Date.AddDays(-30);
        var end = (to?.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc) ?? DateTime.UtcNow);
        if (end < start) return Results.ValidationProblem(new Dictionary<string, string[]> { ["dateRange"] = ["Intervalo inválido."] });
        var orders = db.Set<Order>().AsNoTracking().Where(x => x.EstablishmentId == tenant && x.SubmittedAt >= start && x.SubmittedAt <= end);
        var validOrderIds = db.Set<OrderItem>().AsNoTracking().Where(x => orders.Select(o => o.Id).Contains(x.OrderId) && x.CommercialStatus != "cancelled").Select(x => x.OrderId).Distinct();
        var orderedGross = await orders.Where(x => validOrderIds.Contains(x.Id)).SumAsync(x => (decimal?)x.SubtotalAmount, ct) ?? 0m;
        var discounts = await orders.Where(x => validOrderIds.Contains(x.Id)).SumAsync(x => (decimal?)x.DiscountAmount, ct) ?? 0m;
        var approvedPayments = await db.Set<PaymentAttempt>().AsNoTracking().Where(x => x.EstablishmentId == tenant && x.CreatedAt >= start && x.CreatedAt <= end && x.Status == PaymentAttemptStatus.Approved).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var refunded = await db.Set<Refund>().AsNoTracking().Where(x => x.EstablishmentId == tenant && x.CreatedAt >= start && x.CreatedAt <= end && x.Status == RefundStatus.Completed).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        return Results.Ok(new { from = start, to = end, consistency = "eventual", orderedGross, discounts, orderNet = orderedGross - discounts, approvedPayments, refunded, netCollected = approvedPayments - refunded });
    }
}
