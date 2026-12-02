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

/// <param name="ExpectedVersion">The pair's <c>version</c> as last read; when sent, a decision on an outdated view returns 409.</param>
public sealed record DecisionRequestBody(
    [Required] PairStatus? Outcome,
    [StringLength(ReviewDecision.CommentMaxLength)] string? Comment,
    [StringLength(ReviewDecision.MitigationMaxLength)] string? Mitigation,
    Guid? ExpectedVersion);

/// <param name="ExpectedVersion">The match's <c>version</c> as last read; when sent, a decision on an outdated view returns 409.</param>
public sealed record ScreeningDecisionRequestBody(
    [Required] MatchAssessment? Outcome,
    [StringLength(ScreeningDecision.CommentMaxLength)] string? Comment,
    Guid? ExpectedVersion);
