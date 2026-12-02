using System.ComponentModel.DataAnnotations;
using MediGuard.Application;
using MediGuard.Domain;
using Microsoft.AspNetCore.Http;

namespace MediGuard.Web.Models;

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Keep me signed in")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class MedicineFormModel
{
    [Required, StringLength(Medicine.BrandNameMaxLength), Display(Name = "Brand name")]
    public string BrandName { get; set; } = "";

    [StringLength(Medicine.DosageFormMaxLength), Display(Name = "Dosage form")]
    public string? DosageForm { get; set; }

    [StringLength(Medicine.ManufacturerMaxLength)]
    public string? Manufacturer { get; set; }

    /// <summary>Ingredients separated by "+" or new lines, each optionally followed by a strength.</summary>
    [Required, StringLength(2000), Display(Name = "Active ingredients")]
    public string Ingredients { get; set; } = "";
}

public class ImportFormModel
{
    public const long MaxFileBytes = 2 * 1024 * 1024;

    [Required, Display(Name = "CSV file")]
    public IFormFile? File { get; set; }

    [Required, StringLength(ImportBatch.SourceNameMaxLength), Display(Name = "Data source")]
    public string SourceName { get; set; } = "";
}

public class ScreeningFormModel
{
    [Required, StringLength(ScreeningRequest.ProposedNameMaxLength), Display(Name = "Proposed brand name")]
    public string ProposedName { get; set; } = "";

    [StringLength(1000), Display(Name = "Active ingredients")]
    public string? Ingredients { get; set; }

    [StringLength(Medicine.DosageFormMaxLength), Display(Name = "Dosage form")]
    public string? DosageForm { get; set; }

    [StringLength(Medicine.StrengthMaxLength)]
    public string? Strength { get; set; }

    [StringLength(ScreeningRequest.NotesMaxLength)]
    public string? Notes { get; set; }
}

public class DecisionFormModel
{
    [Required]
    public PairStatus? Outcome { get; set; }

    [StringLength(ReviewDecision.CommentMaxLength)]
    public string? Comment { get; set; }

    [StringLength(ReviewDecision.MitigationMaxLength)]
    public string? Mitigation { get; set; }

    /// <summary>The pair version the reviewer was looking at, to detect a competing decision.</summary>
    public Guid? Version { get; set; }
}

public class ScreeningDecisionFormModel
{
    [Required(ErrorMessage = "Choose an assessment.")]
    public MatchAssessment? Outcome { get; set; }

    [StringLength(ScreeningDecision.CommentMaxLength)]
    public string? Comment { get; set; }

    public Guid? Version { get; set; }
}

public class OrganisationFormModel
{
    [Required, StringLength(Organisation.NameMaxLength)]
    public string Name { get; set; } = "";

    [Required]
    public OrganisationType? Type { get; set; }
}

public class UserFormModel
{
    [Required, StringLength(200), Display(Name = "Full name")]
    public string DisplayName { get; set; } = "";

    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [Required, Display(Name = "Organisation")]
    public int? OrganisationId { get; set; }

    [Required]
    public string Role { get; set; } = Roles.BrandScreener;

    [Required, StringLength(100, MinimumLength = 10), DataType(DataType.Password), Display(Name = "Initial password")]
    public string Password { get; set; } = "";
}
