namespace VacancyRadar.Core.Messaging;

// Messages between the services. They hold only ids: the receiver reads the data from the database,
// so it is always current, and a repeated message is harmless.

/// <summary>A new vacancy was saved.</summary>
public sealed record VacancyCollected(long VacancyId);

/// <summary>A vacancy suits the filter of a user.</summary>
public sealed record VacancyMatched(long TenantId, long VacancyId);
