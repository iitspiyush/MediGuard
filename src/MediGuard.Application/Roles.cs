namespace MediGuard.Application;

public static class Roles
{
    public const string Administrator = "Administrator";

    public const string BrandScreener = "BrandScreener";

    public const string Pharmacist = "Pharmacist";

    public const string Reviewer = "Reviewer";

    public static readonly string[] All = [Administrator, BrandScreener, Pharmacist, Reviewer];


    public static bool FitsOrganisation(string role, Domain.OrganisationType type) => (role, type) switch
    {
        (BrandScreener, Domain.OrganisationType.PharmaceuticalCompany) => true,
        (Pharmacist or Reviewer, Domain.OrganisationType.Hospital) => true,
        _ => false
    };
}
