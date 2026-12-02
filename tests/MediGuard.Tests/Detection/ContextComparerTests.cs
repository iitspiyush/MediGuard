using MediGuard.Detection;

namespace MediGuard.Tests.Detection;

public class ContextComparerTests
{
    [Fact]
    public void Same_ingredients_ignoring_case_and_spacing_give_full_overlap()
    {
        var result = ContextComparer.Compare(
            new MedicineProfile("Dolo", ["Paracetamol"]),
            new MedicineProfile("Calpol", ["  paracetamol "]));

        Assert.Equal(1.0, result.IngredientOverlap);
        Assert.Equal(["PARACETAMOL"], result.SharedIngredients);
    }

    [Fact]
    public void Partial_overlap_is_the_share_of_all_distinct_ingredients()
    {
        var result = ContextComparer.Compare(
            new MedicineProfile("Pan", ["Pantoprazole"]),
            new MedicineProfile("Pan-D", ["Pantoprazole", "Domperidone"]));

        Assert.Equal(0.5, result.IngredientOverlap);
        Assert.Empty(result.FirstOnlyIngredients);
        Assert.Equal(["DOMPERIDONE"], result.SecondOnlyIngredients);
    }

    [Fact]
    public void Different_ingredients_give_zero_overlap()
    {
        var result = ContextComparer.Compare(
            new MedicineProfile("Losar", ["Losartan"]),
            new MedicineProfile("Lasix", ["Furosemide"]));

        Assert.Equal(0.0, result.IngredientOverlap);
        Assert.Empty(result.SharedIngredients);
    }

    [Fact]
    public void Missing_information_is_reported_as_unknown_not_as_different()
    {
        var result = ContextComparer.Compare(
            new MedicineProfile("Dolo", ["Paracetamol"], "Tablet", "650 mg"),
            new MedicineProfile("Dolo", []));

        Assert.Null(result.IngredientOverlap);
        Assert.Null(result.SameDosageForm);
        Assert.Null(result.SameStrength);
    }

    [Theory]
    [InlineData("Tab", "Tablet", true)]
    [InlineData("tab.", "TABLETS", true)]
    [InlineData("Syp", "Syrup", true)]
    [InlineData("Tablet", "Injection", false)]
    [InlineData("Transdermal patch", "transdermal patch", true)]
    public void Dosage_form_abbreviations_are_recognised(string first, string second, bool expected)
    {
        var result = ContextComparer.Compare(
            new MedicineProfile("A", [], first),
            new MedicineProfile("B", [], second));

        Assert.Equal(expected, result.SameDosageForm);
    }

    [Theory]
    [InlineData("650 mg", "650MG", true)]
    [InlineData("500 mg", "650 mg", false)]
    [InlineData("1 g", "1000 mg", true)]
    [InlineData("0.5 g", "500mg", true)]
    [InlineData("500 mcg", "0.5 mg", true)]
    [InlineData("500 mg + 125 mg", "0.5 g + 125 mg", true)]
    [InlineData("5 mg/5 ml", "5mg/5ml", true)]
    [InlineData("1 g", "1 ml", false)]
    public void Strength_comparison_ignores_spacing_case_and_mass_units(string first, string second, bool expected)
    {
        var result = ContextComparer.Compare(
            new MedicineProfile("A", [], Strength: first),
            new MedicineProfile("B", [], Strength: second));

        Assert.Equal(expected, result.SameStrength);
    }
}
