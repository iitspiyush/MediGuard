using MediGuard.Domain;

namespace MediGuard.Application;

/// <summary>Formats a medicine's ingredient lines consistently for screens, reports and detection.</summary>
public static class Composition
{
    public sealed record Line(string Name, string? Strength);

    /// <summary>"Amoxicillin 500 mg + Clavulanic Acid 125 mg"</summary>
    public static string Describe(IEnumerable<Line> lines) =>
        string.Join(" + ", Ordered(lines).Select(l => l.Strength is null ? l.Name : $"{l.Name} {l.Strength}"));

    /// <summary>"500 mg + 125 mg", or null when no strengths are recorded.</summary>
    public static string? Strength(IEnumerable<Line> lines)
    {
        var strengths = Ordered(lines).Where(l => l.Strength is not null).Select(l => l.Strength).ToList();
        return strengths.Count > 0 ? string.Join(" + ", strengths) : null;
    }

    private static IEnumerable<Line> Ordered(IEnumerable<Line> lines) =>
        lines.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase);
}
