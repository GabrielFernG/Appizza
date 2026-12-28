using System.Net;
using System.Text.Json;
using Appizza.Modules.Ordering;
using Appizza.Modules.Payments;
using Appizza.Modules.Tables;
using Appizza.Modules.Devices;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api.IntegrationTests;

public sealed class Phase8ReportingFinancialCertificationTests(Phase1ApiFixture fixture) : IClassFixture<Phase1ApiFixture>
{
    [Fact]
    public async Task ReportingSummaryRejectsInvertedLocalDateRangeAndRequiresReportingPermission()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var authorized = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "reporting.view");
        var invalid = await fixture.GetAsync("api/v1/operations/reporting/summary?from=2026-12-20&to=2026-12-01", authorized);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var withoutPermission = await fixture.CreateUserTokenAsync(tenant.EstablishmentId);
        var forbidden = await fixture.GetAsync("api/v1/operations/reporting/summary", withoutPermission);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task ReportingSummaryUsesExplicitNetAndApprovedFinancialValues()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "reporting.view");
        var now = DateTimeOffset.UtcNow;
        var sessionId = Guid.NewGuid();
        var orderId = Guid.NewGuid();
        await using (var db = fixture.CreateDbContext())
        {
            db.Add(new DiningTable { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, Name = "Finance", InternalCode = "FIN", CreatedAt = now, UpdatedAt = now });
            var tableId = await db.Set<DiningTable>().Where(x => x.EstablishmentId == tenant.EstablishmentId).Select(x => x.Id).FirstAsync();
            db.Add(new TableSession { Id = sessionId, EstablishmentId = tenant.EstablishmentId, DiningTableId = tableId, SessionNumber = "FIN-1", Status = "closed", CustomerIdentificationStatus = "pending", OpenedAt = now.AddHours(-1), ClosedAt = now, CreatedAt = now, UpdatedAt = now, Version = 1 });
            db.Add(new Order { Id = orderId, EstablishmentId = tenant.EstablishmentId, TableSessionId = sessionId, SourceDeviceId = Guid.NewGuid(), ClientSubmissionId = Guid.NewGuid(), Status = "submitted", SubtotalAmount = 100m, DiscountAmount = 10m, TotalAmount = 90m, SubmittedAt = now, CreatedAt = now, UpdatedAt = now, Version = 1 });
            db.AddRange(new OrderItem { Id = Guid.NewGuid(), OrderId = orderId, LocalCartItemId = Guid.NewGuid(), ProductId = Guid.NewGuid(), ProductType = "simple", ProductName = "Valid", Quantity = 1, UnitAmount = 60m, TotalAmount = 60m, ConfigurationVersion = "v1", CommercialStatus = "submitted", CatalogRevisionId = Guid.NewGuid(), Snapshot = "{}", CreatedAt = now, UpdatedAt = now }, new OrderItem { Id = Guid.NewGuid(), OrderId = orderId, LocalCartItemId = Guid.NewGuid(), ProductId = Guid.NewGuid(), ProductType = "simple", ProductName = "Cancelled", Quantity = 1, UnitAmount = 40m, TotalAmount = 40m, ConfigurationVersion = "v1", CommercialStatus = "cancelled", CatalogRevisionId = Guid.NewGuid(), Snapshot = "{}", CreatedAt = now, UpdatedAt = now });
            db.AddRange(new PaymentAttempt { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, TableSessionId = sessionId, Method = PaymentMethod.Cash, Status = PaymentAttemptStatus.Approved, Amount = 90m, CreatedAt = now, UpdatedAt = now, ApprovedAt = now });
            db.AddRange(new PaymentAttempt { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, TableSessionId = sessionId, Method = PaymentMethod.Pix, Status = PaymentAttemptStatus.Declined, Amount = 90m, CreatedAt = now, UpdatedAt = now });
            await db.SaveChangesAsync();
        }
        var response = await fixture.GetAsync($"api/v1/operations/reporting/summary?from={now:yyyy-MM-dd}&to={now:yyyy-MM-dd}", token);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(100m, json.RootElement.GetProperty("orderedGross").GetDecimal());
        Assert.Equal(10m, json.RootElement.GetProperty("discounts").GetDecimal());
        Assert.Equal(90m, json.RootElement.GetProperty("orderNet").GetDecimal());
        Assert.Equal(90m, json.RootElement.GetProperty("approvedPayments").GetDecimal());
    }

    [Fact]
    public async Task ReportingSummaryCountsOnlyCompletedRefundsOnce()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "reporting.view");
        var now = DateTimeOffset.UtcNow;
        var sessionId = Guid.NewGuid();
        await using (var db = fixture.CreateDbContext())
        {
            var table = new DiningTable { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, Name = "Refund", InternalCode = "REF", CreatedAt = now, UpdatedAt = now };
            db.Add(table);
            db.Add(new TableSession { Id = sessionId, EstablishmentId = tenant.EstablishmentId, DiningTableId = table.Id, SessionNumber = "REF-1", Status = "closed", CustomerIdentificationStatus = "pending", OpenedAt = now.AddHours(-1), ClosedAt = now, CreatedAt = now, UpdatedAt = now, Version = 1 });
            var attempt = new PaymentAttempt { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, TableSessionId = sessionId, Method = PaymentMethod.Cash, Status = PaymentAttemptStatus.Approved, Amount = 100m, CreatedAt = now, UpdatedAt = now, ApprovedAt = now };
            db.Add(attempt);
            var completed = new Refund { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, PaymentAttemptId = attempt.Id, Amount = 25m, Status = RefundStatus.Completed, Reason = "partial", CreatedAt = now, UpdatedAt = now };
            var pending = new Refund { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, PaymentAttemptId = attempt.Id, Amount = 30m, Status = RefundStatus.Processing, Reason = "pending", CreatedAt = now, UpdatedAt = now };
            var failed = new Refund { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, PaymentAttemptId = attempt.Id, Amount = 45m, Status = RefundStatus.Failed, Reason = "failed", CreatedAt = now, UpdatedAt = now };
            db.AddRange(completed, pending, failed);
            db.AddRange(new RefundProviderExecution { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, RefundId = completed.Id, Provider = "test", ProviderIdempotencyKey = "completed", Status = RefundProviderExecutionStatus.Completed, CreatedAt = now, UpdatedAt = now }, new RefundProviderExecution { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, RefundId = pending.Id, Provider = "test", ProviderIdempotencyKey = "pending", Status = RefundProviderExecutionStatus.Pending, CreatedAt = now, UpdatedAt = now }, new RefundProviderExecution { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, RefundId = failed.Id, Provider = "test", ProviderIdempotencyKey = "failed", Status = RefundProviderExecutionStatus.TerminalFailure, CreatedAt = now, UpdatedAt = now });
            await db.SaveChangesAsync();
        }
        var response = await fixture.GetAsync($"api/v1/operations/reporting/summary?from={now:yyyy-MM-dd}&to={now:yyyy-MM-dd}", token);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(25m, json.RootElement.GetProperty("refunded").GetDecimal());
    }

    [Fact]
    public async Task ReportingSummarySumsMultipleCompletedRefundsAndNetCollected()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "reporting.view");
        var now = DateTimeOffset.UtcNow;
        var sessionId = Guid.NewGuid();
        await using (var db = fixture.CreateDbContext())
        {
            var table = new DiningTable { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, Name = "Cash refund", InternalCode = "CREF", CreatedAt = now, UpdatedAt = now };
            db.Add(table);
            db.Add(new TableSession { Id = sessionId, EstablishmentId = tenant.EstablishmentId, DiningTableId = table.Id, SessionNumber = "CREF-1", Status = "closed", CustomerIdentificationStatus = "pending", OpenedAt = now.AddHours(-1), ClosedAt = now, CreatedAt = now, UpdatedAt = now, Version = 1 });
            var attempt = new PaymentAttempt { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, TableSessionId = sessionId, Method = PaymentMethod.Cash, Status = PaymentAttemptStatus.Approved, Amount = 100m, CreatedAt = now, UpdatedAt = now, ApprovedAt = now };
            db.Add(attempt);
            db.AddRange(new Refund { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, PaymentAttemptId = attempt.Id, Amount = 20m, Status = RefundStatus.Completed, Reason = "partial-1", CreatedAt = now, UpdatedAt = now }, new Refund { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, PaymentAttemptId = attempt.Id, Amount = 30m, Status = RefundStatus.Completed, Reason = "partial-2", CreatedAt = now, UpdatedAt = now });
            await db.SaveChangesAsync();
        }
        var response = await fixture.GetAsync($"api/v1/operations/reporting/summary?from={now:yyyy-MM-dd}&to={now:yyyy-MM-dd}", token);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(50m, json.RootElement.GetProperty("refunded").GetDecimal());
        Assert.Equal(50m, json.RootElement.GetProperty("netCollected").GetDecimal());
    }

    [Fact]
    public async Task ReportingSummaryUsesCashRefundCompletionBoundaryAndExcludesPriorDayRefunds()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "reporting.view");
        var today = DateTimeOffset.UtcNow.Date.AddHours(12);
        await using (var db = fixture.CreateDbContext())
        {
            var table = new DiningTable { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, Name = "Boundary", InternalCode = "BOUND", CreatedAt = today, UpdatedAt = today };
            db.Add(table);
            var session = new TableSession { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, DiningTableId = table.Id, SessionNumber = "BOUND-1", Status = "closed", CustomerIdentificationStatus = "pending", OpenedAt = today.AddHours(-1), ClosedAt = today, CreatedAt = today, UpdatedAt = today, Version = 1 };
            db.Add(session);
            var attempt = new PaymentAttempt { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, TableSessionId = session.Id, Method = PaymentMethod.Cash, Status = PaymentAttemptStatus.Approved, Amount = 100m, CreatedAt = today, UpdatedAt = today, ApprovedAt = today };
            db.Add(attempt);
            db.AddRange(new Refund { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, PaymentAttemptId = attempt.Id, Amount = 100m, Status = RefundStatus.Completed, Reason = "total", CreatedAt = today, UpdatedAt = today }, new Refund { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, PaymentAttemptId = attempt.Id, Amount = 5m, Status = RefundStatus.Completed, Reason = "prior", CreatedAt = today.AddDays(-1), UpdatedAt = today.AddDays(-1) });
            await db.SaveChangesAsync();
        }
        var response = await fixture.GetAsync($"api/v1/operations/reporting/summary?from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}", token);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(100m, json.RootElement.GetProperty("refunded").GetDecimal());
    }

    [Fact]
    public async Task ReportingSummaryExcludesFullyCancelledOrders()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var token = await fixture.CreateUserTokenAsync(tenant.EstablishmentId, "reporting.view");
        var now = DateTimeOffset.UtcNow;
        await using (var db = fixture.CreateDbContext())
        {
            var table = new DiningTable { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, Name = "Cancelled", InternalCode = "CANCEL", CreatedAt = now, UpdatedAt = now };
            db.Add(table);
            var device = new Device { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, InstallationId = Guid.NewGuid(), Name = "Reporting device", Platform = "android", AppVersion = "1", Status = "active", RegisteredAt = now, CreatedAt = now, UpdatedAt = now };
            db.Add(device);
            var session = new TableSession { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, DiningTableId = table.Id, SessionNumber = "CANCEL-1", Status = "closed", CustomerIdentificationStatus = "pending", OpenedAt = now.AddHours(-1), ClosedAt = now, CreatedAt = now, UpdatedAt = now, Version = 1 };
            db.Add(session);
            var order = new Order { Id = Guid.NewGuid(), EstablishmentId = tenant.EstablishmentId, TableSessionId = session.Id, SourceDeviceId = device.Id, ClientSubmissionId = Guid.NewGuid(), Status = "cancelled", SubtotalAmount = 75m, DiscountAmount = 5m, TotalAmount = 70m, SubmittedAt = now, CreatedAt = now, UpdatedAt = now, Version = 1 };
            db.Add(order);
            db.Add(new OrderItem { Id = Guid.NewGuid(), OrderId = order.Id, LocalCartItemId = Guid.NewGuid(), ProductId = Guid.NewGuid(), ProductType = "simple", ProductName = "Cancelled", Quantity = 1, UnitAmount = 75m, TotalAmount = 75m, ConfigurationVersion = "v1", CommercialStatus = "cancelled", CatalogRevisionId = Guid.NewGuid(), Snapshot = "{}", CreatedAt = now, UpdatedAt = now });
            await db.SaveChangesAsync();
        }
        var response = await fixture.GetAsync($"api/v1/operations/reporting/summary?from={now:yyyy-MM-dd}&to={now:yyyy-MM-dd}", token);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(0m, json.RootElement.GetProperty("orderedGross").GetDecimal());
        Assert.Equal(0m, json.RootElement.GetProperty("discounts").GetDecimal());
        Assert.Equal(0m, json.RootElement.GetProperty("orderNet").GetDecimal());
    }
}
