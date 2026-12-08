using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <summary>
    /// One standard lunch for every registered student (OVR-14, docs/lunch-simplification.md).
    /// Drops the meal types, the dish suitability and allergen tags, the per-student meal profiles and the allergen
    /// reference items. The old data is dropped, not copied: allergies and other needs belong in the student's
    /// special-support note (Students.SpecialNeedsNotes), which this migration does not touch.
    /// </summary>
    public partial class SimplifyLunchToOneMeal : Migration
    {
        // Value of the old MealType.StandardLunch (VegetarianLunch was 2, SpecialDiet 3).
        private const int OldStandardLunchMealType = 1;
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Keep only the standard menu of each service day and weekly template. The vegetarian and special-diet
            //    menus are deleted. Rows of the standard menu are already unique per (day, dish), so the new unique
            //    indexes below cannot fail.
            migrationBuilder.Sql(
                $"DELETE FROM [LunchServiceDayDishes] WHERE [MealType] <> {OldStandardLunchMealType};");
            migrationBuilder.Sql(
                $"DELETE FROM [WeeklyMenuTemplateItems] WHERE [MealType] <> {OldStandardLunchMealType};");

            // 2. A registration remark is now only the staff note of a meal restored after the cut-off
            //    ("[Khôi phục suất ăn: <reason> - <time>]"). Old diet and allergy remarks (e.g. the special-diet note,
            //    or "<diet note> | [Khôi phục ...]") are dropped; a restore note inside them is kept.
            migrationBuilder.Sql(@"
UPDATE [LunchRegistrations]
SET [Remarks] = CASE
        WHEN CHARINDEX(N'[Khôi phục', [Remarks]) > 0
            THEN SUBSTRING([Remarks], CHARINDEX(N'[Khôi phục', [Remarks]), 250)
        ELSE NULL
    END
WHERE [Remarks] IS NOT NULL
  AND LEFT([Remarks], 10) <> N'[Khôi phục';");

            // 3. The allergen list of the reference data (it fed the allergen tags) is no longer used.
            migrationBuilder.Sql("DELETE FROM [ReferenceItems] WHERE [Category] = N'Allergen';");

            // 4. Schema: drop the meal profiles, the meal-type columns and the dish tags.
            migrationBuilder.DropTable(
                name: "StudentMealProfiles");

            migrationBuilder.DropIndex(
                name: "IX_WeeklyMenuTemplateItems_TemplateId_DayOfWeek_MealType_DishId",
                table: "WeeklyMenuTemplateItems");

            migrationBuilder.DropIndex(
                name: "IX_LunchServiceDayDishes_LunchServiceDayId_MealType_DishId",
                table: "LunchServiceDayDishes");

            migrationBuilder.DropColumn(
                name: "MealType",
                table: "WeeklyMenuTemplateItems");

            migrationBuilder.DropColumn(
                name: "MealType",
                table: "LunchServiceDayDishes");

            migrationBuilder.DropColumn(
                name: "MealType",
                table: "LunchRegistrations");

            migrationBuilder.DropColumn(
                name: "AllergenTags",
                table: "Dishes");

            migrationBuilder.DropColumn(
                name: "SuitableMealTypes",
                table: "Dishes");

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyMenuTemplateItems_TemplateId_DayOfWeek_DishId",
                table: "WeeklyMenuTemplateItems",
                columns: new[] { "TemplateId", "DayOfWeek", "DishId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LunchServiceDayDishes_LunchServiceDayId_DishId",
                table: "LunchServiceDayDishes",
                columns: new[] { "LunchServiceDayId", "DishId" },
                unique: true);
        }

        /// <inheritdoc />
        // Restores the columns and the table only: every row comes back as a standard meal, and the deleted menus,
        // profiles, remarks and allergen items are not restored.
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WeeklyMenuTemplateItems_TemplateId_DayOfWeek_DishId",
                table: "WeeklyMenuTemplateItems");

            migrationBuilder.DropIndex(
                name: "IX_LunchServiceDayDishes_LunchServiceDayId_DishId",
                table: "LunchServiceDayDishes");

            migrationBuilder.AddColumn<int>(
                name: "MealType",
                table: "WeeklyMenuTemplateItems",
                type: "int",
                nullable: false,
                defaultValue: OldStandardLunchMealType);

            migrationBuilder.AddColumn<int>(
                name: "MealType",
                table: "LunchServiceDayDishes",
                type: "int",
                nullable: false,
                defaultValue: OldStandardLunchMealType);

            migrationBuilder.AddColumn<int>(
                name: "MealType",
                table: "LunchRegistrations",
                type: "int",
                nullable: false,
                defaultValue: OldStandardLunchMealType);

            migrationBuilder.AddColumn<string>(
                name: "AllergenTags",
                table: "Dishes",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuitableMealTypes",
                table: "Dishes",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "StandardLunch");

            migrationBuilder.CreateTable(
                name: "StudentMealProfiles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    UpdatedByUserId = table.Column<int>(type: "int", nullable: true),
                    AllergenTags = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AllergyNotes = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    DefaultMealType = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentMealProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentMealProfiles_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentMealProfiles_Users_UpdatedByUserId",
                        column: x => x.UpdatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyMenuTemplateItems_TemplateId_DayOfWeek_MealType_DishId",
                table: "WeeklyMenuTemplateItems",
                columns: new[] { "TemplateId", "DayOfWeek", "MealType", "DishId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LunchServiceDayDishes_LunchServiceDayId_MealType_DishId",
                table: "LunchServiceDayDishes",
                columns: new[] { "LunchServiceDayId", "MealType", "DishId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentMealProfiles_StudentId",
                table: "StudentMealProfiles",
                column: "StudentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentMealProfiles_UpdatedByUserId",
                table: "StudentMealProfiles",
                column: "UpdatedByUserId");
        }
    }
}
