namespace MediGuard.Domain;

public enum ReviewRunStatus
{
    Queued = 0,
    Running = 1,
    Completed = 2,
    Failed = 3
}

/// <summary>
/// One run of LASA detection over a hospital's catalogue. Runs are queued when requested
/// and processed in the background, because large catalogues take longer than a web request.
/// </summary>
public class CatalogueReview
{
    public const int FailureReasonMaxLength = 500;

    private readonly List<LasaPair> _pairs = [];

    private CatalogueReview() { }

    public CatalogueReview(int organisationId, string requestedByUserId, double minimumScore)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minimumScore);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minimumScore, 1.0);

        OrganisationId = organisationId;
        RequestedByUserId = Guard.Required(requestedByUserId, 450, nameof(requestedByUserId));
        MinimumScore = minimumScore;
        RequestedAt = DateTime.UtcNow;
        Status = ReviewRunStatus.Queued;
    }

    public int Id { get; private set; }
    public int OrganisationId { get; private set; }
    public string RequestedByUserId { get; private set; } = "";
    public DateTime RequestedAt { get; private set; }
    public ReviewRunStatus Status { get; private set; }

    /// <summary>When processing last began; used to recover runs abandoned by a stopped process.</summary>
    public DateTime? StartedAt { get; private set; }

    public DateTime? CompletedAt { get; private set; }
    public int Attempts { get; private set; }
    public string? FailureReason { get; private set; }

    /// <summary>Medicines analysed; known once the run completes.</summary>
    public int MedicineCount { get; private set; }

    /// <summary>The ranking cut-off in force for this run, kept so results stay interpretable later.</summary>
    public double MinimumScore { get; private set; }

    /// <summary>Changes on every status transition, so two workers cannot claim the same run.</summary>
    public Guid Version { get; private set; } = Guid.NewGuid();

    public IReadOnlyCollection<LasaPair> Pairs => _pairs;

    public bool IsActive => Status is ReviewRunStatus.Queued or ReviewRunStatus.Running;

    public void Start()
    {
        RequireStatus(ReviewRunStatus.Queued);
        Status = ReviewRunStatus.Running;
        StartedAt = DateTime.UtcNow;
        Attempts++;
        Version = Guid.NewGuid();
    }

    public LasaPair AddPair(int firstMedicineId, int secondMedicineId, SimilaritySignals signals, IEnumerable<string> reasons)
    {
        RequireStatus(ReviewRunStatus.Running);
        var pair = new LasaPair(OrganisationId, firstMedicineId, secondMedicineId, signals, reasons);
        _pairs.Add(pair);
        return pair;
    }

    public void Complete(int medicineCount)
    {
        RequireStatus(ReviewRunStatus.Running);
        ArgumentOutOfRangeException.ThrowIfNegative(medicineCount);

        MedicineCount = medicineCount;
        Status = ReviewRunStatus.Completed;
        CompletedAt = DateTime.UtcNow;
        Version = Guid.NewGuid();
    }

    public void Fail(string reason)
    {
        if (!IsActive)
            throw new InvalidOperationException($"A {Status} review cannot fail.");

        Status = ReviewRunStatus.Failed;
        FailureReason = Guard.Required(reason, FailureReasonMaxLength, nameof(reason));
        CompletedAt = DateTime.UtcNow;
        Version = Guid.NewGuid();
    }

    /// <summary>Puts a run whose process stopped mid-way back in the queue.</summary>
    public void Requeue()
    {
        RequireStatus(ReviewRunStatus.Running);
        Status = ReviewRunStatus.Queued;
        StartedAt = null;
        Version = Guid.NewGuid();
    }

    private void RequireStatus(ReviewRunStatus expected)
    {
        if (Status != expected)
            throw new InvalidOperationException($"The review is {Status}, not {expected}.");
    }
}
