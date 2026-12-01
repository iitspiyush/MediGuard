namespace MediGuard.Domain;

/// <summary>One run of LASA detection over a hospital's catalogue.</summary>
public class CatalogueReview
{
    private readonly List<LasaPair> _pairs = [];

    private CatalogueReview() { }

    public CatalogueReview(int organisationId, string startedByUserId, int medicineCount, double minimumScore)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(medicineCount);

        OrganisationId = organisationId;
        StartedByUserId = Guard.Required(startedByUserId, 450, nameof(startedByUserId));
        MedicineCount = medicineCount;
        MinimumScore = minimumScore;
        StartedAt = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public int OrganisationId { get; private set; }
    public string StartedByUserId { get; private set; } = "";
    public DateTime StartedAt { get; private set; }
    public int MedicineCount { get; private set; }

    /// <summary>The ranking cut-off in force for this run, kept so results stay interpretable later.</summary>
    public double MinimumScore { get; private set; }

    public IReadOnlyCollection<LasaPair> Pairs => _pairs;

    public LasaPair AddPair(int firstMedicineId, int secondMedicineId, SimilaritySignals signals, IEnumerable<string> reasons)
    {
        var pair = new LasaPair(OrganisationId, firstMedicineId, secondMedicineId, signals, reasons);
        _pairs.Add(pair);
        return pair;
    }
}
