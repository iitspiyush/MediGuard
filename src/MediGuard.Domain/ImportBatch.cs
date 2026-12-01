namespace MediGuard.Domain;

/// <summary>
/// Provenance for medicines loaded from a file: where the data came from, who loaded
/// it and what was rejected, so every catalogue entry can be traced to its source.
/// </summary>
public class ImportBatch
{
    public const int SourceNameMaxLength = 200;
    public const int FileNameMaxLength = 260;

    private ImportBatch() { }

    public ImportBatch(string sourceName, string fileName, int? organisationId, string importedByUserId)
    {
        SourceName = Guard.Required(sourceName, SourceNameMaxLength, nameof(sourceName));
        FileName = Guard.Required(fileName, FileNameMaxLength, nameof(fileName));
        OrganisationId = organisationId;
        ImportedByUserId = Guard.Required(importedByUserId, 450, nameof(importedByUserId));
        ImportedAt = DateTime.UtcNow;
    }

    public int Id { get; private set; }
    public string SourceName { get; private set; } = "";
    public string FileName { get; private set; } = "";
    public int? OrganisationId { get; private set; }
    public string ImportedByUserId { get; private set; } = "";
    public DateTime ImportedAt { get; private set; }
    public int ImportedCount { get; private set; }
    public int RejectedCount { get; private set; }
    public List<string> Problems { get; private set; } = [];

    public void RecordOutcome(int importedCount, IReadOnlyCollection<string> problems, int rejectedCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(importedCount);
        ArgumentOutOfRangeException.ThrowIfNegative(rejectedCount);

        ImportedCount = importedCount;
        RejectedCount = rejectedCount;
        Problems = [.. problems];
    }
}
