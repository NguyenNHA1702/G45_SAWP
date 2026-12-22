# Change notes

One note per change to the app (a feature, a fix, a decision that was built), written in the same change as the code.
A note gives the context that the commit message and the code cannot hold: what was wrong or missing, explained with
an example; the decision or requirement behind the change; what was changed and why that way; how it was tested; and
what was found but left open.

- **File name:** `yyyy-MM-dd_HH-mm_<short-topic>.md`, the time the note was written **in UTC**, e.g.
  `2026-12-11_14-20_past-absence-excused.md`. The names sort by date. Compare the computer's clock with the internet
  first and use the internet time when the clock is more than a minute off ("Change notes" in
  [AGENTS.md](../../AGENTS.md)); the commands are below.
- **Notes can go out of date.** Each one describes the app on the day it was written. When a note and the code, or a
  note and [srs-overrides.md](../srs-overrides.md) or another document in `docs/`, disagree, the code and those
  documents win.
- **Do not rewrite an old note to describe later work.** Write a new note for the new change. A one-line "Later:" link
  from the old note to the new one is fine.
- English. No passwords, keys or connection strings.

The rule is in [AGENTS.md](../../AGENTS.md) ("Change notes").

## Time for the file name (UTC, checked against the internet)

Bash (Linux; prints the time part of the name, and a warning when the computer's clock is more than a minute off):

```bash
# The internet time: the Date header of a large site, always in UTC (GMT)
internet_date=$(curl -sI --max-time 10 https://www.google.com | grep -i '^date:' | cut -d' ' -f2- | tr -d '\r')
# How far the computer's clock is from it, in seconds
drift_seconds=$(( $(date -u +%s) - $(date -u -d "$internet_date" +%s) ))
if [ "$drift_seconds" -gt 60 ] || [ "$drift_seconds" -lt -60 ]; then
  echo "The computer's clock is off by $drift_seconds seconds; using the internet time"
  date -u -d "$internet_date" +%Y-%m-%d_%H-%M
else
  date -u +%Y-%m-%d_%H-%M
fi
```

PowerShell (Windows):

```powershell
# The internet time: the Date header of a large site, always in UTC (GMT)
$internetDate = [DateTimeOffset]::Parse([string](Invoke-WebRequest -UseBasicParsing -Method Head -Uri https://www.google.com).Headers['Date'])
# How far the computer's clock is from it, in seconds
$driftSeconds = ([DateTimeOffset]::UtcNow - $internetDate).TotalSeconds
if ([Math]::Abs($driftSeconds) -gt 60) {
  Write-Output "The computer's clock is off by $driftSeconds seconds; using the internet time"
  $internetDate.UtcDateTime.ToString('yyyy-MM-dd_HH-mm')
} else {
  [DateTime]::UtcNow.ToString('yyyy-MM-dd_HH-mm')
}
```

Without internet, use the computer's clock only when it is synchronised (`timedatectl show -p NTPSynchronized --value`
says `yes`); otherwise ask the user for the time.

## Notes

