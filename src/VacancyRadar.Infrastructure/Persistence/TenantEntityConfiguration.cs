using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>Maps <see cref="TenantEntity"/> to the table created by <c>V2__create_tenants_and_filters.sql</c>.</summary>
internal sealed class TenantEntityConfiguration : IEntityTypeConfiguration<TenantEntity>
{
    public void Configure(EntityTypeBuilder<TenantEntity> builder)
    {
        builder.ToTable("tenants");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id).HasColumnName("id");
        builder.Property(t => t.Email).HasColumnName("email");
    }
}
