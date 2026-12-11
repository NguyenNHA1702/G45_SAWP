using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <summary>
    /// OVR-30 (BR-81): a student with history is never deleted, so the links from attendance records, class assignments,
    /// lunch registrations, evaluations and administrative requests to Students become Restrict (they deleted or emptied
    /// the history before). The guardian links stay Cascade: they go with a student created by mistake.
    /// OVR-54: a staff member's code, position and department are optional and never invented, so the columns become
    /// nullable and the unique index on the staff code holds only for given codes. Existing values are kept.
    /// </summary>
    public partial class StudentHistoryRestrictAndOptionalStaffFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AttendanceRecords_Students_StudentId",
                table: "AttendanceRecords");
            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceRecords_Students_StudentId",
                table: "AttendanceRecords",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropForeignKey(
                name: "FK_ClassAssignments_Students_StudentId",
                table: "ClassAssignments");
            migrationBuilder.AddForeignKey(
                name: "FK_ClassAssignments_Students_StudentId",
                table: "ClassAssignments",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropForeignKey(
                name: "FK_LunchRegistrations_Students_StudentId",
                table: "LunchRegistrations");
            migrationBuilder.AddForeignKey(
                name: "FK_LunchRegistrations_Students_StudentId",
                table: "LunchRegistrations",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropForeignKey(
                name: "FK_StudentEvaluations_Students_StudentId",
                table: "StudentEvaluations");
            migrationBuilder.AddForeignKey(
                name: "FK_StudentEvaluations_Students_StudentId",
                table: "StudentEvaluations",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropForeignKey(
                name: "FK_AdministrativeRequests_Students_StudentId",
                table: "AdministrativeRequests");
            migrationBuilder.AddForeignKey(
                name: "FK_AdministrativeRequests_Students_StudentId",
                table: "AdministrativeRequests",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropIndex(
                name: "IX_StaffProfiles_StaffCode",
                table: "StaffProfiles");

            migrationBuilder.AlterColumn<string>(name: "StaffCode", table: "StaffProfiles", type: "nvarchar(50)", maxLength: 50,
                nullable: true, oldClrType: typeof(string), oldType: "nvarchar(50)", oldMaxLength: 50);
            migrationBuilder.AlterColumn<string>(name: "Position", table: "StaffProfiles", type: "nvarchar(100)", maxLength: 100,
                nullable: true, oldClrType: typeof(string), oldType: "nvarchar(100)", oldMaxLength: 100);
            migrationBuilder.AlterColumn<string>(name: "Department", table: "StaffProfiles", type: "nvarchar(100)", maxLength: 100,
                nullable: true, oldClrType: typeof(string), oldType: "nvarchar(100)", oldMaxLength: 100);

            migrationBuilder.CreateIndex(
                name: "IX_StaffProfiles_StaffCode",
                table: "StaffProfiles",
                column: "StaffCode",
                unique: true,
                filter: "[StaffCode] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StaffProfiles_StaffCode",
                table: "StaffProfiles");

            // The columns are required again: an empty code gets one made from the id, empty texts become ''
            migrationBuilder.Sql(@"
UPDATE StaffProfiles SET StaffCode = CONCAT('STF', RIGHT(CONCAT('0000', Id), 4)) WHERE StaffCode IS NULL;
UPDATE StaffProfiles SET Position = '' WHERE Position IS NULL;
UPDATE StaffProfiles SET Department = '' WHERE Department IS NULL;");

            migrationBuilder.AlterColumn<string>(name: "StaffCode", table: "StaffProfiles", type: "nvarchar(50)", maxLength: 50,
                nullable: false, defaultValue: "", oldClrType: typeof(string), oldType: "nvarchar(50)", oldMaxLength: 50, oldNullable: true);
            migrationBuilder.AlterColumn<string>(name: "Position", table: "StaffProfiles", type: "nvarchar(100)", maxLength: 100,
                nullable: false, defaultValue: "", oldClrType: typeof(string), oldType: "nvarchar(100)", oldMaxLength: 100, oldNullable: true);
            migrationBuilder.AlterColumn<string>(name: "Department", table: "StaffProfiles", type: "nvarchar(100)", maxLength: 100,
                nullable: false, defaultValue: "", oldClrType: typeof(string), oldType: "nvarchar(100)", oldMaxLength: 100, oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffProfiles_StaffCode",
                table: "StaffProfiles",
                column: "StaffCode",
                unique: true);

            migrationBuilder.DropForeignKey(
                name: "FK_AttendanceRecords_Students_StudentId",
                table: "AttendanceRecords");
            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceRecords_Students_StudentId",
                table: "AttendanceRecords",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.DropForeignKey(
                name: "FK_ClassAssignments_Students_StudentId",
                table: "ClassAssignments");
            migrationBuilder.AddForeignKey(
                name: "FK_ClassAssignments_Students_StudentId",
                table: "ClassAssignments",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.DropForeignKey(
                name: "FK_LunchRegistrations_Students_StudentId",
                table: "LunchRegistrations");
            migrationBuilder.AddForeignKey(
                name: "FK_LunchRegistrations_Students_StudentId",
                table: "LunchRegistrations",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.DropForeignKey(
                name: "FK_StudentEvaluations_Students_StudentId",
                table: "StudentEvaluations");
            migrationBuilder.AddForeignKey(
                name: "FK_StudentEvaluations_Students_StudentId",
                table: "StudentEvaluations",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.DropForeignKey(
                name: "FK_AdministrativeRequests_Students_StudentId",
                table: "AdministrativeRequests");
            migrationBuilder.AddForeignKey(
                name: "FK_AdministrativeRequests_Students_StudentId",
                table: "AdministrativeRequests",
                column: "StudentId",
                principalTable: "Students",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
