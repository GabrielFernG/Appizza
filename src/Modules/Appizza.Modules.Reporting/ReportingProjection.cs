using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Appizza.Modules.Reporting;

public sealed class ReportingDailyProjection
{
    public Guid Id { get; set; }
    public Guid EstablishmentId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public string MetricKey { get; set; } = null!;
    public decimal Amount { get; set; }
    public long SourceWatermark { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class ReportingDailyProjectionConfiguration : IEntityTypeConfiguration<ReportingDailyProjection>
{
    public void Configure(EntityTypeBuilder<ReportingDailyProjection> builder)
    {
        builder.ToTable("daily_projection", "reporting"); builder.HasKey(x => x.Id); builder.Property(x => x.MetricKey).HasMaxLength(80); builder.Property(x => x.Amount).HasPrecision(14, 2); builder.HasIndex(x => new { x.EstablishmentId, x.BusinessDate, x.MetricKey }).IsUnique(); builder.HasIndex(x => new { x.EstablishmentId, x.BusinessDate });
    }
}
