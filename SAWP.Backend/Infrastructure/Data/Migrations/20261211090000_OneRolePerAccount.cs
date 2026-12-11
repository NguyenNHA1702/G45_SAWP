using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <summary>
    /// OVR-50 (BR-73): an account has one role. A unique index on UserRoles.UserId lets the database refuse a second
    /// role for an account.
    ///
    /// The migration never chooses a role for an account that has several: the school decides which one it keeps.
    /// So it first checks the data and stops, listing those accounts, while any account still has more than one role.
    /// The message names the two ways out (README, "If the start stops at OneRolePerAccount"):
    /// - keep the data: delete the extra rows of those accounts from UserRoles with SQL (the API, and so the role
    ///   editor, cannot start until the migration has run);
    /// - a development database that may be lost: drop it and start the API, which migrates and seeds it again.
    /// The migration itself never drops or re-seeds a database.
    /// </summary>
    public partial class OneRolePerAccount : Migration
    {
        // Stops the migration (and the API start) with a readable list while an account has several roles.
        // THROW with a user error number (50000 or more) aborts the migration transaction.
        private const string StopWhileAnAccountHasSeveralRoles = @"
IF EXISTS (SELECT 1 FROM UserRoles GROUP BY UserId HAVING COUNT(*) > 1)
BEGIN
    DECLARE @accounts nvarchar(2000);
    SELECT @accounts = STRING_AGG(CONCAT(u.Email, ' (', roleList.Roles, ')'), '; ')
    FROM (
        SELECT ur.UserId, STRING_AGG(r.Name, ', ') AS Roles
        FROM UserRoles ur
        JOIN Roles r ON r.Id = ur.RoleId
        GROUP BY ur.UserId
        HAVING COUNT(*) > 1
    ) AS roleList
    JOIN Users u ON u.Id = roleList.UserId;
    DECLARE @message nvarchar(2048) = CONCAT(
        N'OneRolePerAccount: an account may have one role only, but these accounts have several: ', @accounts, N'. ',
        N'Fix it in one of two ways, then start the API again. ',
        N'(1) Keep your data: for each account listed, delete the rows of the roles it should not keep from UserRoles. ',
        N'(2) A development database you can lose: drop the database (docs/demo/reset-db.sh, or dotnet ef database drop); ',
        N'the next start migrates it and seeds the demo data again. ',
        N'See the README, section If the start stops at OneRolePerAccount.');
    THROW 50073, @message, 1;
END";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(StopWhileAnAccountHasSeveralRoles);

            migrationBuilder.CreateIndex(
                name: "IX_UserRoles_UserId",
                table: "UserRoles",
                column: "UserId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserRoles_UserId",
                table: "UserRoles");
        }
    }
}
