using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// Maps <see cref="VacancyEntity"/> to the table created by <c>V1__create_vacancies.sql</c>.
/// Names are explicit because the schema uses snake_case and is owned by Flyway, not by EF Core.
/// </summary>
internal sealed class VacancyEntityConfiguration : IEntityTypeConfiguration<VacancyEntity>
{
    public void Configure(EntityTypeBuilder<VacancyEntity> builder)
    {
        builder.ToTable("vacancies");
        builder.HasKey(v => v.Id);

        builder.Property(v => v.Id).HasColumnName("id");
        builder.Property(v => v.Source).HasColumnName("source");
        builder.Property(v => v.ExternalId).HasColumnName("external_id");
        builder.Property(v => v.Url).HasColumnName("url");
        builder.Property(v => v.Title).HasColumnName("title");
        builder.Property(v => v.Company).HasColumnName("company");
        builder.Property(v => v.Location).HasColumnName("location");
        builder.Property(v => v.Salary).HasColumnName("salary");
        builder.Property(v => v.Description).HasColumnName("description");
        builder.Property(v => v.PublishedAt).HasColumnName("published_at");
        builder.Property(v => v.CollectedAt).HasColumnName("collected_at");
    }
}
