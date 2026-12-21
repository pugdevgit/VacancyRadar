using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace VacancyRadar.Infrastructure.Persistence;

/// <summary>Maps <see cref="FilterEntity"/> to the table created by <c>V2__create_tenants_and_filters.sql</c>.</summary>
internal sealed class FilterEntityConfiguration : IEntityTypeConfiguration<FilterEntity>
{
    // jsonb "word → points" and back.
    private static readonly ValueConverter<IReadOnlyDictionary<string, int>, string> WordsConverter = new(
        words => JsonSerializer.Serialize(words, JsonSerializerOptions.Default),
        json => JsonSerializer.Deserialize<Dictionary<string, int>>(json, JsonSerializerOptions.Default)!);

    // EF Core asks how to compare collections when it tracks changes. Filters are never changed through EF Core.
    private static readonly ValueComparer<IReadOnlyDictionary<string, int>> WordsComparer = new(
        favorStructuralComparisons: false);

    public void Configure(EntityTypeBuilder<FilterEntity> builder)
    {
        builder.ToTable("filters");
        builder.HasKey(f => f.TenantId);

        builder.Property(f => f.TenantId).HasColumnName("tenant_id");
        builder.Property(f => f.Keywords).HasColumnName("keywords").HasColumnType("jsonb")
            .HasConversion(WordsConverter, WordsComparer);
        builder.Property(f => f.StopWords).HasColumnName("stop_words").HasColumnType("jsonb")
            .HasConversion(WordsConverter, WordsComparer);
        builder.Property(f => f.WorkFormat).HasColumnName("work_format");
        builder.Property(f => f.City).HasColumnName("city");
        builder.Property(f => f.EnglishLevel).HasColumnName("english_level");
        builder.Property(f => f.ExperienceYears).HasColumnName("experience_years");
        builder.Property(f => f.Threshold).HasColumnName("threshold");
        builder.Property(f => f.UpdatedAt).HasColumnName("updated_at");
    }
}
