#:project ../src/MediGuard.Detection/MediGuard.Detection.csproj
// Reproducible evaluation of MediGuard's LASA detection against published pairs.
// Run from the repository root:  dotnet run benchmarks/evaluate.cs
//
// Labels: the 38 pairs in benchmarks/naik-2009-lasa-pairs.csv are positives. Every other
// pair among the same 75 names is treated as a negative. Those pairs were not reported as
// confusable, which is not proof that they are safe, so precision here is a lower bound.
using System.Diagnostics;
using System.Globalization;
using MediGuard.Detection;

var root = Path.GetDirectoryName(Path.GetFullPath("benchmarks/evaluate.cs"))!;
var pairs = File.ReadAllLines(Path.Combine(root, "naik-2009-lasa-pairs.csv")).Skip(1)
    .Select(ParseCsv)
    .Select(f => (A: new MedicineProfile(f[0], Split(f[1])), B: new MedicineProfile(f[2], Split(f[3]))))
    .ToList();

var names = pairs.SelectMany(p => new[] { p.A, p.B })
    .GroupBy(p => p.Name.ToUpperInvariant()).Select(g => g.First()).ToList();
var positives = pairs.Select(p => Key(p.A.Name, p.B.Name)).ToHashSet();

var allPairs = new List<(string Key, NameComparison C)>();
for (var i = 0; i < names.Count; i++)
    for (var j = i + 1; j < names.Count; j++)
        allPairs.Add((Key(names[i].Name, names[j].Name), NameComparer.Compare(names[i].Name, names[j].Name)));

Console.WriteLine($"Names: {names.Count}, candidate pairs: {allPairs.Count}, labelled positives: {positives.Count}\n");

static double Ortho(NameComparison c) => (c.LevenshteinSimilarity + c.JaroWinklerSimilarity + c.BigramSimilarity) / 3;
var variants = new (string Name, Func<NameComparison, double> Score)[]
{
    ("max(orthographic, phonetic)  [current]", c => Math.Max(Ortho(c), c.PhoneticSimilarity ?? 0)),
    ("orthographic mean only", Ortho),
    ("phonetic only", c => c.PhoneticSimilarity ?? 0),
    ("Levenshtein only", c => c.LevenshteinSimilarity),
    ("Jaro-Winkler only", c => c.JaroWinklerSimilarity),
    ("bigram Dice only", c => c.BigramSimilarity),
    ("mean of all four", c => (c.LevenshteinSimilarity + c.JaroWinklerSimilarity + c.BigramSimilarity + (c.PhoneticSimilarity ?? 0)) / 4),
    ("max(Jaro-Winkler, phonetic)", c => Math.Max(c.JaroWinklerSimilarity, c.PhoneticSimilarity ?? 0)),
    ("mean(JW, phonetic)", c => (c.JaroWinklerSimilarity + (c.PhoneticSimilarity ?? 0)) / 2),
};

Console.WriteLine("Variant                                  AvgPrec  bestF1 @thr    P     R    | at 0.65: P     R     F1   flagged | at 0.60: P     R     F1   flagged");
foreach (var (name, score) in variants)
{
    var scored = allPairs.Select(p => (p.Key, S: score(p.C))).OrderByDescending(p => p.S).ToList();
    var (best, bestT, bestP, bestR) = (0.0, 0.0, 0.0, 0.0);
    foreach (var t in Enumerable.Range(40, 56).Select(x => x / 100.0))
    {
        var (p, r, f) = Prf(scored, t);
        if (f > best) (best, bestT, bestP, bestR) = (f, t, p, r);
    }
    var (p65, r65, f65) = Prf(scored, 0.65);
    var (p60, r60, f60) = Prf(scored, 0.60);
    Console.WriteLine($"{name,-40} {AveragePrecision(scored),6:F3}  {best,6:F3} {bestT,4:F2} {bestP,5:F2} {bestR,5:F2}   |        {p65,5:F2} {r65,5:F2} {f65,5:F2} {scored.Count(s => s.S >= 0.65),5}   |        {p60,5:F2} {r60,5:F2} {f60,5:F2} {scored.Count(s => s.S >= 0.60),5}");
}

// Screening view: each name of a pair is screened against all other benchmark names plus
// the demo reference catalogue as distractors; where does its partner rank?
var reference = File.ReadAllLines(Path.Combine(root, "..", "src", "MediGuard.Web", "SeedData", "reference-catalogue.csv")).Skip(1)
    .Select(ParseCsv).Select(f => new MedicineProfile(f[0], Split(f[1]))).ToList();
