# Popups keep the latest search result and the first typed text

- **Written:** 13/12/2026, 15:02 UTC.
- **Branch:** `feature/update-import-guardian`, on top of `main` after PR #95. Not committed when this note was written.
- **Use case:** UC-16 (assign students to a class).

## The problems, with an example

**A late answer.** Office Staff open [Xếp thêm học sinh] and search "HS001" at once. The popup had already asked for the full list. When that
first answer was slow, it arrived after the search result and replaced it: the box said "HS001" and the table showed 25
other students.

**Lost text.** In any popup form (`GeometricModal`), the first text typed right after opening could vanish from its field,
about once in 60 to 100 tries on a busy computer. The popup notes that something was typed, so that it can ask before
discarding it. It listened with the browser's `addEventListener`, which runs before the field's own `onChange`. When a
redraw of the form was waiting at that moment, React did it in between and put the field's old, empty value back.

Both were found when the computer was busy and the answers came back slowly.

## What changed

- `AssignStudentsModal.tsx`: the effect that loads the list marks its request as outdated when the search text, page or class
  changes, or the popup closes. An outdated answer changes nothing: not the list, not the loading text, no error message.
`EContactBookPage.tsx` and `LeaveRequestPage.tsx` already work this way.
- `GeometricModal.tsx`: typing is noted by React handlers (`onInput`, `onChange`) on the popup's box, which run after the
  field's own handler and in the same redraw. Events of a popup opened from inside another one are ignored, as before. This
  covers every popup and form page that uses the component.

## How it was tested

Checked in the browser with the first answer held back (browser developer tools, network throttling): the old popup
showed the stale 25 rows, the new one shows the latest search.

The lost text is too rare for a fixed test. A temporary loop opened the popup on a slowed-down browser and filled the
search at once: the text was lost 3 times in 288 with the old code, and 0 times in 503 with the new code.

The other class, student and account screens work as before, including the question before discarding typed
input.

## Left open

The same pattern is still in two lists: `AdminRequestsManagementPage.tsx` (Office Staff) and
`AdministrativeApprovalPage.tsx` (School Board). A late answer can replace the result of a newer search or filter there.
