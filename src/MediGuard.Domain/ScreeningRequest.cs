namespace MediGuard.Domain;

/// <summary>A pharmaceutical company's request to screen a proposed brand name.</summary>
public class ScreeningRequest
{
    public const int ProposedNameMaxLength = 200;
    public const int NotesMaxLength = 2000;

    private readonly List<ScreeningMatch> _matches = [];

    private ScreeningRequest() { }

    public ScreeningRequest(
        int organisationId,
        string requestedByUserId,
        string proposedName,
        IEnumerable<string> proposedIngredients,
        string? dosageForm,
        string? strength,
        string? notes)
    {
        OrganisationId = organisationId;
        RequestedByUserId = Guard.Required(requestedByUserId, 450, nameof(requestedByUserId));
        ProposedName = Guard.Required(proposedName, ProposedNameMaxLength, nameof(proposedName));
        ProposedIngredients = proposedIngredients
            .Select(i => Guard.Optional(i, Ingredient.NameMaxLength, nameof(proposedIngredients)))
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        DosageForm = Guard.Optional(dosageForm, Medicine.DosageFormMaxLength, nameof(dosageForm));
        Strength = Guard.Optional(strength, Medicine.StrengthMaxLength, nameof(strength));
        Notes = Guard.Optional(notes, NotesMaxLength, nameof(notes));
        RequestedAt = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public int OrganisationId { get; private set; }
    public string RequestedByUserId { get; private set; } = "";
    public string ProposedName { get; private set; } = "";
    public List<string> ProposedIngredients { get; private set; } = [];
    public string? DosageForm { get; private set; }
    public string? Strength { get; private set; }
    public string? Notes { get; private set; }
    public DateTime RequestedAt { get; private set; }

    /// <summary>How many reference medicines the name was compared against.</summary>
    public int ComparedCount { get; private set; }

    public IReadOnlyCollection<ScreeningMatch> Matches => _matches;

    public void RecordResults(int comparedCount, IEnumerable<ScreeningMatch> rankedMatches)
    {
        if (_matches.Count > 0)
            throw new InvalidOperationException("Screening results have already been recorded.");

        ArgumentOutOfRangeException.ThrowIfNegative(comparedCount);
        ComparedCount = comparedCount;
        _matches.AddRange(rankedMatches);
    }
}

public class ScreeningMatch
{
    private ScreeningMatch() { }

    public ScreeningMatch(int rank, int medicineId, SimilaritySignals signals, IEnumerable<string> reasons)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(rank, 1);

        Rank = rank;
        MedicineId = medicineId;
        Signals = signals ?? throw new ArgumentNullException(nameof(signals));
        Reasons = [.. reasons];
    }

    public int Id { get; private set; }
    public int ScreeningRequestId { get; private set; }
    public ScreeningRequest? ScreeningRequest { get; private set; }
    public int Rank { get; private set; }
    public int MedicineId { get; private set; }
    public Medicine? Medicine { get; private set; }
    public SimilaritySignals Signals { get; private set; } = null!;
    public List<string> Reasons { get; private set; } = [];
}
