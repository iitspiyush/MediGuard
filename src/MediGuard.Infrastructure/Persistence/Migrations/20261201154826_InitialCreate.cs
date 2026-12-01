using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediGuard.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261201154826_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditEntries",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                OrganisationId = table.Column<int>(type: "int", nullable: true),
                Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                EntityId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Details = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                OccurredAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Ingredients",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Ingredients", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Organisations",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Type = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Organisations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                DisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                OrganisationId = table.Column<int>(type: "int", nullable: true),
                UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                AccessFailedCount = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUsers_Organisations_OrganisationId",
                    column: x => x.OrganisationId,
                    principalTable: "Organisations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CatalogueReviews",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                OrganisationId = table.Column<int>(type: "int", nullable: false),
                StartedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                StartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                MedicineCount = table.Column<int>(type: "int", nullable: false),
                MinimumScore = table.Column<double>(type: "float", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CatalogueReviews", x => x.Id);
                table.ForeignKey(
                    name: "FK_CatalogueReviews_Organisations_OrganisationId",
                    column: x => x.OrganisationId,
                    principalTable: "Organisations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ImportBatches",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SourceName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                OrganisationId = table.Column<int>(type: "int", nullable: true),
                ImportedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                ImportedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                ImportedCount = table.Column<int>(type: "int", nullable: false),
                RejectedCount = table.Column<int>(type: "int", nullable: false),
                Problems = table.Column<string>(type: "nvarchar(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ImportBatches", x => x.Id);
                table.ForeignKey(
                    name: "FK_ImportBatches_Organisations_OrganisationId",
                    column: x => x.OrganisationId,
                    principalTable: "Organisations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ScreeningRequests",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                OrganisationId = table.Column<int>(type: "int", nullable: false),
                RequestedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                ProposedName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                ProposedIngredients = table.Column<string>(type: "nvarchar(max)", nullable: false),
                DosageForm = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Strength = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                ComparedCount = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScreeningRequests", x => x.Id);
                table.ForeignKey(
                    name: "FK_ScreeningRequests_Organisations_OrganisationId",
                    column: x => x.OrganisationId,
                    principalTable: "Organisations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ProviderKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Medicines",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                BrandName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                DosageForm = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Manufacturer = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                OrganisationId = table.Column<int>(type: "int", nullable: true),
                ImportBatchId = table.Column<int>(type: "int", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Medicines", x => x.Id);
                table.ForeignKey(
                    name: "FK_Medicines_ImportBatches_ImportBatchId",
                    column: x => x.ImportBatchId,
                    principalTable: "ImportBatches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Medicines_Organisations_OrganisationId",
                    column: x => x.OrganisationId,
                    principalTable: "Organisations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LasaPairs",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                OrganisationId = table.Column<int>(type: "int", nullable: false),
                CatalogueReviewId = table.Column<int>(type: "int", nullable: false),
                FirstMedicineId = table.Column<int>(type: "int", nullable: false),
                SecondMedicineId = table.Column<int>(type: "int", nullable: false),
                Reasons = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Signals_BigramSimilarity = table.Column<double>(type: "float", nullable: false),
                Signals_EditDistance = table.Column<int>(type: "int", nullable: false),
                Signals_FirstSoundKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Signals_IngredientOverlap = table.Column<double>(type: "float", nullable: true),
                Signals_JaroWinklerSimilarity = table.Column<double>(type: "float", nullable: false),
                Signals_LevenshteinSimilarity = table.Column<double>(type: "float", nullable: false),
                Signals_LooksAlike = table.Column<bool>(type: "bit", nullable: false),
                Signals_OrthographicScore = table.Column<double>(type: "float", nullable: false),
                Signals_PhoneticScore = table.Column<double>(type: "float", nullable: true),
                Signals_Score = table.Column<double>(type: "float", nullable: false),
                Signals_SecondSoundKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Signals_SoundsAlike = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LasaPairs", x => x.Id);
                table.ForeignKey(
                    name: "FK_LasaPairs_CatalogueReviews_CatalogueReviewId",
                    column: x => x.CatalogueReviewId,
                    principalTable: "CatalogueReviews",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_LasaPairs_Medicines_FirstMedicineId",
                    column: x => x.FirstMedicineId,
                    principalTable: "Medicines",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LasaPairs_Medicines_SecondMedicineId",
                    column: x => x.SecondMedicineId,
                    principalTable: "Medicines",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MedicineIngredient",
            columns: table => new
            {
                MedicineId = table.Column<int>(type: "int", nullable: false),
                IngredientId = table.Column<int>(type: "int", nullable: false),
                Strength = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MedicineIngredient", x => new { x.MedicineId, x.IngredientId });
                table.ForeignKey(
                    name: "FK_MedicineIngredient_Ingredients_IngredientId",
                    column: x => x.IngredientId,
                    principalTable: "Ingredients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MedicineIngredient_Medicines_MedicineId",
                    column: x => x.MedicineId,
                    principalTable: "Medicines",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ScreeningMatch",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ScreeningRequestId = table.Column<int>(type: "int", nullable: false),
                Rank = table.Column<int>(type: "int", nullable: false),
                MedicineId = table.Column<int>(type: "int", nullable: false),
                Reasons = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Signals_BigramSimilarity = table.Column<double>(type: "float", nullable: false),
                Signals_EditDistance = table.Column<int>(type: "int", nullable: false),
                Signals_FirstSoundKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Signals_IngredientOverlap = table.Column<double>(type: "float", nullable: true),
                Signals_JaroWinklerSimilarity = table.Column<double>(type: "float", nullable: false),
                Signals_LevenshteinSimilarity = table.Column<double>(type: "float", nullable: false),
                Signals_LooksAlike = table.Column<bool>(type: "bit", nullable: false),
                Signals_OrthographicScore = table.Column<double>(type: "float", nullable: false),
                Signals_PhoneticScore = table.Column<double>(type: "float", nullable: true),
                Signals_Score = table.Column<double>(type: "float", nullable: false),
                Signals_SecondSoundKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Signals_SoundsAlike = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScreeningMatch", x => x.Id);
                table.ForeignKey(
                    name: "FK_ScreeningMatch_Medicines_MedicineId",
                    column: x => x.MedicineId,
                    principalTable: "Medicines",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ScreeningMatch_ScreeningRequests_ScreeningRequestId",
                    column: x => x.ScreeningRequestId,
                    principalTable: "ScreeningRequests",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReviewDecision",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                LasaPairId = table.Column<int>(type: "int", nullable: false),
                ReviewerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                Outcome = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Comment = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                Mitigation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                DecidedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewDecision", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReviewDecision_LasaPairs_LasaPairId",
                    column: x => x.LasaPairId,
                    principalTable: "LasaPairs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true,
            filter: "[NormalizedName] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUsers_OrganisationId",
            table: "AspNetUsers",
            column: "OrganisationId");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true,
            filter: "[NormalizedUserName] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_OccurredAt",
            table: "AuditEntries",
            column: "OccurredAt");

        migrationBuilder.CreateIndex(
            name: "IX_CatalogueReviews_OrganisationId_StartedAt",
            table: "CatalogueReviews",
            columns: new[] { "OrganisationId", "StartedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_ImportBatches_OrganisationId",
            table: "ImportBatches",
            column: "OrganisationId");

        migrationBuilder.CreateIndex(
            name: "IX_Ingredients_Name",
            table: "Ingredients",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LasaPairs_CatalogueReviewId_Status",
            table: "LasaPairs",
            columns: new[] { "CatalogueReviewId", "Status" });

        migrationBuilder.CreateIndex(
            name: "IX_LasaPairs_FirstMedicineId",
            table: "LasaPairs",
            column: "FirstMedicineId");

        migrationBuilder.CreateIndex(
            name: "IX_LasaPairs_SecondMedicineId",
            table: "LasaPairs",
            column: "SecondMedicineId");

        migrationBuilder.CreateIndex(
            name: "IX_MedicineIngredient_IngredientId",
            table: "MedicineIngredient",
            column: "IngredientId");

        migrationBuilder.CreateIndex(
            name: "IX_Medicines_ImportBatchId",
            table: "Medicines",
            column: "ImportBatchId");

        migrationBuilder.CreateIndex(
            name: "IX_Medicines_OrganisationId_BrandName",
            table: "Medicines",
            columns: new[] { "OrganisationId", "BrandName" });

        migrationBuilder.CreateIndex(
            name: "IX_Organisations_Name",
            table: "Organisations",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReviewDecision_LasaPairId",
            table: "ReviewDecision",
            column: "LasaPairId");

        migrationBuilder.CreateIndex(
            name: "IX_ScreeningMatch_MedicineId",
            table: "ScreeningMatch",
            column: "MedicineId");

        migrationBuilder.CreateIndex(
            name: "IX_ScreeningMatch_ScreeningRequestId",
            table: "ScreeningMatch",
            column: "ScreeningRequestId");

        migrationBuilder.CreateIndex(
            name: "IX_ScreeningRequests_OrganisationId_RequestedAt",
            table: "ScreeningRequests",
            columns: new[] { "OrganisationId", "RequestedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "AuditEntries");

        migrationBuilder.DropTable(
            name: "MedicineIngredient");

        migrationBuilder.DropTable(
            name: "ReviewDecision");

        migrationBuilder.DropTable(
            name: "ScreeningMatch");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "Ingredients");

        migrationBuilder.DropTable(
            name: "LasaPairs");

        migrationBuilder.DropTable(
            name: "ScreeningRequests");

        migrationBuilder.DropTable(
            name: "CatalogueReviews");

        migrationBuilder.DropTable(
            name: "Medicines");

        migrationBuilder.DropTable(
            name: "ImportBatches");

        migrationBuilder.DropTable(
            name: "Organisations");
    }
}
