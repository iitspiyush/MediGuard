using MediGuard.Domain;
using MediGuard.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace MediGuard.Tests.Domain;

public class PersistenceTests
{
    private static readonly SimilaritySignals Signals = new(0.9, 0.85, null, 0.8, 0.9, 0.85, 2, "LOSAR", "LOSAKAR", null, true, false);

    [Fact]
    public async Task Medicines_screenings_and_reviews_round_trip_through_the_database()
    {
        var ct = TestContext.Current.CancellationToken;
        using var database = new TestDatabase();
        int pharmaId, hospitalId;

        await using (var setup = database.CreateContext(new TestUser()))
        {
            var pharma = new Organisation("Acme Pharma", OrganisationType.PharmaceuticalCompany);
            var hospital = new Organisation("City Hospital", OrganisationType.Hospital);
            setup.Organisations.AddRange(pharma, hospital);
            await setup.SaveChangesAsync(ct);
            (pharmaId, hospitalId) = (pharma.Id, hospital.Id);
        }

        await using (var context = database.CreateContext(new TestUser(organisationId: hospitalId)))
        {
            var losartan = new Ingredient("Losartan");
            var losar = new Medicine("Losar 50", "Tablet", null, hospitalId);
            losar.AddIngredient(losartan, "50 mg");
            var losacar = new Medicine("Losacar 50", "Tablet", null, hospitalId);
            losacar.AddIngredient(losartan, "50 mg");
            context.Medicines.AddRange(losar, losacar);
            await context.SaveChangesAsync(ct);

            var review = new CatalogueReview(hospitalId, "user-1", 0.7);
            review.Start();
            review.AddPair(losar.Id, losacar.Id, Signals, ["Both names begin with \"LOSA\"."])
                .RecordDecision("user-1", PairStatus.Confirmed, null, "Tall Man lettering");
            context.CatalogueReviews.Add(review);
            await context.SaveChangesAsync(ct);
        }

        await using (var context = database.CreateContext(new TestUser(organisationId: hospitalId)))
        {
            var pair = await context.LasaPairs
                .Include(p => p.Decisions)
                .Include(p => p.FirstMedicine).ThenInclude(m => m!.Ingredients).ThenInclude(i => i.Ingredient)
                .SingleAsync(ct);

            Assert.Equal(Signals, pair.Signals);
            Assert.Equal(["Both names begin with \"LOSA\"."], pair.Reasons);
            Assert.Equal(PairStatus.Confirmed, pair.Status);
            Assert.Equal("Tall Man lettering", Assert.Single(pair.Decisions).Mitigation);
            Assert.Equal("50 mg", Assert.Single(pair.FirstMedicine!.Ingredients).Strength);
        }

        // Another organisation sees none of the hospital's private data.
        await using (var other = database.CreateContext(new TestUser(organisationId: pharmaId)))
        {
            Assert.Empty(await other.Medicines.ToListAsync(ct));
            Assert.Empty(await other.CatalogueReviews.ToListAsync(ct));
            Assert.Empty(await other.LasaPairs.ToListAsync(ct));
        }
    }
}
