using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveGuardianIdentityCardNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The guardian ID number (CMND/CCCD) is no longer kept: guardian records are matched by email only
            // (docs/guardian-id-number-removal.md). The stored numbers are deleted with the column; Down() restores
            // the column empty.
            migrationBuilder.DropColumn(
                name: "IdentityCardNumber",
                table: "Guardians");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdentityCardNumber",
                table: "Guardians",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");
        }
    }
}
