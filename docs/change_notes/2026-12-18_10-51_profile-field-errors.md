# Profile form: errors under each field

- **Written:** 18/12/2026, 10:51 UTC; moved to its own branch `fix/profile-field-errors` (from `main` after pull
  request #110) on 19/12/2026.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

The profile page (`/profile`, every role) checked its fields when the user pressed "Lưu thay đổi" and showed the first
problem in a toast, e.g. "Họ và tên phải gồm ít nhất họ và tên (ít nhất 2 từ)." for a one-word name. The toast
disappears after a few seconds, does not say which box is wrong, and shows only one problem at a time: a Parent with a
one-word name and an address with a "<" had to save twice to find both.

## Decision

The profile page is a form, so its errors follow the same rule as the new school year form (18/12/2026): each error is
shown under its field, and all of them at once.

## What changed

- `sawp-frontend/src/components/common/FieldError.tsx` (already on `main` with the school year form): the error line
  under a field. It has `role="alert"`, and the input points to it with `aria-describedby`, so a screen reader reads it.
- `sawp-frontend/src/pages/Auth/ProfilePage.tsx`:
  - `checkProfileFields` checks the name, the phone and, for a Parent, the address and the occupation, and returns an
    error per field. The rules and texts are the ones the page already had; an empty phone, address or occupation is
    still sent as "no change".
  - Each wrong box is marked (`aria-invalid`) with its error under it; the focus moves to the first wrong box.
  - Changing a box removes its error.
  - An error the server returns after saving is still a toast, as before: the server's answer does not name the field.

## How it was tested

- Type check and web build; lint shows the same warnings as `main`; `tools/check_user_text_ids.py` finds none.
- In the browser on a copy of the demo database (19/12/2026), as a Teacher: a one-word name shows its error under the
  name box and the stored name is unchanged; an all-capitals name is refused under the box with the suggested form.
- On 18/12/2026, as a Parent: a one-word name, a two-digit phone and a wrong address show three errors at once, with
  the focus in the name box; typing in a box removes its error.

## Left open

- The server's own refusals (e.g. a name the server finds wrong) still appear as a toast.
