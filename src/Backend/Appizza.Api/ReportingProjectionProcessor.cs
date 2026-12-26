using Appizza.Modules.Reporting;
using Appizza.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Appizza.Api;

/// <summary>Idempotent persistence boundary for rebuildable daily reporting projections.</summary>
public sealed class ReportingProjectionProcessor(AppizzaDbContext db)
{
    public async Task UpsertDayAsync(Guid establishmentId, DateOnly businessDate, IReadOnlyDictionary<string, decimal> metrics, long sourceWatermark, CancellationToken ct, bool authoritativeRebuild = false)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var metric in metrics)
        {
            var row = await db.ReportingDailyProjections.SingleOrDefaultAsync(x => x.EstablishmentId == establishmentId && x.BusinessDate == businessDate && x.MetricKey == metric.Key, ct);
            if (row is null)
            {
                db.ReportingDailyProjections.Add(new ReportingDailyProjection
                {
                    Id = Guid.NewGuid(), EstablishmentId = establishmentId, BusinessDate = businessDate,
                    MetricKey = metric.Key, Amount = metric.Value, SourceWatermark = sourceWatermark, UpdatedAt = now
                });
            }
            // Equal watermarks represent the same source position. Ignore an
            // equal-position snapshot so a concurrent/replayed consumer cannot
            // overwrite an already accepted projection with an obsolete view.
            else if (sourceWatermark > row.SourceWatermark || (authoritativeRebuild && sourceWatermark == row.SourceWatermark))
            {
                row.Amount = metric.Value;
                row.SourceWatermark = sourceWatermark;
                row.UpdatedAt = now;
            }
        }
        await db.SaveChangesAsync(ct);
    }
}
