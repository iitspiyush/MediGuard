using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediGuard.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261204083156_NrcesReferenceSource : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Medicines_OrganisationId_BrandName_DosageForm",
            table: "Medicines");

        migrationBuilder.AddColumn<string>(
            name: "SourceCode",
            table: "Medicines",
            type: "nvarchar(32)",
            maxLength: 32,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceDescription",
            table: "Medicines",
            type: "nvarchar(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Medicines_OrganisationId_BrandName_DosageForm",
            table: "Medicines",
            columns: new[] { "OrganisationId", "BrandName", "DosageForm" },
            unique: true,
            filter: "[SourceCode] IS NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Medicines_SourceCode",
            table: "Medicines",
            column: "SourceCode",
            unique: true,
            filter: "[SourceCode] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Medicines_OrganisationId_BrandName_DosageForm",
            table: "Medicines");

        migrationBuilder.DropIndex(
            name: "IX_Medicines_SourceCode",
            table: "Medicines");

        migrationBuilder.DropColumn(
            name: "SourceCode",
            table: "Medicines");

        migrationBuilder.DropColumn(
            name: "SourceDescription",
            table: "Medicines");

        migrationBuilder.CreateIndex(
            name: "IX_Medicines_OrganisationId_BrandName_DosageForm",
            table: "Medicines",
            columns: new[] { "OrganisationId", "BrandName", "DosageForm" },
            unique: true);
    }
}
