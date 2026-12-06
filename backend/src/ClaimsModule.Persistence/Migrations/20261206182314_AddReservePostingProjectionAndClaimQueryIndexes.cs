using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClaimsModule.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReservePostingProjectionAndClaimQueryIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ReservePostingProjections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    ReserveHistoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PostingStatus = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PostingJobId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DebitAccount = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    CreditAccount = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    PostedAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    FailureDetails = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    OrganisationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    UserCreated = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserModified = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReservePostingProjections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReservePostingProjections_ReserveHistory_ReserveHistoryId",
                        column: x => x.ReserveHistoryId,
                        principalTable: "ReserveHistory",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LossEvents_OrganisationId_LossDate",
                table: "LossEvents",
                columns: new[] { "OrganisationId", "LossDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Claims_OrganisationId_AssignedHandlerId",
                table: "Claims",
                columns: new[] { "OrganisationId", "AssignedHandlerId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReservePostingProjections_OrganisationId_PostingStatus",
                table: "ReservePostingProjections",
                columns: new[] { "OrganisationId", "PostingStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_ReservePostingProjections_ReserveHistoryId",
                table: "ReservePostingProjections",
                column: "ReserveHistoryId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReservePostingProjections");

            migrationBuilder.DropIndex(
                name: "IX_LossEvents_OrganisationId_LossDate",
                table: "LossEvents");

            migrationBuilder.DropIndex(
                name: "IX_Claims_OrganisationId_AssignedHandlerId",
                table: "Claims");
        }
    }
}
