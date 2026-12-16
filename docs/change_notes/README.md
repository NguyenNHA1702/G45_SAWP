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
