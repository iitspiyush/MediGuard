using MediGuard.Application;
using MediGuard.Application.Catalogue;

namespace MediGuard.Tests.Application;

public class CatalogueCsvParserTests
{
    private static Task<CatalogueParseResult> Parse(string csv) =>
        CatalogueCsvParser.ParseAsync(new StringReader(csv), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Reads_rows_with_quoted_fields_and_any_column_order()
    {
        var result = await Parse(
            "Manufacturer,DosageForm,BrandName,Ingredients\n" +
            "\"Micro Labs, Ltd\",Tablet,Dolo 650,Paracetamol 650 mg\n" +
            "GSK,Tablet,Augmentin 625 Duo,\"Amoxicillin 500 mg + Clavulanic Acid 125 mg\"\n");

        Assert.Empty(result.Problems);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("Micro Labs, Ltd", result.Rows[0].Manufacturer);
        Assert.Equal(3, result.Rows[1].LineNumber);
        Assert.Equal(
            [new("Amoxicillin", "500 mg"), new("Clavulanic Acid", "125 mg")],
            result.Rows[1].Ingredients);
    }

    [Theory]
    [InlineData("Paracetamol", "Paracetamol", null)]
    [InlineData("Vitamin D3 60000 IU", "Vitamin D3", "60000 IU")]
    [InlineData("Paracetamol 125mg/5ml", "Paracetamol", "125mg/5ml")]
    [InlineData("Povidone Iodine 5% w/v", "Povidone Iodine", "5% w/v")]
    public void Splits_an_ingredient_from_its_strength(string text, string name, string? strength)
    {
        Assert.Equal(new Composition.Line(name, strength), Assert.Single(CatalogueCsvParser.ParseIngredients(text)));
    }

    [Fact]
    public async Task Reports_bad_rows_with_line_numbers_and_keeps_the_good_ones()
    {
        var result = await Parse(
            "BrandName,Ingredients\n" +
            ",Paracetamol\n" +
            "Calpol,\n" +
            "\"Broken,Paracetamol\n" +
            "Pan-D,Pantoprazole 40 mg; Domperidone 30 mg\n" +
            "Twice,Paracetamol + paracetamol\n");

        Assert.Equal("Pan-D", Assert.Single(result.Rows).BrandName);
        Assert.Equal(
            ["Line 2: BrandName is empty.",
             "Line 3: Calpol has no ingredients.",
             "Line 4: unterminated quoted field (values cannot span lines).",
             "Line 6: Twice lists the same ingredient twice."],
            result.Problems);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Name,Composition\nDolo,Paracetamol")]
    public async Task Rejects_files_without_the_required_header(string csv)
    {
        var result = await Parse(csv);

        Assert.Empty(result.Rows);
        Assert.Single(result.Problems);
    }
}
