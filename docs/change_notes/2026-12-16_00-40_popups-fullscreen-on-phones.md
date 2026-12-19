# Popups fill the screen on phones

Date: 16/12/2026 (UTC 00:40). Clock checked against the internet (google.com `Date:` header), within a minute.
Follows [the password toggle change](2026-12-16_00-14_password-visibility-toggle.md), whose testing at phone size showed the problem.

## Problem

On a phone the popups were cards with a margin around them, pushed to the bottom of the screen, with the round icon
floating above their top edge. In the change password popup of the profile at 360 x 640:

- the popup was taller than the screen, so its bottom (the "Hủy bỏ" and "Cập nhật mật khẩu" buttons) was cut off or
  only reached by scrolling the dark overlay around it;
- the button row did not wrap: the two buttons together are wider than a 360 px phone, so "Hủy bỏ" was pushed past the
  left edge of the popup body, which hides what sticks out sideways, and showed only in part.

The user asked to make these popups fullscreen on mobile.

## What changed

- `sawp-frontend/src/styles/components.css`, the `@media (max-width: 640px)` block of the modal rules: below 640 px
  (the phone breakpoint of [ui-guidelines.md](../ui-guidelines.md)) every `GeometricModal` popup fills the whole
  screen: no overlay padding, `100dvh` high, full width, no rounded corners, border or shadow, bottom padding for the
  phone's safe area. The header with the close button stays at the top; only `.modal-content-body` scrolls.
  `!important` is needed on `max-width`, `padding` and `overflow` because `GeometricModal` sets them inline for the
  desktop popup. The floating round icon is left out on phones: it sits above the popup's top edge, which is now the
  top of the screen. Above 640 px nothing changes.
- `sawp-frontend/src/components/auth/ChangePasswordModal.tsx`: the button row wraps (`flexWrap: 'wrap'`), so on a
  narrow phone "Cập nhật mật khẩu" moves under "Hủy bỏ" instead of pushing it out of view.
- `docs/ui-guidelines.md`, rule 9 of "Small screens": popups fill the screen below 640 px; button rows in a popup wrap.

The yes/no confirmation dialogs (`ConfirmDialog`, the browser's own `<dialog>`) and the two dialogs that do not use
`GeometricModal` (`ProfileLinkModal`, `AttachmentPreviewModal`) are unchanged: they are small or already have their own
layout.

## Tests

- In the browser: as a Parent at 360 x 640 and 320 x 640 the change password popup covers the whole
  screen, its close button is fully on screen, after scrolling its body both buttons are fully visible inside the
  body, and the page does not scroll sideways; at 1280 x 800 the popup is still centred and narrower than the window.
  The other popups open as before.
- The password toggle, and Login and Parent profile at phone sizes (contrast and width): as before. `npm run build`
  passed; lint shows no new warning.
- Screenshots of the popup at 360 and 320 px were checked by eye.

## Left open

- Other popups may have button rows that do not wrap; they were not checked one by one. The fullscreen layout gives
  them the whole width of the phone, which helps, but a row wider than 328 px would still be cut. The width checks
  cover pages, not open popups.
