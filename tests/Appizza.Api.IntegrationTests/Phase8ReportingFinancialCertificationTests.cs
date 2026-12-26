using System.Net;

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
}