| Date | Note | Change |
| --- | --- | --- |
| 11/12/2026 | [2026-12-11_14-20_past-absence-excused.md](2026-12-11_14-20_past-absence-excused.md) | Office Staff excuse a past absence the family reported (OVR-20); the contact note dialog closes on Esc after a save; MSG09 text of the contact note (UC-23 E2) |
| 11/12/2026 | [2026-12-11_15-24_comment-moderation-and-ui.md](2026-12-11_15-24_comment-moderation-and-ui.md) | The homeroom Teacher removes any comment of the class feed (OVR-42); MSG198 after the lunch export; two count badges with enough contrast |
| 11/12/2026 | [2026-12-11_22-22_contact-book-read-only.md](2026-12-11_22-22_contact-book-read-only.md) | Office Staff and the School Board read the contact book of every class, read only (OVR-44); only Teachers upload attachments |
| 12/12/2026 | [2026-12-12_00-51_age-warning.md](2026-12-12_00-51_age-warning.md) | A student's age is a warning that Office Staff acknowledge, never a refusal (OVR-23): student form, class assignment and both imports; the audit entries record the acknowledged warnings |
| 12/12/2026 | [2026-12-12_18-14_lunch-menu-ux.md](2026-12-12_18-14_lunch-menu-ux.md) | Bulk dish creation (`POST /api/lunch/dishes/batch`) and grouped weekly menu composer; block unlinked leave attachments, enforce `Parent` role on leave submission/upload, and remove unused queries/endpoints across Lunch, Leave and Attendance |
| 12/12/2026 | [2026-12-12_23-25_update-import-guardian.md](2026-12-12_23-25_update-import-guardian.md) | The update-students import changes the primary guardian, with refusals and two new warnings, MSG336 and MSG337 (OVR-39, OVR-52); a Parent's profile change is audited |
| 13/12/2026 | [2026-12-13_00-25_school-clock-contact-note-and-week.md](2026-12-13_00-25_school-clock-contact-note-and-week.md) | A contact note and the current contact book week follow the school clock when it is moved |
| 13/12/2026 | [2026-12-13_01-05_web-client-server-time.md](2026-12-13_01-05_web-client-server-time.md) | The web client takes the date and time from the server, so a wrong device clock or time zone no longer breaks sign-in or school dates |
| 13/12/2026 | [2026-12-13_05-24_new-import-guardian-conflicts.md](2026-12-13_05-24_new-import-guardian-conflicts.md) | New-students import refuses rows that disagree about a shared guardian, and the preview counts the guardian records |
| 13/12/2026 | [2026-12-13_09-47_admin-requests-border-simplification.md](2026-12-13_09-47_admin-requests-border-simplification.md) | Simplify borders and hard shadows (`--border-subtle`, `--shadow-soft`) across Parent, Office Staff, and School Board administrative request pages and modals; migrate `RequestHistoryModal` to `GeometricModal` |
| 13/12/2026 | [2026-12-13_10-23_guardian-contact-account-copy.md](2026-12-13_10-23_guardian-contact-account-copy.md) | A guardian's name or phone changed by the school is copied to the Parent account, so the roster shows it and the Parent's profile save no longer undoes it |
| 13/12/2026 | [2026-12-13_11-08_guardian-email-other-name-refused.md](2026-12-13_11-08_guardian-email-other-name-refused.md) | The student forms refuse a guardian email that belongs to a guardian with another name, instead of linking the child to that guardian silently (OVR-67) |
| 13/12/2026 | [2026-12-13_12-07_guardian-difference-refused.md](2026-12-13_12-07_guardian-difference-refused.md) | Any difference from the stored guardian with the same email is an error, in the student forms and the new-students import (OVR-67) |
| 13/12/2026 | [2026-12-13_15-02_class-assignment-search-race.md](2026-12-13_15-02_class-assignment-search-race.md) | The class assignment popup no longer replaces a search result with a late answer, and popups no longer lose the first typed text |
| 13/12/2026 | [2026-12-13_17-08_board-draft-url-in-list.md](2026-12-13_17-08_board-draft-url-in-list.md) | Expose staff draft `issuedDocumentUrl` and `documentContentDraft` in School Board and Office Staff list/detail endpoints while keeping unapproved drafts hidden from Parents (B10) |
| 14/12/2026 | [2026-12-14_09-03_remove-role-permissions-and-waiting-list.md](2026-12-14_09-03_remove-role-permissions-and-waiting-list.md) | Remove the role permissions (OVR-68), the monthly meal quota and the lunch waiting list (OVR-71) from the database, the API and the web client |
| 15/12/2026 | [2026-12-15_06-34_new-use-case-ids.md](2026-12-15_06-34_new-use-case-ids.md) | New use case ids (OVR-69) in comments, message contexts and docs; test names kept; the class transfer refusal shows MSG216 without an id |
| 15/12/2026 | [2026-12-15_07-08_class-import-one-mode.md](2026-12-15_07-08_class-import-one-mode.md) | Class import: one mode (the file replaces the Draft, OVR-56), ASCII sheet names "Lop" and "HocSinh" (OVR-73), values checked as typed, errors with their column, all warnings acknowledged (OVR-53) |
| 15/12/2026 | [2026-12-15_10-53_leave-takes-effect-when-sent.md](2026-12-15_10-53_leave-takes-effect-when-sent.md) | A leave request takes effect when it is sent (OVR-74): meal cancelled at once, sheet suggests Vắng không phép until approved; the request opens from the sheet and unsaved choices are kept |
| 15/12/2026 | [2026-12-15_15-47_leave-request-above-remark.md](2026-12-15_15-47_leave-request-above-remark.md) | The leave request button sits above the remark (both kept) on the attendance sheet; phone actions on their own row; desktop statuses as 2 x 2 so the contact column fits at 1280 px |
| 15/12/2026 | [2026-12-15_17-40_demo-data-refresh.md](2026-12-15_17-40_demo-data-refresh.md) | Demo data brought up to date with the API (sign-in by email, one lunch, placement, UTC times, uploaded files), menus and demo-day items for every feature; request submission dates follow the school clock |
| 16/12/2026 | [2026-12-16_00-14_password-visibility-toggle.md](2026-12-16_00-14_password-visibility-toggle.md) | Every password field has an eye button inside it on the right (shared `PasswordInput`): shows and hides the password, keeps the value, caret and focus, never submits the form |
| 16/12/2026 | [2026-12-16_00-40_popups-fullscreen-on-phones.md](2026-12-16_00-40_popups-fullscreen-on-phones.md) | On phones (below 640 px) every popup fills the screen with its header on top and its body scrolling; the change password popup's buttons wrap instead of being cut off |
| 16/12/2026 | [2026-12-16_22-52_class-import-warnings-grouped.md](2026-12-16_22-52_class-import-warnings-grouped.md) | Class import preview: age warnings grouped by their text with the number of students and the students by class (closable, scrolling), instead of one sentence per student |
| 17/12/2026 | [2026-12-17_02-08_class-import-errors-grouped.md](2026-12-17_02-08_class-import-errors-grouped.md) | Class import preview: refused rows grouped by sheet and column (closable, scrolling), and the warnings tick box shown only on a file without errors |
| 17/12/2026 | [2026-12-17_02-19_class-import-one-marked-file.md](2026-12-17_02-19_class-import-one-marked-file.md) | Class import preview: one download, the whole file with its errors marked, instead of the check-result and refused-rows files that do not fit a replace-all import |
| 17/12/2026 | [2026-12-17_02-29_import-file-drop.md](2026-12-17_02-29_import-file-drop.md) | The class, student and staff imports take a file dragged onto their file box (shared `FileDropZone`), with the same checks as a chosen file |
| 17/12/2026 | [2026-12-17_02-57_class-import-keys-and-rows.md](2026-12-17_02-57_class-import-keys-and-rows.md) | Class import preview: Sheet / column wording, file names and values styled as keys, row(s) counts, no group toggle or file picker on a text selection |
| 17/12/2026 | [2026-12-17_03-04_class-import-row-identifier.md](2026-12-17_03-04_class-import-row-identifier.md) | Class import errors: a row shows only its identifier and name, the wrong value once, long values shortened in the middle (whole value on hover), keys wrap; re-import banner text no longer split into columns |
| 17/12/2026 | [2026-12-17_03-14_class-import-value-kept-whole.md](2026-12-17_03-14_class-import-value-kept-whole.md) | Class import errors: a value is marked whole and exactly as typed (requirement ids removed only around it) |
| 17/12/2026 | [2026-12-17_03-34_rule-ids-out-of-server-texts.md](2026-12-17_03-34_rule-ids-out-of-server-texts.md) | Three server texts (contact book evaluations, Parent account reason) without the rule ids BR-61, BR-59, BR-76; the unit test no longer requires the id |
| 17/12/2026 | [2026-12-17_03-39_report-requirement-ids-instead-of-removing.md](2026-12-17_03-39_report-requirement-ids-instead-of-removing.md) | `stripSpecCodes` removed: texts are shown as sent; new `tools/check_user_text_ids.py` finds requirement ids in the C# and TypeScript texts (comments skipped) before a commit |
| 17/12/2026 | [2026-12-17_03-44_unlink-guardian-placeholders-ascii.md](2026-12-17_03-44_unlink-guardian-placeholders-ascii.md) | MSG118 and MSG341 (unlink a guardian) use ASCII placeholder keys (`{confirmQuestion}`, `{guardianName}`, `{studentName}`) on both sides |
| 17/12/2026 | [2026-12-17_05-01_imports-excel-file-wording.md](2026-12-17_05-01_imports-excel-file-wording.md) | The class, student and staff import screens say "Excel file" instead of "tệp" (76 texts) |
| 17/12/2026 | [2026-12-17_06-23_import-server-texts-excel-file.md](2026-12-17_06-23_import-server-texts-excel-file.md) | The server's import texts say "Excel file" instead of "tệp" (28 texts) |
| 17/12/2026 | [2026-12-17_06-31_id-check-reads-with-the-compilers.md](2026-12-17_06-31_id-check-reads-with-the-compilers.md) | The requirement id check reads the code with the C# and TypeScript compilers instead of regular expressions |
| 17/12/2026 | [2026-12-17_08-03_student-staff-import-grouped-messages.md](2026-12-17_08-03_student-staff-import-grouped-messages.md) | The student and staff imports group their errors, warnings and notes by column, offer one marked file, and hide the tick boxes while rows are refused |
| 17/12/2026 | [2026-12-17_09-06_import-keys-without-quotes.md](2026-12-17_09-06_import-keys-without-quotes.md) | Values shown as keys in the import previews lose their quote marks; both sides of a change are keys; groups count rows |
| 17/12/2026 | [2026-12-17_11-39_import-file-guard.md](2026-12-17_11-39_import-file-guard.md) | The imports refuse a file that unpacks to over 30 MB or has a cell over 1,000 characters, before it can exhaust the server's memory |
| 17/12/2026 | [2026-12-17_11-52_import-progress-spinner.md](2026-12-17_11-52_import-progress-spinner.md) | The imports show a turning spinner while the server reads or saves an Excel file; the app's spinners turn again |
| 17/12/2026 | [2026-12-17_12-16_import-answer-size-and-upload-message.md](2026-12-17_12-16_import-answer-size-and-upload-message.md) | Long values are quoted shortened in the import previews (worst answer 118 MB → 38.6 MB), cells at most 250 characters, and files over 5 MB get the right message |
| 17/12/2026 | [2026-12-17_12-23_import-rows-without-errors-list.md](2026-12-17_12-23_import-rows-without-errors-list.md) | The import previews no longer send the rows' older errors list (worst answer 38.6 MB → 27.4 MB) |
| 17/12/2026 | [2026-12-17_12-40_import-message-keys.md](2026-12-17_12-40_import-message-keys.md) | Import messages say where their values are (`keys`); the web client marks them without searching; the cell check skips the "Kết quả" column |
| 17/12/2026 | [2026-12-17_14-03_contrast-and-phone-width-fixes.md](2026-12-17_14-03_contrast-and-phone-width-fixes.md) | Contrast of a refused leave note and the apply-transfer button; attachment rows and lunch badges fit 320 px phones |
| 17/12/2026 | [2026-12-17_17-28_parent-header-child-pill.md](2026-12-17_17-28_parent-header-child-pill.md) | On phones the Parent's child pill shrinks and no longer slides under the notification bell |
| 18/12/2026 | [2026-12-18_00-33_earlier-import-templates-not-recognised.md](2026-12-18_00-33_earlier-import-templates-not-recognised.md) | Files of earlier student and staff templates are refused by the header check like any wrong file; no special reasons |
| 18/12/2026 | [2026-12-18_00-34_student-detail-phone-contact.md](2026-12-18_00-34_student-detail-phone-contact.md) | The student detail shows phone numbers with the shared PhoneContact (call, copy, Zalo) |
| 18/12/2026 | [2026-12-18_01-38_import-texts-sheet-column-row.md](2026-12-18_01-38_import-texts-sheet-column-row.md) | Every import text, server and web client, names the parts of a file Sheet, Column and Row |
| 18/12/2026 | [2026-12-18_03-54_request-modals-paper-copy-and-unsaved.md](2026-12-18_03-54_request-modals-paper-copy-and-unsaved.md) | Remove leftover paper-copy checkbox in `StaffReviewDocumentModal`, remove copy counts in review modals, and pass accurate `hasUnsavedInput` to `GeometricModal` in request review modals |
| 18/12/2026 | [2026-12-18_11-07_guardian-father-mother-rule.md](2026-12-18_11-07_guardian-father-mother-rule.md) | One guardian is never Bố of one student and Mẹ of another (OVR-75, MSG349), in the forms and both student imports |
| 18/12/2026 | [2026-12-18_11-17_school-year-dates-dd-mm-yyyy.md](2026-12-18_11-17_school-year-dates-dd-mm-yyyy.md) | School year form dates typed and shown as DD/MM/YYYY in any browser language; DateInput shows dd/mm/yyyy |
| 18/12/2026 | [2026-12-18_11-54_all-dates-dd-mm-yyyy-and-school-year-name.md](2026-12-18_11-54_all-dates-dd-mm-yyyy-and-school-year-name.md) | All date boxes read and show DD/MM/YYYY with their own errors; the school year name is read-only and follows its dates |
| 18/12/2026 | [2026-12-18_10-51_profile-field-errors.md](2026-12-18_10-51_profile-field-errors.md) | The profile form shows every error under its field instead of one toast |
| 18/12/2026 | [2026-12-18_09-30_profile-empty-phone.md](2026-12-18_09-30_profile-empty-phone.md) | An emptied phone or occupation box in the profile clears it (account and guardian record); an emptied address is refused |
| 18/12/2026 | [2026-12-18_03-21_roster-print-and-phone-buttons.md](2026-12-18_03-21_roster-print-and-phone-buttons.md) | Roster: "In danh sách" prints the whole class (a dead print rule blanked every print); shared phone buttons; body-size text |
| 18/12/2026 | [2026-12-18_03-39_buttons-without-feedback.md](2026-12-18_03-39_buttons-without-feedback.md) | Tabs say which one is open; Send disabled on an empty comment; search and filter reload when pressed again; Parent calendar days without a record disabled; the leave card fits 360 px |
| 18/12/2026 | [2026-12-18_12-15_demo-seeder-direct-ipv4.md](2026-12-18_12-15_demo-seeder-direct-ipv4.md) | The demo seeder connects to the API directly over IPv4 and ignores proxy settings |
| 19/12/2026 | [2026-12-19_00-49_notes-describe-checks-in-team-terms.md](2026-12-19_00-49_notes-describe-checks-in-team-terms.md) | Change notes and docs describe their checks in the team's own terms; the use case id log uses repository paths |
| 19/12/2026 | [2026-12-19_01-21_app-confirm-dialog.md](2026-12-19_01-21_app-confirm-dialog.md) | Every confirmation uses the app's dialog with a title and a named button, instead of the browser's box |
| 19/12/2026 | [2026-12-19_01-42_attendance-parent-contact.md](2026-12-19_01-42_attendance-parent-contact.md) | Attendance sheet: the name, code or avatar opens the parents' contact details; the roster opens a record from ?studentId= |
| 19/12/2026 | [2026-12-19_01-58_attendance-save-lunch-lines.md](2026-12-19_01-58_attendance-save-lunch-lines.md) | Attendance save dialog lists what the save does to lunches (leave requests, new excused absences, lunches given back) |
| 19/12/2026 | [2026-12-19_02-09_popup-fixes.md](2026-12-19_02-09_popup-fixes.md) | Attachment preview over the whole screen; one close button per popup; the leave form offers keeping the lunch only when there is one |
| 19/12/2026 | [2026-12-19_02-34_classes-school-year-address.md](2026-12-19_02-34_classes-school-year-address.md) | Classes page keeps the shown school year in the address, shows a new year after creating it, and says so for an unknown year |
| 19/12/2026 | [2026-12-19_03-17_phone-contact-everywhere.md](2026-12-19_03-17_phone-contact-everywhere.md) | The Parent dashboard and attendance page use the shared phone buttons; ContactActions removed; the attendance calendar fits 320 px |
| 19/12/2026 | [2026-12-19_04-12_dev-only-features.md](2026-12-19_04-12_dev-only-features.md) | Sample accounts and the Tab fill helper only in development; the production build strips them |
| 19/12/2026 | [2026-12-19_04-32_message-placeholder-keys.md](2026-12-19_04-32_message-placeholder-keys.md) | Placeholders the code fills are ASCII keys with one constant per message (MSG60_PLACEHOLDER_COUNT…); MessagePlaceholderTests checks them |
| 19/12/2026 | [2026-12-19_04-43_clearer-account-and-import-texts.md](2026-12-19_04-43_clearer-account-and-import-texts.md) | "Kích hoạt tài khoản ngay", clearer MSG337 and marked-file refusal texts; new guardian data conflicts guide |
| 19/12/2026 | [2026-12-19_05-04_classes-page-parts.md](2026-12-19_05-04_classes-page-parts.md) | The classes page's layout is split into components in ClassesPageParts.tsx; grade tabs say which one is chosen |
| 19/12/2026 | [2026-12-19_05-53_office-requests-table.md](2026-12-19_05-53_office-requests-table.md) | Office requests table: fixed column widths, long texts wrap or are cut after three lines; older notes describe checks in team terms |
| 20/12/2026 | [2026-12-20_00-51_dev-tab-fill-free-text.md](2026-12-20_00-51_dev-tab-fill-free-text.md) | Development only: Tab fills every free-text box (48 more boxes with a data-dev-fill value) |
| 20/12/2026 | [2026-12-20_01-44_remove-jwt-middleware.md](2026-12-20_01-44_remove-jwt-middleware.md) | JwtMiddleware removed: never registered, and it trusted unchecked tokens (backlog B25) |
| 20/12/2026 | [2026-12-20_03-26_remove-data-scope-filter.md](2026-12-20_03-26_remove-data-scope-filter.md) | DataScopeFilter removed: an empty, never-used filter (backlog B19); the guide lists PasswordChangeGate |
| 20/12/2026 | [2026-12-20_04-26_demo-file-generators.md](2026-12-20_04-26_demo-file-generators.md) | The scripts that make the demo files (import Excel files and attachments) are in docs/demo |
| 20/12/2026 | [2026-12-20_05-31_demo-class-1d-full.md](2026-12-20_05-31_demo-class-1d-full.md) | Demo data: a full grade 1 class 1D (35 of 35) with its own homeroom teacher; other students keep their codes |
| 20/12/2026 | [2026-12-20_07-37_class-posts-query-split.md](2026-12-20_07-37_class-posts-query-split.md) | Split `GetClassPostsAsync` into flat projected queries to eliminate the `Attachments x Comments x Reactions` Cartesian explosion and avoid fetching `Users.PasswordHash` and unused columns |
| 20/12/2026 | [2026-12-20_07-38_transfer-effective-date-note-and-action-button.md](2026-12-20_07-38_transfer-effective-date-note-and-action-button.md) | Keep Office Staff's proposed effective date fixed in the Board decision note; keep the locked "Chờ hiệu lực" button inside the Actions column with clear disabled styling |
| 20/12/2026 | [2026-12-20_07-40_fix-multi-collection-ef-queries.md](2026-12-20_07-40_fix-multi-collection-ef-queries.md) | Fix remaining multi-collection EF Core queries (`AuthService.GetProfileAsync`, `LunchService.NotifyLunchRegistrationWindowAsync`, `EContactBookService.UpdateClassPostAsync`, `AccountRequestService`, `AdminService.DeleteUserAsync`) |
| 20/12/2026 | [2026-12-20_07-50_long-confirm-and-name-labels.md](2026-12-20_07-50_long-confirm-and-name-labels.md) | Confirm dialogs keep their title and buttons in view with a long list; attendance name buttons pass label-in-name |
| 21/12/2026 | [2026-12-21_16-04_parent-lunch-sticky-bar.md](2026-12-21_16-04_parent-lunch-sticky-bar.md) | Parent lunch page: compact top rule badges, full rule card moved below the list, one calendar-header select button and a single sticky bottom bar for monthly registration |
| 22/12/2026 | [2026-12-22_06-24_remove-legacy-process-request.md](2026-12-22_06-24_remove-legacy-process-request.md) | Remove unused legacy `ProcessRequestAsync` / `ProcessRequestDto` (backlog B13) and align `RequestWorkflowEngineTests` with active workflow endpoints and pagination |
| 22/12/2026 | [2026-12-22_14-14_admin-requests-ui-validation.md](2026-12-22_14-14_admin-requests-ui-validation.md) | Replace English HTML5 validation tooltips with Vietnamese inline errors/toasts across request forms/modals, prioritize `errors[0]` in transfer error toasts, show parent transfer reason for School Board, and toast on official document download |
| 22/12/2026 | [2026-12-22_16-22_class-transfer-effective-date-school-year-bounds.md](2026-12-22_16-22_class-transfer-effective-date-school-year-bounds.md) | Restrict class transfer effective dates to active school year `[max(today, StartDate), EndDate]` in `RequestWorkflowEngine` and Parent/Staff/Board UI pickers and handlers |
| 22/12/2026 | [2026-12-22_21-55_demo-seed-default-off-full-month-lunch.md](2026-12-22_21-55_demo-seed-default-off-full-month-lunch.md) | C# demo seed off by default in Development; the demo seeder registers the children of parent1 for lunch in the whole demo month; demo phone numbers are only the team's four |
| 22/12/2026 | [2026-12-22_22-52_demo-seeder-parallel-requests.md](2026-12-22_22-52_demo-seeder-parallel-requests.md) | Demo seeder sends independent requests 8 at a time (186 s to 73 s); new option `--parallel` |
