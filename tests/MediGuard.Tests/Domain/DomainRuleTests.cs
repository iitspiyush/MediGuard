using MediGuard.Domain;

namespace MediGuard.Tests.Domain;

public class DomainRuleTests
{
    private static readonly SimilaritySignals Signals = new(0.9, 0.85, 0.9, 0.8, 0.9, 0.85, 2, "LOSAR", "LOSAKAR", 1, true, true);

    private static CatalogueReview RunningReview()
    {
        var review = new CatalogueReview(1, "user-1", 0.65);
        review.Start();
        return review;
    }

    [Fact]
    public void A_review_moves_from_queued_to_running_to_completed_and_only_collects_pairs_while_running()
    {
        var review = new CatalogueReview(1, "user-1", 0.65);
        Assert.Equal(ReviewRunStatus.Queued, review.Status);
        Assert.Throws<InvalidOperationException>(() => review.AddPair(1, 2, Signals, []));
        Assert.Throws<InvalidOperationException>(() => review.Complete(2));

        var queuedVersion = review.Version;
        review.Start();
        Assert.Equal((ReviewRunStatus.Running, 1), (review.Status, review.Attempts));
        Assert.NotEqual(queuedVersion, review.Version);

        review.AddPair(1, 2, Signals, []);
        review.Complete(2);
        Assert.Equal((ReviewRunStatus.Completed, 2), (review.Status, review.MedicineCount));
        Assert.Throws<InvalidOperationException>(() => review.Start());
        Assert.Throws<InvalidOperationException>(() => review.Fail("late"));
    }

    [Fact]
    public void Dismissing_a_pair_requires_a_comment()
    {
        var pair = RunningReview().AddPair(1, 2, Signals, ["reason"]);

        Assert.Throws<ArgumentException>(() => pair.RecordDecision("user-1", PairStatus.Dismissed, "  ", null));
        Assert.Equal(PairStatus.Pending, pair.Status);

        pair.RecordDecision("user-1", PairStatus.Dismissed, "Stored in separate bays already", null);
        Assert.Equal(PairStatus.Dismissed, pair.Status);
    }

    [Fact]
    public void A_decision_cannot_set_a_pair_back_to_pending()
    {
        var pair = RunningReview().AddPair(1, 2, Signals, []);

        Assert.Throws<ArgumentException>(() => pair.RecordDecision("user-1", PairStatus.Pending, "comment", null));
    }

    [Fact]
    public void Every_decision_is_kept_and_the_latest_sets_the_status()
    {
        var pair = RunningReview().AddPair(1, 2, Signals, []);

        pair.RecordDecision("user-1", PairStatus.NeedsDiscussion, "Raise at P&T committee", null);
        pair.RecordDecision("user-2", PairStatus.Confirmed, null, "Tall Man lettering on shelf labels");

        Assert.Equal(2, pair.Decisions.Count);
        Assert.Equal(PairStatus.Confirmed, pair.Status);
    }

    [Fact]
    public void A_pair_needs_two_different_medicines()
    {
        Assert.Throws<ArgumentException>(() => RunningReview().AddPair(3, 3, Signals, []));
    }

    [Fact]
    public void Medicine_keeps_its_composition()
    {
        var medicine = new Medicine("Augmentin 625 Duo", "Tablet", "GSK", organisationId: null);
        medicine.AddIngredient(new Ingredient("Amoxicillin"), "500 mg");
        medicine.AddIngredient(new Ingredient("Clavulanic Acid"), " 125 mg ");

        Assert.Equal(["500 mg", "125 mg"], medicine.Ingredients.Select(i => i.Strength));
        Assert.True(medicine.IsReferenceMedicine);
    }

    [Fact]
    public void An_ingredient_cannot_be_added_twice()
    {
        var paracetamol = new Ingredient("Paracetamol");
        var medicine = new Medicine("Dolo 650", "Tablet", null, null);
        medicine.AddIngredient(paracetamol, "650 mg");

        Assert.Throws<InvalidOperationException>(() => medicine.AddIngredient(paracetamol, "500 mg"));
    }

    [Fact]
    public void Screening_results_can_only_be_recorded_once()
    {
        var request = new ScreeningRequest(1, "user-1", "Losarin", ["Valsartan", " valsartan ", ""], null, null, null, 0.6);
        request.RecordResults(100, [new ScreeningMatch(1, 5, Signals, ["reason"])]);

        Assert.Equal(["Valsartan"], request.ProposedIngredients);
        Assert.Throws<InvalidOperationException>(() => request.RecordResults(100, []));
    }

    [Fact]
    public void A_match_judged_not_a_concern_needs_a_reason_and_each_decision_changes_its_version()
    {
        var match = new ScreeningMatch(1, 5, Signals, ["reason"]);
        var original = match.Version;

        Assert.Throws<ArgumentException>(() => match.RecordDecision("user-1", MatchAssessment.NotAConcern, " "));
        Assert.Throws<ArgumentException>(() => match.RecordDecision("user-1", MatchAssessment.Pending, "x"));
        Assert.Equal((MatchAssessment.Pending, original), (match.Assessment, match.Version));

        match.RecordDecision("user-1", MatchAssessment.NotAConcern, "Different market and form");
        Assert.Equal(MatchAssessment.NotAConcern, match.Assessment);
        Assert.NotEqual(original, match.Version);
    }

    [Theory]
    [InlineData(0, 0, 0, ScreeningStatus.NoMatches)]
    [InlineData(3, 1, 1, ScreeningStatus.AwaitingReview)]
    [InlineData(3, 0, 1, ScreeningStatus.NeedsDiscussion)]
    [InlineData(3, 0, 0, ScreeningStatus.Reviewed)]
    public void Screening_status_follows_its_matches(int matches, int pending, int discussion, ScreeningStatus expected)
    {
        Assert.Equal(expected, ScreeningRequest.StatusOf(matches, pending, discussion));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Required_text_is_validated(string name)
    {
        Assert.Throws<ArgumentException>(() => new Medicine(name, null, null, null));
        Assert.Throws<ArgumentException>(() => new Organisation(name, OrganisationType.Hospital));
    }

    [Fact]
    public void Text_longer_than_the_column_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new Ingredient(new string('A', Ingredient.NameMaxLength + 1)));
    }
}
