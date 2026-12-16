using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ledgerline.Accounts.Data.Migrations
{
    /// <inheritdoc />
    public partial class RestrictOwnerDelete : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_AccountOwners_AccountOwnerId",
                table: "Accounts");

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_AccountOwners_AccountOwnerId",
                table: "Accounts",
                column: "AccountOwnerId",
                principalTable: "AccountOwners",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Accounts_AccountOwners_AccountOwnerId",
                table: "Accounts");

            migrationBuilder.AddForeignKey(
                name: "FK_Accounts_AccountOwners_AccountOwnerId",
                table: "Accounts",
                column: "AccountOwnerId",
                principalTable: "AccountOwners",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
