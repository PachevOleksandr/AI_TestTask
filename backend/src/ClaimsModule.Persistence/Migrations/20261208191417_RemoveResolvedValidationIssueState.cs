using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClaimsModule.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveResolvedValidationIssueState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE [ClaimValidationIssues] " +
                "SET [IsDeleted] = 1, " +
                "[DeletedAt] = COALESCE([DeletedAt], [ResolvedAt], SYSUTCDATETIME()), " +
                "[UpdatedAt] = SYSUTCDATETIME() " +
                "WHERE [IsResolved] = 1 AND [IsDeleted] = 0;");

            migrationBuilder.DropIndex(
                name: "IX_ClaimValidationIssues_OrganisationId_ClaimId_IsResolved",
                table: "ClaimValidationIssues");

            migrationBuilder.DropColumn(
                name: "IsResolved",
                table: "ClaimValidationIssues");

            migrationBuilder.DropColumn(
                name: "ResolvedAt",
                table: "ClaimValidationIssues");

            migrationBuilder.CreateIndex(
                name: "IX_ClaimValidationIssues_OrganisationId_ClaimId",
                table: "ClaimValidationIssues",
                columns: new[] { "OrganisationId", "ClaimId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ClaimValidationIssues_OrganisationId_ClaimId",
                table: "ClaimValidationIssues");

            migrationBuilder.AddColumn<bool>(
                name: "IsResolved",
                table: "ClaimValidationIssues",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ResolvedAt",
                table: "ClaimValidationIssues",
                type: "datetimeoffset(7)",
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE [ClaimValidationIssues] " +
                "SET [IsResolved] = 1, [ResolvedAt] = [DeletedAt], " +
                "[IsDeleted] = 0, [DeletedAt] = NULL " +
                "WHERE [IsDeleted] = 1;");

            migrationBuilder.CreateIndex(
                name: "IX_ClaimValidationIssues_OrganisationId_ClaimId_IsResolved",
                table: "ClaimValidationIssues",
                columns: new[] { "OrganisationId", "ClaimId", "IsResolved" });
        }
    }
}
