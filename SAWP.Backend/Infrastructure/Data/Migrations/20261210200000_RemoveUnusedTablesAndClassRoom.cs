using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <summary>
    /// Removes parts the app no longer has:
    /// - ClassSchedules: SAWP keeps no class timetables (OVR-28); the table was used only by the demo seed.
    /// - BoardingIncidents: SAWP keeps no boarding incident records (OVR-41); nothing wrote to it.
    /// - ReferenceItems and NotificationTemplates: the reference data and notification template screens are removed
    ///   (OVR-29); nothing else read them.
    /// - Classes.RoomNumber: a class has no room number (OVR-31).
    /// Their rows are not kept.
    /// </summary>
    public partial class RemoveUnusedTablesAndClassRoom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "ClassSchedules");
            migrationBuilder.DropTable(name: "BoardingIncidents");
            migrationBuilder.DropTable(name: "ReferenceItems");
            migrationBuilder.DropTable(name: "NotificationTemplates");
            migrationBuilder.DropColumn(name: "RoomNumber", table: "Classes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The column and the tables come back empty
            migrationBuilder.AddColumn<string>(
                name: "RoomNumber",
                table: "Classes",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NotificationTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    TitleTemplate = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BodyTemplate = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationTemplates", x => x.Id);
                });
            migrationBuilder.CreateIndex(name: "IX_NotificationTemplates_Code", table: "NotificationTemplates", column: "Code", unique: true);

            migrationBuilder.CreateTable(
                name: "ReferenceItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReferenceItems", x => x.Id);
                });
            migrationBuilder.CreateIndex(name: "IX_ReferenceItems_Category_Code", table: "ReferenceItems", columns: new[] { "Category", "Code" }, unique: true);

            migrationBuilder.CreateTable(
                name: "BoardingIncidents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    ClassId = table.Column<int>(type: "int", nullable: true),
                    Date = table.Column<DateTime>(type: "date", nullable: false),
                    IncidentType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    RecordedByUserId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoardingIncidents", x => x.Id);
                    table.ForeignKey(name: "FK_BoardingIncidents_Classes_ClassId", column: x => x.ClassId,
                        principalTable: "Classes", principalColumn: "Id", onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(name: "FK_BoardingIncidents_Students_StudentId", column: x => x.StudentId,
                        principalTable: "Students", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(name: "FK_BoardingIncidents_Users_RecordedByUserId", column: x => x.RecordedByUserId,
                        principalTable: "Users", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "IX_BoardingIncidents_ClassId", table: "BoardingIncidents", column: "ClassId");
            migrationBuilder.CreateIndex(name: "IX_BoardingIncidents_RecordedByUserId", table: "BoardingIncidents", column: "RecordedByUserId");
            migrationBuilder.CreateIndex(name: "IX_BoardingIncidents_StudentId", table: "BoardingIncidents", column: "StudentId");

            migrationBuilder.CreateTable(
                name: "ClassSchedules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClassId = table.Column<int>(type: "int", nullable: false),
                    SchoolYearId = table.Column<int>(type: "int", nullable: false),
                    DayOfWeek = table.Column<int>(type: "int", nullable: false),
                    Period = table.Column<byte>(type: "tinyint", nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    TeacherStaffId = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateTime>(type: "date", nullable: false),
                    EffectiveTo = table.Column<DateTime>(type: "date", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassSchedules", x => x.Id);
                    table.ForeignKey(name: "FK_ClassSchedules_Classes_ClassId", column: x => x.ClassId,
                        principalTable: "Classes", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(name: "FK_ClassSchedules_SchoolYears_SchoolYearId", column: x => x.SchoolYearId,
                        principalTable: "SchoolYears", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(name: "FK_ClassSchedules_StaffProfiles_TeacherStaffId", column: x => x.TeacherStaffId,
                        principalTable: "StaffProfiles", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
                });
            migrationBuilder.CreateIndex(name: "IX_ClassSchedules_ClassId_DayOfWeek_Period_EffectiveFrom", table: "ClassSchedules",
                columns: new[] { "ClassId", "DayOfWeek", "Period", "EffectiveFrom" }, unique: true);
            migrationBuilder.CreateIndex(name: "IX_ClassSchedules_SchoolYearId", table: "ClassSchedules", column: "SchoolYearId");
            migrationBuilder.CreateIndex(name: "IX_ClassSchedules_TeacherStaffId_DayOfWeek", table: "ClassSchedules", columns: new[] { "TeacherStaffId", "DayOfWeek" });
        }
    }
}
