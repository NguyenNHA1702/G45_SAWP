# A Parent can clear the phone in the profile

- **Written:** 18/12/2026, 09:30 UTC; moved to its own branch `fix/profile-empty-phone` (from `main` after pull request
  #111) on 19/12/2026.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

On "Hồ sơ cá nhân", a Parent who deleted the phone number and pressed "Lưu thay đổi" got the success message, but the
old number stayed: the page sent nothing for an empty box, and the server kept the old value when nothing was sent. The
same happened to the occupation. An emptied address was handled the other way round: the server would have stored an
empty address on the guardian record, which a guardian must always have (OVR-15), if the page had sent it.

Example: a Parent changes to a new SIM, empties the old number to add the new one later, and saves. The school still
sees, and calls, the old number on the roster and the attendance contact popup.

## Decision

- An emptied box means "no value" (18/12/2026). The phone is optional for every account: a Parent is always reached by
  the sign-in email too, so OVR-15 ("a phone or an email") still holds.
- The address of a guardian is required (OVR-15): an emptied address box is refused with its reason, not ignored.

## What changed

- `AuthService.UpdateProfileAsync`: `PhoneNumber` not sent (null) keeps the number, as an older web client sends nothing;
  an empty value clears it on the account, and the guardian record follows in the same save (as for any profile
  change). An empty occupation clears it. An empty address is refused with MSG01 and "Vui lòng nhập địa chỉ.".
- `ProfilePage.tsx` sends the boxes as typed (trimmed), so an empty box is sent as empty, and refuses an empty address
  before saving, with the same text, under the address box.

## How it was tested

- New unit tests in `AuthServiceTests`: an empty phone clears it on the account and the guardian record; a phone not
  sent keeps it; an empty address is refused and nothing changes; an empty occupation clears it.
- In the browser, against the API on a copy of the demo database, as parent1: an emptied address shows "Vui lòng nhập
  địa chỉ." and saves nothing; an emptied phone saves, is still empty after a reload, and the child's guardian record
  (read as Office Staff) has no phone either. The number was put back afterwards.
- On this branch (19/12/2026): all 1,202 unit tests pass; type check, web build, lint (same warnings as `main`) and
  `tools/check_user_text_ids.py`; the same browser check as parent1 on a copy of the demo database.

## Left open

- A name change by a Parent in the profile is not held to the MSG337 rule that the update import warns about (a
  guardian's name is changed only to fix a spelling mistake or typo).
