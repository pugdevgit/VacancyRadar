using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// Maps <see cref="MatchEntity"/> to the table created by <c>V3__create_matches.sql</c>, extended by
/// <c>V5__store_full_score_in_matches.sql</c> and <c>V8__add_telegram_mark_to_matches.sql</c>.
/// </summary>
internal sealed class MatchEntityConfiguration : IEntityTypeConfiguration<MatchEntity>
{
    public void Configure(EntityTypeBuilder<MatchEntity> builder)
    {
        builder.ToTable("matches");
        builder.HasKey(m => new { m.TenantId, m.VacancyId });

        builder.Property(m => m.TenantId).HasColumnName("tenant_id");
        builder.Property(m => m.VacancyId).HasColumnName("vacancy_id");
        builder.Property(m => m.Score).HasColumnName("score");
        builder.Property(m => m.Passed).HasColumnName("passed");
        builder.Property(m => m.Reasons).HasColumnName("reasons").HasColumnType("jsonb");
        builder.Property(m => m.Requirements).HasColumnName("requirements").HasColumnType("jsonb");
        builder.Property(m => m.FilterUpdatedAt).HasColumnName("filter_updated_at");
        builder.Property(m => m.NotifiedAt).HasColumnName("notified_at");
        builder.Property(m => m.TelegramNotifiedAt).HasColumnName("telegram_notified_at");
    }
}
