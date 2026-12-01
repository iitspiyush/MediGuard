namespace MediGuard.Application;

public static class Roles
{
    /// <summary>Platform operator: manages organisations, users and the reference catalogue.</summary>
    public const string Administrator = "Administrator";

    /// <summary>Pharmaceutical company staff who submit proposed brand names for screening.</summary>
    public const string BrandScreener = "BrandScreener";

    /// <summary>Hospital pharmacist who maintains the catalogue and runs reviews.</summary>
    public const string Pharmacist = "Pharmacist";

    /// <summary>Hospital staff who record decisions on flagged pairs.</summary>
    public const string Reviewer = "Reviewer";

    public static readonly string[] All = [Administrator, BrandScreener, Pharmacist, Reviewer];
}
