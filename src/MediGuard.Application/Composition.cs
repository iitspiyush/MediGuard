using MediGuard.Domain;

namespace MediGuard.Application;

public static class Composition
{
    public sealed record Line(string Name, string? Strength);

    public static string Describe(IEnumerable<Line> lines) =>
        string.Join(" + ", Ordered(lines).Select(l => l.Strength is null ? l.Name : $"{l.Name} {l.Strength}"));

    public static string? Strength(IEnumerable<Line> lines)
    {
        var strengths = Ordered(lines).Where(l => l.Strength is not null).Select(l => l.Strength).ToList();
        return strengths.Count > 0 ? string.Join(" + ", strengths) : null;
    }

    private static IEnumerable<Line> Ordered(IEnumerable<Line> lines) =>
        lines.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase);
}
