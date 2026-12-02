namespace MediGuard.Domain;

/// <summary>The screening company's assessment of one listed match.</summary>
public enum MatchAssessment
{
    Pending = 0,

    /// <summary>The proposed name could be confused with this medicine.</summary>
    Concern = 1,

    /// <summary>Judged not a practical risk; a reason is required.</summary>
    NotAConcern = 2,

    NeedsDiscussion = 3
}

/// <summary>Where a screening stands in its review, derived from its matches' assessments.</summary>
public enum ScreeningStatus
{
    NoMatches,
    AwaitingReview,
    NeedsDiscussion,
    Reviewed
}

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
        string? notes,
        double minimumScore)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minimumScore);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minimumScore, 1.0);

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
        MinimumScore = minimumScore;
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

    /// <summary>The cut-off in force for this screening, kept so the report stays interpretable later.</summary>
    public double MinimumScore { get; private set; }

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

    public static ScreeningStatus StatusOf(int matchCount, int pendingCount, int needsDiscussionCount) =>
        matchCount == 0 ? ScreeningStatus.NoMatches
        : pendingCount > 0 ? ScreeningStatus.AwaitingReview
        : needsDiscussionCount > 0 ? ScreeningStatus.NeedsDiscussion
        : ScreeningStatus.Reviewed;
}

public class ScreeningMatch
{
    private readonly List<ScreeningDecision> _decisions = [];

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
    public MatchAssessment Assessment { get; private set; }

    /// <summary>Changes with every decision, so a decision made from an outdated view is refused.</summary>
    public Guid Version { get; private set; } = Guid.NewGuid();

    public IReadOnlyCollection<ScreeningDecision> Decisions => _decisions;

    public ScreeningDecision RecordDecision(string userId, MatchAssessment outcome, string? comment)
    {
        if (outcome == MatchAssessment.Pending || !Enum.IsDefined(outcome))
            throw new ArgumentException("A decision must assess the match.", nameof(outcome));

        // Setting a listed match aside must be justified on the record.
        if (outcome == MatchAssessment.NotAConcern && string.IsNullOrWhiteSpace(comment))
            throw new ArgumentException("A reason is required when a match is judged not a concern.", nameof(comment));

        var decision = new ScreeningDecision(userId, outcome, comment);
        _decisions.Add(decision);
        Assessment = outcome;
        Version = Guid.NewGuid();
        return decision;
    }
}

public class ScreeningDecision
{
    public const int CommentMaxLength = 2000;

    private ScreeningDecision() { }

    internal ScreeningDecision(string userId, MatchAssessment outcome, string? comment)
    {
        DecidedByUserId = Guard.Required(userId, 450, nameof(userId));
        Outcome = outcome;
        Comment = Guard.Optional(comment, CommentMaxLength, nameof(comment));
        DecidedAt = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public int ScreeningMatchId { get; private set; }
    public ScreeningMatch? Match { get; private set; }
    public string DecidedByUserId { get; private set; } = "";
    public MatchAssessment Outcome { get; private set; }
    public string? Comment { get; private set; }
    public DateTime DecidedAt { get; private set; }
}
