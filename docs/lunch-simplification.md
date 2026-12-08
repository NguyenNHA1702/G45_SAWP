# Lunch – planned simplification (read before any lunch work)

Status: **decided, not built yet** (08/12/2026, OVR-14 in [srs-overrides.md](srs-overrides.md)). Part 11 of
[system-parts.md](system-parts.md) ("Lunch, menus and boarding").

> **For team members and AI coding agents:** do **not** build, extend or fix features that depend on meal types, meal
> profiles, special diets or allergies – they are being removed. Do not add a meal-type choice, a diet note, an allergen
> field or an allergy check to any screen, API, import or report. Before any lunch change, contact shioko or the owner
> of part 11 and say what you plan to change. Do not describe these features in the User Guide or the Final Report.

## The rule

**Every registered student gets the same lunch** – the menu the school serves that day. SAWP no longer offers a choice of
meal type, a special-diet note or a meal profile per student. If a student cannot eat what is served (allergy, diet,
religion, preference), the **parents** either:

- **cancel the lunch for that day** before the cutoff (UC-30), or
- **send the student with a meal they prepared** themselves.

The school does not prepare special meals, and SAWP does not track allergies or match dishes against them.

## What goes away

| Area | Removed | Where it is today |
|---|---|---|
| Registration | Choosing a meal type: Suất tiêu chuẩn, Suất ăn chay, Chế độ đặc biệt; the required special-diet note | `MealType` (`Core/Enums/MealType.cs`), `LunchRegistration.MealType`, `ParentLunchPage`, `LunchService` |
| Student meal profile | Default meal type, allergen tags, allergy notes per student | `StudentMealProfile`, `GET/PUT /api/lunch/students/{id}/meal-profile` (`LunchMenuController`), `LunchMenuService` |
| Dishes and menus | "Suitable meal types" and allergen tags of a dish; menus per meal type | `Dish.SuitableMealTypes`, `Dish.AllergenTags`, `LunchServiceDayDish.MealType`, `WeeklyMenuTemplate…MealType`, `DishLibraryModal`, `WeeklyMenuTemplateModal`, `allergens.ts`, `AllergenCatalog` |
| Meal board and counts | Counts and lists per meal type; diet / allergy columns and conflict warnings | `MealHeadcountPage`, `TeacherBoardingPage`, `LunchService` |
| Other screens | Meal type or diet shown in the contact book, the homeroom roster and the admin metadata tabs | `EContactBookPage`, `HomeroomRosterPage`, `AdminMetadataTabs` |

## What stays

Lunch service days, registration and cancellation per day before the cutoff, staff corrections with a reason and an audit
entry, leave and attendance sync, the daily menu (dishes, no meal types), daily counts (one number per class and in
total), the monthly registration window, and boarding incidents.

## Not decided yet (ask before touching)

- **Existing data:** how stored meal types, diet notes and meal profiles are cleared (a migration that sets every
  registration to the standard lunch and drops the profiles, or keeps them read-only for a while).
- **What the parent sees** about the change (a one-time notice on the lunch page?).
- **The SRS:** UC-29 (meal type choice and the special-diet note, E2), UC-31 (dietary note), UC-33 (meal/diet breakdown)
  and the messages for them change; until the SRS is updated, this page and OVR-14 take precedence over those texts.
