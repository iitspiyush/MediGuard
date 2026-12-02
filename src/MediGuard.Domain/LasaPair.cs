namespace MediGuard.Domain;

public enum PairStatus
{
    Pending = 0,
    Confirmed = 1,
    Dismissed = 2,
    NeedsDiscussion = 3
}

/// <summary>
/// Two medicines in a hospital catalogue flagged as potentially confusable, awaiting
/// or carrying a human reviewer's decision.
/// </summary>
public class LasaPair
{
    private readonly List<ReviewDecision> _decisions = [];

    private LasaPair() { }

    internal LasaPair(int organisationId, int firstMedicineId, int secondMedicineId, SimilaritySignals signals, IEnumerable<string> reasons)
    {
        if (firstMedicineId == secondMedicineId)
            throw new ArgumentException("A pair needs two different medicines.", nameof(secondMedicineId));

        OrganisationId = organisationId;
        FirstMedicineId = firstMedicineId;
        SecondMedicineId = secondMedicineId;
        Signals = signals ?? throw new ArgumentNullException(nameof(signals));
        Reasons = [.. reasons];
        Status = PairStatus.Pending;
    }

    public int Id { get; private set; }
    public int OrganisationId { get; private set; }
    public int CatalogueReviewId { get; private set; }
    public int FirstMedicineId { get; private set; }
    public Medicine? FirstMedicine { get; private set; }
    public int SecondMedicineId { get; private set; }
    public Medicine? SecondMedicine { get; private set; }
    public SimilaritySignals Signals { get; private set; } = null!;
    public List<string> Reasons { get; private set; } = [];
    public PairStatus Status { get; private set; }

    /// <summary>
    /// Changes with every decision. A decision made from an outdated view of the pair is
    /// refused, so two reviewers cannot silently overwrite each other.
    /// </summary>
    public Guid Version { get; private set; } = Guid.NewGuid();

    public IReadOnlyCollection<ReviewDecision> Decisions => _decisions;

    public ReviewDecision RecordDecision(string reviewerUserId, PairStatus outcome, string? comment, string? mitigation)
    {
        if (outcome == PairStatus.Pending)
            throw new ArgumentException("A decision must confirm, dismiss or escalate the pair.", nameof(outcome));

        // Dismissing a flagged pair removes it from attention, so the reason must be on record.
        if (outcome == PairStatus.Dismissed && string.IsNullOrWhiteSpace(comment))
            throw new ArgumentException("A comment is required when dismissing a pair.", nameof(comment));

        var decision = new ReviewDecision(reviewerUserId, outcome, comment, mitigation);
        _decisions.Add(decision);
        Status = outcome;
        Version = Guid.NewGuid();
        return decision;
    }
}

public class ReviewDecision
{
    public const int CommentMaxLength = 2000;
    public const int MitigationMaxLength = 500;

    private ReviewDecision() { }

    internal ReviewDecision(string reviewerUserId, PairStatus outcome, string? comment, string? mitigation)
    {
        ReviewerUserId = Guard.Required(reviewerUserId, 450, nameof(reviewerUserId));
        Outcome = outcome;
        Comment = Guard.Optional(comment, CommentMaxLength, nameof(comment));
        Mitigation = Guard.Optional(mitigation, MitigationMaxLength, nameof(mitigation));
        DecidedAt = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public int LasaPairId { get; private set; }
    public LasaPair? Pair { get; private set; }
    public string ReviewerUserId { get; private set; } = "";
    public PairStatus Outcome { get; private set; }
    public string? Comment { get; private set; }
    public string? Mitigation { get; private set; }
    public DateTime DecidedAt { get; private set; }
}
