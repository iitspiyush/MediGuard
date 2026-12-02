using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediGuard.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261202181952_ScreeningAssessments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<double>(
            name: "MinimumScore",
            table: "ScreeningRequests",
            type: "float",
            nullable: false,
            // Screenings before this migration ran at the old single cut-off.
            defaultValue: 0.70);

        migrationBuilder.AddColumn<string>(
            name: "Assessment",
            table: "ScreeningMatch",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            defaultValue: "Pending");

        migrationBuilder.AddColumn<Guid>(
            name: "Version",
            table: "ScreeningMatch",
            type: "uniqueidentifier",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.CreateTable(
            name: "ScreeningDecision",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ScreeningMatchId = table.Column<int>(type: "int", nullable: false),
                DecidedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                Outcome = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Comment = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                DecidedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScreeningDecision", x => x.Id);
                table.ForeignKey(
                    name: "FK_ScreeningDecision_ScreeningMatch_ScreeningMatchId",
                    column: x => x.ScreeningMatchId,
                    principalTable: "ScreeningMatch",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ScreeningDecision_ScreeningMatchId",
            table: "ScreeningDecision",
            column: "ScreeningMatchId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ScreeningDecision");

        migrationBuilder.DropColumn(
            name: "MinimumScore",
            table: "ScreeningRequests");

        migrationBuilder.DropColumn(
            name: "Assessment",
            table: "ScreeningMatch");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "ScreeningMatch");
    }
}
