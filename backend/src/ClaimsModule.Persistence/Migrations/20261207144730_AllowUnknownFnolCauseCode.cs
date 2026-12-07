using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClaimsModule.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AllowUnknownFnolCauseCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LossEvents_CauseOfLossCodes_OrganisationId_CauseOfLossCode",
                table: "LossEvents");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddForeignKey(
                name: "FK_LossEvents_CauseOfLossCodes_OrganisationId_CauseOfLossCode",
                table: "LossEvents",
                columns: new[] { "OrganisationId", "CauseOfLossCode" },
                principalTable: "CauseOfLossCodes",
                principalColumns: new[] { "OrganisationId", "Code" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