var catalogue = names.Concat(reference).Select((p, i) => new CatalogueEntry(i, p)).ToList();
var detector = new LasaDetector(new DetectionOptions { ScreeningMinimumScore = 0, MaxScreeningResults = catalogue.Count });
var ranks = new List<int>();
foreach (var (a, b) in pairs)
{
    foreach (var (query, partner) in new[] { (a, b), (b, a) })
    {
        var others = catalogue.Where(e => !e.Profile.Name.Equals(query.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        var results = detector.Screen(query, others);
        var rank = results.ToList().FindIndex(r => others.First(o => o.MedicineId == r.MedicineId).Profile.Name.Equals(partner.Name, StringComparison.OrdinalIgnoreCase)) + 1;
        ranks.Add(rank);
    }
}
Console.WriteLine($"\nScreening ({ranks.Count} queries against {catalogue.Count - 1} names, current score):");
foreach (var k in new[] { 1, 3, 5, 10, 20 })
    Console.WriteLine($"  Recall@{k,-2} {ranks.Count(r => r > 0 && r <= k) / (double)ranks.Count:F3}");
Console.WriteLine($"  Mean reciprocal rank {ranks.Average(r => r > 0 ? 1.0 / r : 0):F3}");

// Candidate retrieval: which positives does blocking let through at all (threshold 0)?
var blocked = new LasaDetector(new DetectionOptions { ReviewMinimumScore = 0 })
    .FindPairs(names.Select((p, i) => new CatalogueEntry(i, p)).ToList())
    .Select(p => Key(names[p.FirstMedicineId].Name, names[p.SecondMedicineId].Name)).ToHashSet();
var retrieved = positives.Count(blocked.Contains);
Console.WriteLine($"\nCandidate blocking: {blocked.Count} of {allPairs.Count} pairs compared; positives retrieved {retrieved}/{positives.Count}");
foreach (var missed in positives.Where(p => !blocked.Contains(p)))
    Console.WriteLine($"  not retrieved: {missed}");

// Misses and the strongest negatives at the current threshold, for inspection.
var current = allPairs.Select(p => (p.Key, S: variants[0].Score(p.C))).ToList();
Console.WriteLine("\nPositives below the 0.65 review cut-off (current score):");
foreach (var (key, s) in current.Where(p => positives.Contains(p.Key) && p.S < 0.65).OrderByDescending(p => p.S))
    Console.WriteLine($"  {s:F2}  {key}");
Console.WriteLine("Top unlabelled pairs (current score):");
foreach (var (key, s) in current.Where(p => !positives.Contains(p.Key)).OrderByDescending(p => p.S).Take(12))
    Console.WriteLine($"  {s:F2}  {key}");

// Runtime on a synthetic catalogue of pronounceable names.
var rnd = new Random(7);
string[] syllables = ["ra", "lo", "zi", "ta", "me", "no", "ce", "pa", "dol", "vin", "sar", "tel", "mox", "cin", "fen", "lex", "pril", "zol", "nac", "dex"];
string Synth() => string.Concat(Enumerable.Range(0, rnd.Next(2, 4)).Select(_ => syllables[rnd.Next(syllables.Length)]));
var timing = new LasaDetector(new DetectionOptions());
Console.WriteLine($"\nRuntime (synthetic names, default cut-offs, {Environment.ProcessorCount} cores):");
foreach (var size in new[] { 1000, 2500, 5000 })
{
    var cat = Enumerable.Range(0, size).Select(i => new CatalogueEntry(i, new MedicineProfile(Synth() + i, ["X"]))).ToList();
    var sw = Stopwatch.StartNew();
    var found = timing.FindPairs(cat);
    var review = sw.ElapsedMilliseconds;
    sw.Restart();
    for (var q = 0; q < 20; q++) timing.Screen(new MedicineProfile(Synth(), []), cat);
    Console.WriteLine($"  {size,5} medicines: catalogue review {review,6} ms ({found.Count} pairs), screening one name {sw.ElapsedMilliseconds / 20.0:F1} ms");
}

(double P, double R, double F) Prf(List<(string Key, double S)> scored, double threshold)
{
    var flagged = scored.Where(s => s.S >= threshold).ToList();
    var tp = flagged.Count(s => positives.Contains(s.Key));
    var p = flagged.Count == 0 ? 0 : tp / (double)flagged.Count;
    var r = tp / (double)positives.Count;
    return (p, r, p + r == 0 ? 0 : 2 * p * r / (p + r));
}

double AveragePrecision(List<(string Key, double S)> ranked)
{
    double hits = 0, sum = 0;
    for (var i = 0; i < ranked.Count; i++)
        if (positives.Contains(ranked[i].Key)) { hits++; sum += hits / (i + 1); }
    return sum / positives.Count;
}

static string Key(string a, string b) =>
    string.Compare(a, b, StringComparison.OrdinalIgnoreCase) < 0 ? $"{a.ToUpperInvariant()} / {b.ToUpperInvariant()}" : $"{b.ToUpperInvariant()} / {a.ToUpperInvariant()}";

static string[] Split(string s) => s.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

static string[] ParseCsv(string line)
{
    var fields = new List<string>(); var cur = new System.Text.StringBuilder(); var q = false;
    foreach (var c in line)
    {
        if (c == '"') q = !q;
        else if (c == ',' && !q) { fields.Add(cur.ToString()); cur.Clear(); }
        else cur.Append(c);
    }
    fields.Add(cur.ToString());
    while (fields.Count < 4) fields.Add("");
    return fields.ToArray();
}
