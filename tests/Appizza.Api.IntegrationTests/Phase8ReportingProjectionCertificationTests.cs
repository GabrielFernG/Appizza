using Appizza.Modules.Reporting;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api.IntegrationTests;

public sealed class Phase8ReportingProjectionCertificationTests(Phase1ApiFixture fixture) : IClassFixture<Phase1ApiFixture>
{
    [Fact]
    public async Task AuthoritativeEqualWatermarkRebuildAbsorbsDelayedFinancialEventWithoutAllowingStaleReplay()
    {
        var tenant = await fixture.CreateTenantAsync(1, 0);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        await using var db = fixture.CreateDbContext();
        var processor = new Appizza.Api.ReportingProjectionProcessor(db);

        await processor.UpsertDayAsync(tenant.EstablishmentId, date,
            new Dictionary<string, decimal> { ["net_collected"] = 120m }, 2, CancellationToken.None);
        await processor.UpsertDayAsync(tenant.EstablishmentId, date,
            new Dictionary<string, decimal> { ["net_collected"] = 200m }, 2, CancellationToken.None,
            authoritativeRebuild: true);
        await processor.UpsertDayAsync(tenant.EstablishmentId, date,
            new Dictionary<string, decimal> { ["net_collected"] = 120m }, 2, CancellationToken.None);
        await processor.UpsertDayAsync(tenant.EstablishmentId, date,
            new Dictionary<string, decimal> { ["net_collected"] = 200m }, 2, CancellationToken.None,
            authoritativeRebuild: true);

        Assert.Equal(200m, await db.ReportingDailyProjections
            .Where(x => x.EstablishmentId == tenant.EstablishmentId && x.MetricKey == "net_collected")
            .Select(x => x.Amount).SingleAsync());
    }

    [Fact]
    public async Task ProjectionUpsertIsIdempotentAndRejectsStaleWatermarksAcrossTenants()
    {
        var first = await fixture.CreateTenantAsync(1, 0);
        var second = await fixture.CreateTenantAsync(1, 0);
        var date = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        await using var db = fixture.CreateDbContext();
        var processor = new Appizza.Api.ReportingProjectionProcessor(db);

        await processor.UpsertDayAsync(first.EstablishmentId, date, new Dictionary<string, decimal> { ["ordered_net"] = 10m }, 10, CancellationToken.None);
        await processor.UpsertDayAsync(first.EstablishmentId, date, new Dictionary<string, decimal> { ["ordered_net"] = 99m }, 9, CancellationToken.None);
        await processor.UpsertDayAsync(first.EstablishmentId, date, new Dictionary<string, decimal> { ["ordered_net"] = 10m }, 10, CancellationToken.None);
        await processor.UpsertDayAsync(first.EstablishmentId, date, new Dictionary<string, decimal> { ["ordered_net"] = 77m }, 10, CancellationToken.None);

        Assert.Equal(10m, await db.ReportingDailyProjections.Where(x => x.EstablishmentId == first.EstablishmentId).Select(x => x.Amount).SingleAsync());
        Assert.Equal(10, await db.ReportingDailyProjections.Where(x => x.EstablishmentId == first.EstablishmentId).Select(x => x.SourceWatermark).SingleAsync());
        Assert.Empty(await db.ReportingDailyProjections.Where(x => x.EstablishmentId == second.EstablishmentId).ToListAsync());
    }
}
