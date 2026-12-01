using System.ComponentModel.DataAnnotations;
using MediGuard.Domain;

namespace MediGuard.Web.Api;

public sealed record TokenRequest([Required, EmailAddress] string Email, [Required] string Password);

public sealed record ScreeningRequestBody(
    [Required, StringLength(ScreeningRequest.ProposedNameMaxLength)] string ProposedName,
    [MaxLength(20)] IReadOnlyList<string>? Ingredients,
    [StringLength(Medicine.DosageFormMaxLength)] string? DosageForm,
    [StringLength(Medicine.StrengthMaxLength)] string? Strength,
    [StringLength(ScreeningRequest.NotesMaxLength)] string? Notes);

public sealed record DecisionRequestBody(
    [Required] PairStatus? Outcome,
    [StringLength(ReviewDecision.CommentMaxLength)] string? Comment,
    [StringLength(ReviewDecision.MitigationMaxLength)] string? Mitigation);
