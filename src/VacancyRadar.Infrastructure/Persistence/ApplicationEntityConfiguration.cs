using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>Maps <see cref="ApplicationEntity"/> to the table created by <c>V4__create_applications.sql</c>.</summary>
internal sealed class ApplicationEntityConfiguration : IEntityTypeConfiguration<ApplicationEntity>
{
    public void Configure(EntityTypeBuilder<ApplicationEntity> builder)
    {
        builder.ToTable("applications");
        builder.HasKey(a => new { a.TenantId, a.VacancyId });
        builder.HasOne(a => a.Vacancy).WithMany().HasForeignKey(a => a.VacancyId);

        builder.Property(a => a.TenantId).HasColumnName("tenant_id");
        builder.Property(a => a.VacancyId).HasColumnName("vacancy_id");
        builder.Property(a => a.Status).HasColumnName("status");
        builder.Property(a => a.Note).HasColumnName("note");
        builder.Property(a => a.CreatedAt).HasColumnName("created_at");
        builder.Property(a => a.UpdatedAt).HasColumnName("updated_at");
    }
}
