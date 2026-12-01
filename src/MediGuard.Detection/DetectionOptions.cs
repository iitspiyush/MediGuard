namespace MediGuard.Detection;

public sealed class DetectionOptions
{
    public const string SectionName = "Detection";

    /// <summary>
    /// Ranking score at or above which a name is reported. A screening cut-off chosen
    /// for review workload, not a clinically validated threshold.
    /// </summary>
    public double MinimumScore { get; set; } = 0.70;

    /// <summary>Upper limit on matches returned when screening a single name.</summary>
    public int MaxScreeningResults { get; set; } = 20;
}
