# Show / hide toggle on every password field

Date: 16/12/2026 (UTC 00:14). Clock checked against the internet (google.com `Date:` header), within a minute.

## Problem

Users could not check what they typed in a password field. A Parent setting a first password on a phone from the
activation email, for example, typed `Abc@1234` twice, got "the passwords do not match" and had no way to see which of
the two fields held the typo. Only the "change password" popup of the profile had an eye button, written three times
inside that popup, without `aria-pressed`. The sign-in page, the temporary password page and the page opened from the
emailed links (activation and reset) had none.

No requirement asks for or forbids it; it is a usability change on the existing fields. Sign-in behaviour is unchanged
(see [sign-in.md](../sign-in.md)): only how the field shows its value changed, nothing that is sent or checked.

## What changed

- **New shared component** `sawp-frontend/src/components/common/PasswordInput.tsx`. It renders the input and an eye
  button inside it on the right. It takes every input attribute (`id`, `value`, `onChange`, `autoComplete`,
  `disabled`, `aria-describedby`, `className`, `style`, ...) and passes them on unchanged; only `type` is its own.
  - Starts hidden (`type="password"`); the button switches between `password` and `text`.
  - The button is a real `<button type="button">`, so it never submits the form; it is reached with Tab and pressed
    with Enter or Space. Its `aria-label` follows the state ("Hiện mật khẩu" while hidden, "Ẩn mật khẩu" while shown),
    with `aria-pressed` and `aria-controls` pointing at the input. It is disabled with the input (e.g. while saving).
  - **Focus and caret are kept.** A mouse click cancels the mouse-down, so the focus (and a phone's on-screen keyboard)
    stays in the field. The caret or selection is saved before the switch and put back afterwards. Chrome moves the
    caret to the start once more after the new type has been drawn, so it is put back again on the next animation
    frame; without that second step the caret ended at position 0 (found while testing in the browser).
- **Styles** in `sawp-frontend/src/styles/components.css` (`.password-field`, `.password-field__input`,
  `.password-field__toggle`): the input keeps 48 px free on the right, so the text never runs under the 36 x 36 px
  button. Icon colour `--text-secondary` (7.6:1 on the white input; 3:1 is needed for an icon), `--text-primary` on
  hover, `--text-disabled` when disabled; the focus ring is the app's own `:focus-visible` ring, drawn inside the field.
- **Used on every password field** (9 fields on 4 screens):
  - `pages/Auth/LoginPage.tsx`: the sign-in password (`autocomplete="current-password"` kept);
  - `pages/Auth/ChangeTemporaryPasswordPage.tsx`: temporary, new and confirmation password;
  - `pages/Auth/SetPasswordPage.tsx`: new and confirmation password of the activation and reset links;
  - `components/auth/ChangePasswordModal.tsx`: current, new and confirmation password. Its own three show/hide states
    and buttons were removed; the inputs keep their pill style and right padding.

There is no first-administrator set-up screen in the web client (the first System Administrator password is set by
the deployment operator), so no other password field exists.

## Tests

- In the browser, on the demo database:
  - PWV_01 sign-in page: hidden at first; the button shows and hides the password, keeps the value, the focus and the
    caret (position 3 before and after); Tab reaches the button, Enter and Space switch it, the form is not
    submitted; the text area ends before the button; no sideways scroll at 360 and 320 px.
  - PWV_02 temporary password page: each of the three fields has its own toggle; axe WCAG 2.2 AA passes.
  - PWV_03 profile: the change password popup's three fields.
- The Login and Parent profile screens checked in the browser: axe finds no contrast or label problem, and nothing
  scrolls sideways at 360 and 320 px.
- `npm run lint` (warnings only, none in the changed code except an older regex escape in `ChangePasswordModal.tsx`)
  and `npm run build`: passed.

## Left open

- The change password popup still uses 14 px input text (`--type-helper`) where the UI guideline asks for 16 px
  (`--type-body`), and an older unneeded escape in its special-character regex. Both were there before and were left
  as they are.
