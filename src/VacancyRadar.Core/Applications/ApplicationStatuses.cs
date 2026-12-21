namespace VacancyRadar.Core.Applications;

/// <summary>How far the user got with a vacancy. The same values are listed in the CHECK constraint of the table.</summary>
public static class ApplicationStatuses
{
    public const string Saved = "saved";
    public const string Applied = "applied";
    public const string Interview = "interview";
    public const string Offer = "offer";
    public const string Rejected = "rejected";

    public static readonly IReadOnlyList<string> All = [Saved, Applied, Interview, Offer, Rejected];
}
