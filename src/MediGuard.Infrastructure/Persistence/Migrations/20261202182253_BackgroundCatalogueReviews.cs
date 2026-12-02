using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediGuard.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202182253_BackgroundCatalogueReviews : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CatalogueReviews_OrganisationId_StartedAt",
            table: "CatalogueReviews");

        migrationBuilder.RenameColumn(
            name: "StartedByUserId",
            table: "CatalogueReviews",
            newName: "RequestedByUserId");

        migrationBuilder.AlterColumn<DateTime>(
            name: "StartedAt",
            table: "CatalogueReviews",
            type: "datetime2",
            nullable: true,
            oldClrType: typeof(DateTime),
            oldType: "datetime2");

        migrationBuilder.AddColumn<int>(
            name: "Attempts",
            table: "CatalogueReviews",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "CompletedAt",
            table: "CatalogueReviews",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "FailureReason",
            table: "CatalogueReviews",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "RequestedAt",
            table: "CatalogueReviews",
            type: "datetime2",
            nullable: false,
            defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

        migrationBuilder.AddColumn<string>(
            name: "Status",
            table: "CatalogueReviews",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "Completed");

        migrationBuilder.AddColumn<Guid>(
            name: "Version",
            table: "CatalogueReviews",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        // Reviews before this migration ran synchronously: StartedAt was both when they were
        // requested and when they finished.
        migrationBuilder.Sql(
            "UPDATE CatalogueReviews SET RequestedAt = StartedAt, CompletedAt = StartedAt, Attempts = 1 WHERE StartedAt IS NOT NULL;");

        migrationBuilder.CreateIndex(
            name: "IX_CatalogueReviews_OrganisationId_RequestedAt",
            table: "CatalogueReviews",
            columns: new[] { "OrganisationId", "RequestedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_CatalogueReviews_Status_RequestedAt",
            table: "CatalogueReviews",
            columns: new[] { "Status", "RequestedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CatalogueReviews_OrganisationId_RequestedAt",
            table: "CatalogueReviews");

        migrationBuilder.DropIndex(
            name: "IX_CatalogueReviews_Status_RequestedAt",
            table: "CatalogueReviews");

        migrationBuilder.DropColumn(
            name: "Attempts",
            table: "CatalogueReviews");

        migrationBuilder.DropColumn(
            name: "CompletedAt",
            table: "CatalogueReviews");

        migrationBuilder.DropColumn(
            name: "FailureReason",
            table: "CatalogueReviews");

        migrationBuilder.DropColumn(
            name: "RequestedAt",
            table: "CatalogueReviews");

        migrationBuilder.DropColumn(
            name: "Status",
            table: "CatalogueReviews");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "CatalogueReviews");

        migrationBuilder.RenameColumn(
            name: "RequestedByUserId",
            table: "CatalogueReviews",
            newName: "StartedByUserId");

        migrationBuilder.AlterColumn<DateTime>(
            name: "StartedAt",
            table: "CatalogueReviews",
            type: "datetime2",
            nullable: false,
            defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified),
            oldClrType: typeof(DateTime),
            oldType: "datetime2",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_CatalogueReviews_OrganisationId_StartedAt",
            table: "CatalogueReviews",
            columns: new[] { "OrganisationId", "StartedAt" });
    }
}
