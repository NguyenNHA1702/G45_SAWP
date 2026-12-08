using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class StudentGuardianContactOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // OVR-12 (BR-12, BR-13): contacts of a student in calling order, one managing guardian per student
            migrationBuilder.AddColumn<int>(
                name: "ContactOrder",
                table: "StudentGuardians",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "ManagesInApp",
                table: "StudentGuardians",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Existing links: per student, a guardian with a Parent account first, then the primary contact, then the
            // oldest record. The first becomes contact 1 and the manager, so a Parent who saw a child before still
            // sees it (a student with two account holders keeps only the first as manager).
            migrationBuilder.Sql(@"
WITH ranked AS (
    SELECT sg.StudentId, sg.GuardianId,
           ROW_NUMBER() OVER (PARTITION BY sg.StudentId
                              ORDER BY CASE WHEN g.UserId IS NULL THEN 1 ELSE 0 END,
                                       CASE WHEN sg.IsPrimaryContact = 1 THEN 0 ELSE 1 END,
                                       sg.GuardianId) AS n
    FROM StudentGuardians sg
    JOIN Guardians g ON g.Id = sg.GuardianId
)
UPDATE sg
SET ContactOrder = r.n,
    ManagesInApp = CASE WHEN r.n = 1 THEN 1 ELSE 0 END,
    IsPrimaryContact = CASE WHEN r.n = 1 THEN 1 ELSE 0 END
FROM StudentGuardians sg
JOIN ranked r ON r.StudentId = sg.StudentId AND r.GuardianId = sg.GuardianId;");

            migrationBuilder.CreateIndex(
                name: "IX_StudentGuardians_Manager",
                table: "StudentGuardians",
                column: "StudentId",
                unique: true,
                filter: "[ManagesInApp] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_StudentGuardians_StudentId_ContactOrder",
                table: "StudentGuardians",
                columns: new[] { "StudentId", "ContactOrder" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StudentGuardians_Manager",
                table: "StudentGuardians");

            migrationBuilder.DropIndex(
                name: "IX_StudentGuardians_StudentId_ContactOrder",
                table: "StudentGuardians");

            migrationBuilder.DropColumn(
                name: "ContactOrder",
                table: "StudentGuardians");

            migrationBuilder.DropColumn(
                name: "ManagesInApp",
                table: "StudentGuardians");
        }
    }
}
