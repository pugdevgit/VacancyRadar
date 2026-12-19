using Microsoft.EntityFrameworkCore;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>
/// EF Core context for the VacancyRadar database. The schema is owned by Flyway migrations (TZ §6):
/// EF Core never creates or alters tables. Entity mappings for reading are added together with the Api.
/// </summary>
public sealed class VacancyRadarDbContext(DbContextOptions<VacancyRadarDbContext> options) : DbContext(options);
