using Microsoft.EntityFrameworkCore;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// EF Core context for the VacancyRadar database. The schema is owned by Flyway migrations (TZ §6):
/// EF Core never creates or alters tables, it only maps the existing ones.
/// </summary>
public sealed class VacancyRadarDbContext(DbContextOptions<VacancyRadarDbContext> options) : DbContext(options)
{
    public DbSet<VacancyEntity> Vacancies => Set<VacancyEntity>();

    public DbSet<TenantEntity> Tenants => Set<TenantEntity>();

    public DbSet<FilterEntity> Filters => Set<FilterEntity>();

    public DbSet<MatchEntity> Matches => Set<MatchEntity>();

    public DbSet<ApplicationEntity> Applications => Set<ApplicationEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VacancyRadarDbContext).Assembly);
}
