using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClaimsModule.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReserveTransactionIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid?>(
                name: "ReserveTransactionId",
                table: "ReserveHistory",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.Sql("UPDATE [ReserveHistory] SET [ReserveTransactionId] = [Id]");

            migrationBuilder.AlterColumn<Guid>(
                name: "ReserveTransactionId",
                table: "ReserveHistory",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid?),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReserveHistory_OrganisationId_ReserveTransactionId_ChangeSequence",
                table: "ReserveHistory",
                columns: new[] { "OrganisationId", "ReserveTransactionId", "ChangeSequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ReserveHistory_OrganisationId_ReserveTransactionId_ChangeSequence",
                table: "ReserveHistory");

            migrationBuilder.DropColumn(
                name: "ReserveTransactionId",
                table: "ReserveHistory");
        }
    }
}
