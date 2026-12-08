# Lunch – one standard meal (decision record)

Status: **built** (08/12/2026, Jira SSAWP-589; OVR-14 in [srs-overrides.md](srs-overrides.md)). Part 11 of
[system-parts.md](system-parts.md) ("Lunch, menus and boarding").

> **For team members and AI coding agents:** do **not** bring back meal types, meal profiles, special diets, allergen
> tags, allergy checks or a note on a lunch screen. Do not describe them in the User Guide or the Final Report. If a
> lunch change seems to need one of them, contact shioko or the owner of part 11 first.

## Decisions

| # | Decision | Who, when |
|---|---|---|
| 1 | **Every registered student gets the same lunch**, the menu the school serves that day. No meal types (standard, vegetarian, special diet), no special-diet note, no student meal profile, no dish suitability or allergen tags, no allergy-conflict check. | Team, 08/12/2026 (OVR-14) |
| 2 | **The kitchen sees counts only**: one number per class and the total. It sees the day's menu, never a note about a student. | shioko, 08/12/2026 |
| 3 | **The kitchen does not change the menu for one student.** The per-student dish substitution ("đổi món") on the meal board is removed. | shioko, 08/12/2026 |
| 4 | **Allergies, diets and other needs are a note only**, acted on by people outside SAWP. There is one note: the special-support note of the student record (`Student.IsSpecialNeeds`, `Student.SpecialNeedsNotes`, 250 characters). | shioko, 08/12/2026 |
| 5 | **Office Staff keep that note** (student record, UC-08), as before. The **homeroom Teacher reads it on the class roster**. No lunch screen shows it, and Parents do not edit it. | shioko, 08/12/2026 |
| 6 | **Old data is dropped, not copied**: stored meal types, meal profiles, allergy notes, diet remarks and the vegetarian / special menus. | shioko, 08/12/2026 |

If a student cannot eat what is served, the parents cancel that day's lunch before the cutoff (UC-30) or send the
student with a meal from home. The parent lunch page says so, and tells parents to tell the homeroom Teacher or the
school office about an allergy.

## Reasons

- The kitchen mostly needs the total meal count; it cannot cook a separate meal for one student or act on a note.
- One place for a student's needs (the student record) instead of two (the record and a lunch profile) means nothing
  goes out of date in one place and not the other.
- A check that looks like it protects a child with an allergy, but depends on tags people may not keep up to date, is a
  safety risk. The school handles allergies in person.

## Options considered and not chosen

- **A separate lunch note per student** (kept apart from the special-support note): two places for the same fact.
- **A note on each registration day**: Parents would have to repeat it, and the kitchen still could not act on it.
- **Letting Parents and Teachers edit the note**: rejected; Office Staff keep the student record.

## What went away

| Area | Removed |
|---|---|
| Registration | The meal-type choice and the required special-diet note (Parent lunch page, `RegisterLunchBatch`). |
| Student meal profile | The `StudentMealProfiles` table, its DTOs, `GET/PUT /api/lunch/students/{id}/meal-profile`. Service Staff could edit a student's diet and allergy data there; nothing replaces it. |
| Staff adjustment | `PUT /api/Lunch/registration` (change a registration's meal type). |
| Dishes and menus | `Dish.SuitableMealTypes`, `Dish.AllergenTags`, the `MealType` column of the service-day dishes and of the weekly template items, the `mealType` filter of the dish list, the "Allergen" reference category, `AllergenCatalog`, `allergens.ts`. One menu per day and per template weekday. |
| Meal board and counts | Counts per meal type, the diet filter, allergy and conflict columns, the conflict banner, the tray's allergy panel and the "đổi món" form, per-type CSV columns and period-report columns. |
| Other screens | The meal type or allergy text on the contact book, the homeroom roster and the Teacher boarding page (now the class lunch list). |
| Messages | MSG180 and MSG185 are retired (kept in `SystemMessages.cs` as unused ids). |
| Enum | `MealType` (`Core/Enums/MealType.cs`). |

The audit actions `LunchRegistrationUpdateMealType` and `StudentMealProfileUpdate` stay as constants so old audit rows
still show a label; nothing writes them any more.

### API and DTO changes (for anyone calling the API)

- Removed endpoints: `PUT /api/Lunch/registration`, `GET` and `PUT /api/lunch/students/{studentId}/meal-profile`, the
  `mealType` query parameter of `GET /api/lunch/dishes`.
- `POST /api/Lunch/register-batch` takes `{ studentId, dates }` only.
- The meal board, headcount, period report, schedule and contact-book DTOs have no meal-type, diet, allergy, conflict
  or note fields. The board, the service-day config and the student's lunch day carry one `dishes` list instead of a
  menu per meal type. A unit test (`OVR14_LunchDtos_HaveNoMealTypeDietAllergyOrNoteFields`) fails if such a field
  comes back.

### Data (migration `SimplifyLunchToOneMeal`)

1. Deletes the service-day dishes and weekly template items that were not on the standard menu.
2. Clears the registration remarks that held a diet note; a staff restore tag (`[Khôi phục suất ăn: …]`) is kept.
3. Deletes the reference items of category "Allergen".
4. Drops the five meal-type / suitability / allergen columns and the `StudentMealProfiles` table, and makes the menu
   keys unique without a meal type.

`Down()` puts the columns back with standard defaults; the deleted data does not come back.

## What stays

Lunch service days, registration and cancellation per day before the cutoff, the daily menu (dishes, one menu),
daily counts (one number per class and in total), the monthly registration window, leave and attendance sync, and
staff corrections with a reason and an audit entry.

**Restoring a cancelled meal (UC-34) is unchanged**: before the cutoff, and after it with a reason and an audit entry
(BR-31, SSAWP-135). Only the meal-type update and the allergy note of UC-34 went away.

## Open question (not changed here)

Why do staff restore a cancelled meal after the cutoff? The SRS describes how (UC-34, BR-31), not why. The code and its
tests show it corrects automatic cancellations from attendance and leave (for example a leave that was approved and then
withdrawn). Before anyone changes restore, ask the owner of part 11 and record the reason here.

## Jira

- Built under **SSAWP-589** "Meal/Lunch workflow".
- Made obsolete or smaller by this decision, for the team to close or update: SSAWP-586, SSAWP-585, SSAWP-513,
  SSAWP-444 and the meal-type part of SSAWP-357.
