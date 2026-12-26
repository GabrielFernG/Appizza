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
        if (!permissions.Contains("reporting.view")) return Results.Problem(statusCode: 403, title: "INSUFFICIENT_PERMISSION");
        var establishment = await db.Set<Appizza.Modules.Establishments.Establishment>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == tenant, ct);
        if (establishment is null) return Results.NotFound();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(establishment.Timezone);
        var localToday = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).Date;
        var startLocal = from?.ToDateTime(TimeOnly.MinValue) ?? localToday.AddDays(-30);
        var endLocal = to?.ToDateTime(TimeOnly.MaxValue) ?? localToday.AddDays(1).AddTicks(-1);
        var start = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(startLocal, DateTimeKind.Unspecified), zone);
        var end = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(endLocal, DateTimeKind.Unspecified), zone);
        if (end < start) return Results.ValidationProblem(new Dictionary<string, string[]> { ["dateRange"] = ["Intervalo inválido."] });
        var orders = db.Set<Order>().AsNoTracking().Where(x => x.EstablishmentId == tenant && x.SubmittedAt >= start && x.SubmittedAt <= end);
        var validOrderIds = db.Set<OrderItem>().AsNoTracking().Where(x => orders.Select(o => o.Id).Contains(x.OrderId) && x.CommercialStatus != "cancelled").Select(x => x.OrderId).Distinct();
        var orderedGross = await orders.Where(x => validOrderIds.Contains(x.Id)).SumAsync(x => (decimal?)x.SubtotalAmount, ct) ?? 0m;
        var discounts = await orders.Where(x => validOrderIds.Contains(x.Id)).SumAsync(x => (decimal?)x.DiscountAmount, ct) ?? 0m;
        var approvedPayments = await db.Set<PaymentAttempt>().AsNoTracking().Where(x => x.EstablishmentId == tenant && x.ApprovedAt >= start && x.ApprovedAt <= end && x.Status == PaymentAttemptStatus.Approved).SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        var completedRefunds = from refund in db.Set<Refund>().AsNoTracking()
                              join attempt in db.Set<PaymentAttempt>().AsNoTracking() on refund.PaymentAttemptId equals attempt.Id
                              join execution in db.Set<RefundProviderExecution>().AsNoTracking() on refund.Id equals execution.RefundId into executions
                              from execution in executions.DefaultIfEmpty()
                              let completedAt = attempt.Method == PaymentMethod.Cash ? refund.UpdatedAt : execution.UpdatedAt
                              where refund.EstablishmentId == tenant && refund.Status == RefundStatus.Completed
                                    && (attempt.Method == PaymentMethod.Cash || execution.Status == RefundProviderExecutionStatus.Completed)
                                    && completedAt >= start && completedAt <= end
                              select new { refund.Id, refund.Amount };
        var refunded = await completedRefunds.Distinct().SumAsync(x => (decimal?)x.Amount, ct) ?? 0m;
        return Results.Ok(new { from = start, to = end, consistency = "eventual", orderedGross, discounts, orderNet = orderedGross - discounts, approvedPayments, refunded, netCollected = approvedPayments - refunded });
    }
}
