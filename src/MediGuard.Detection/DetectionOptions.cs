namespace MediGuard.Detection;

/// <summary>
/// Cut-offs chosen on the published-pair benchmark (docs/detection-evaluation.md) to
/// favour recall: a missed confusable name costs more than one extra item to review.
/// They are review-workload settings, not clinically validated thresholds.
/// </summary>
public sealed class DetectionOptions
{
    public const string SectionName = "Detection";

    /// <summary>Score at or above which a reference name is listed in a screening report.</summary>
    public double ScreeningMinimumScore { get; set; } = 0.60;

    /// <summary>Score at or above which two catalogue medicines are flagged for review.</summary>
    public double ReviewMinimumScore { get; set; } = 0.65;

    /// <summary>Upper limit on matches returned when screening a single name.</summary>
    public int MaxScreeningResults { get; set; } = 20;
}
