using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediGuard.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202181546_CatalogueWithdrawalAndDecisionConcurrency : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Medicines_OrganisationId_BrandName",
            table: "Medicines");

        migrationBuilder.AddColumn<DateTime>(
            name: "WithdrawnAt",
            table: "Medicines",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "Version",
            table: "LasaPairs",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.CreateIndex(
            name: "IX_Medicines_OrganisationId_BrandName_DosageForm",
            table: "Medicines",
            columns: new[] { "OrganisationId", "BrandName", "DosageForm" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Medicines_OrganisationId_BrandName_DosageForm",
            table: "Medicines");

        migrationBuilder.DropColumn(
            name: "WithdrawnAt",
            table: "Medicines");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "LasaPairs");

        migrationBuilder.CreateIndex(
            name: "IX_Medicines_OrganisationId_BrandName",
            table: "Medicines",
            columns: new[] { "OrganisationId", "BrandName" });
    }
}
