using MediGuard.Application;
using MediGuard.Application.Catalogue;
using MediGuard.Application.Reviews;
using MediGuard.Domain;
using MediGuard.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Tests.Application;

/// <summary>Constraints, concurrency and withdrawal: data stays consistent when requests overlap or fail.</summary>
public class DataIntegrityTests : IDisposable
{
    private readonly ServiceHarness _harness = new();
    private readonly CancellationToken _ct = TestContext.Current.CancellationToken;

    public DataIntegrityTests()
    {
        _harness.ImportAsync(_harness.City,
            "BrandName,Ingredients,DosageForm\n" +
            "Taxim 1g,Cefotaxime 1 g,Injection\n" +
            "Taxim-O 200,Cefixime 200 mg,Tablet\n" +
            "Amlong 5,Amlodipine 5 mg,Tablet\n").GetAwaiter().GetResult();
    }

    private async Task<PairDetails> FlaggedPairAsync()
    {
        var reviews = _harness.Reviews(_harness.City);
        var reviewId = await _harness.RunReviewAsync(_harness.City);
        var summary = Assert.Single((await reviews.GetAsync(reviewId, null, _ct))!.Pairs.Items);
        return (await _harness.Reviews(_harness.City).GetPairAsync(summary.Id, _ct))!;
    }

    [Fact]
    public async Task A_decision_made_from_an_outdated_view_is_refused_and_nothing_changes()
    {
        var pair = await FlaggedPairAsync();

        await _harness.Reviews(_harness.City).RecordDecisionAsync(
            pair.Id, new DecisionInput(PairStatus.Confirmed, null, null, pair.Version), _ct);

        // A second reviewer still looking at the original version.
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => _harness.Reviews(_harness.City).RecordDecisionAsync(
            pair.Id, new DecisionInput(PairStatus.Dismissed, "Not stocked together", null, pair.Version), _ct));

        var current = (await _harness.Reviews(_harness.City).GetPairAsync(pair.Id, _ct))!;
        Assert.Equal(PairStatus.Confirmed, current.Status);
        Assert.Single(current.Decisions);
        Assert.NotEqual(pair.Version, current.Version);
    }

    [Fact]
    public async Task Two_decisions_saved_at_the_same_moment_cannot_both_win()
    {
        var pair = await FlaggedPairAsync();

        // Both requests load the pair before either saves.
        await using var first = _harness.Context(_harness.City);
        await using var second = _harness.Context(_harness.City);
        var firstPair = await first.LasaPairs.SingleAsync(p => p.Id == pair.Id, _ct);
        var secondPair = await second.LasaPairs.SingleAsync(p => p.Id == pair.Id, _ct);

        firstPair.RecordDecision("city", PairStatus.Confirmed, null, null);
        await first.SaveChangesAsync(_ct);

        secondPair.RecordDecision("city", PairStatus.Dismissed, "Late reviewer", null);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(_ct));
    }

    [Fact]
    public async Task The_database_rejects_a_duplicate_catalogue_entry_even_without_the_application_check()
    {
        await using var context = _harness.Context(_harness.City);
        context.Medicines.Add(new Medicine("Amlong 5", "Tablet", null, _harness.City.OrganisationId));

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(_ct));
        Assert.True(context.IsUniqueConstraintViolation(error));
    }

    [Fact]
    public async Task Adding_a_withdrawn_product_again_points_to_restoring_it()
    {
        var id = await MedicineIdAsync("Amlong 5");
        Assert.True(await _harness.Catalogue(_harness.City).SetWithdrawnAsync(id, true, _ct));

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => _harness.Catalogue(_harness.City).AddMedicineAsync(
            new NewMedicine("Amlong 5", "Tablet", null, [new Composition.Line("Amlodipine", "5 mg")]), _ct));
        Assert.Contains("restore it instead", error.Message);
    }

    [Fact]
    public async Task Withdrawn_medicines_are_left_out_of_new_reviews_but_keep_their_history()
    {
        var pair = await FlaggedPairAsync();
        var taxim = await MedicineIdAsync("Taxim 1g");

        Assert.True(await _harness.Catalogue(_harness.City).SetWithdrawnAsync(taxim, true, _ct));

        var reviews = _harness.Reviews(_harness.City);
        var secondReview = await reviews.GetAsync(await _harness.RunReviewAsync(_harness.City), null, _ct);
        Assert.Empty(secondReview!.Pairs.Items);
        Assert.Equal(2, secondReview.Summary.MedicineCount);

        // The earlier pair still resolves and shows the withdrawn medicine.
        Assert.Equal("Taxim 1g", (await _harness.Reviews(_harness.City).GetPairAsync(pair.Id, _ct))!.First.BrandName);

        var details = await _harness.Catalogue(_harness.City).GetAsync(taxim, _ct);
        Assert.NotNull(details!.WithdrawnAt);

        Assert.True(await _harness.Catalogue(_harness.City).SetWithdrawnAsync(taxim, false, _ct));
        Assert.Null((await _harness.Catalogue(_harness.City).GetAsync(taxim, _ct))!.WithdrawnAt);

        await using var context = _harness.Context(_harness.Admin);
        var actions = await context.AuditEntries.Where(a => a.EntityId == taxim.ToString()).Select(a => a.Action).ToListAsync(_ct);
        Assert.Contains("Medicine.Withdrawn", actions);
        Assert.Contains("Medicine.Restored", actions);
    }

    [Fact]
    public async Task Only_the_owning_catalogue_can_withdraw_a_medicine()
    {
        var id = await MedicineIdAsync("Amlong 5");

        Assert.False(await _harness.Catalogue(_harness.District).SetWithdrawnAsync(id, true, _ct));
        Assert.False(await _harness.Catalogue(_harness.Admin).SetWithdrawnAsync(id, true, _ct));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _harness.Catalogue(_harness.Acme).SetWithdrawnAsync(id, true, _ct));

        Assert.Null((await _harness.Catalogue(_harness.City).GetAsync(id, _ct))!.WithdrawnAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Name,Composition\nDolo,Paracetamol\n")]
    public async Task An_unreadable_file_is_rejected_without_recording_an_import(string csv)
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _harness.ImportAsync(_harness.City, csv));

        Assert.Single(await _harness.Catalogue(_harness.City).ListImportsAsync(_ct));
    }

    [Fact]
    public async Task A_file_whose_rows_are_all_invalid_is_still_recorded_with_its_problems()
    {
        var summary = await _harness.ImportAsync(_harness.City, "BrandName,Ingredients,DosageForm\n,Paracetamol,Tablet\nAmlong 5,Amlodipine,Tablet\n");

        Assert.Equal((0, 2), (summary.ImportedCount, summary.RejectedCount));
        Assert.Equal(2, (await _harness.Catalogue(_harness.City).ListImportsAsync(_ct)).Count);
    }

    private async Task<int> MedicineIdAsync(string brandName)
    {
        await using var context = _harness.Context(_harness.City);
        return await context.Medicines.Where(m => m.BrandName == brandName).Select(m => m.Id).SingleAsync(_ct);
    }

    public void Dispose() => _harness.Dispose();
}
