using System.Net;
using System.Text.Json;
using Appizza.Modules.Ordering;
using Appizza.Modules.Payments;
using Appizza.Modules.Tables;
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
}
