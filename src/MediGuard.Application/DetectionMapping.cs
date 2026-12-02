using MediGuard.Detection;
using MediGuard.Domain;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Application;

/// <summary>Translates between stored medicines and the detection engine's inputs and outputs.</summary>
internal static class DetectionMapping
{
    public static async Task<List<CatalogueEntry>> LoadCatalogueAsync(IQueryable<Medicine> medicines, CancellationToken cancellationToken)
    {
        var rows = await medicines
            .AsNoTracking()
            .Select(m => new
            {
                m.Id,
                m.BrandName,
                m.DosageForm,
                Lines = m.Ingredients.Select(i => new Composition.Line(i.Ingredient!.Name, i.Strength)).ToList()
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(m => new CatalogueEntry(m.Id, new MedicineProfile(
                m.BrandName,
                m.Lines.Select(l => l.Name).ToList(),
                m.DosageForm,
                Composition.Strength(m.Lines))))
            .ToList();
    }

    public static SimilaritySignals ToSignals(LasaMatch match) => new(
        match.Score,
        match.OrthographicScore,
        match.PhoneticScore,
        match.Name.LevenshteinSimilarity,
        match.Name.JaroWinklerSimilarity,
        match.Name.BigramSimilarity,
        match.Name.EditDistance,
        Truncate(match.Name.FirstPhoneticKey),
        Truncate(match.Name.SecondPhoneticKey),
        match.Context.IngredientOverlap,
        match.Basis.HasFlag(MatchBasis.LookAlike),
        match.Basis.HasFlag(MatchBasis.SoundAlike));

    // Sound keys are stored for display only; a very long name can produce a key longer than the column.
    private static string Truncate(string soundKey) =>
        soundKey.Length <= SimilaritySignals.SoundKeyMaxLength ? soundKey : soundKey[..SimilaritySignals.SoundKeyMaxLength];
}
