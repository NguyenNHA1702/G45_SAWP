# Development-only features: sample accounts and Tab fill stay out of production

- **Written:** 19/12/2026, 04:12 UTC. The change was made on 18/12/2026 (notes `2026-12-18_03-24` and
  `2026-12-18_08-58`, together with other changes) and moved to its own branch `feature/dev-only-features` (from `main`
  after pull request #118).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

- The sign-in page showed the "Tài khoản mẫu" box with seven seeded accounts and their password in every build, so a
  production build shipped the sample password to the school's users.
- Testers type the same sample data again and again: a YouTube link in the contact book, a class name, an example
  address.

## Requirement

Strip development features from the production build, e.g. the quick sign-in of the login screen; in development, Tab
fills an empty box with its example value (the contact book's link box with
https://www.youtube.com/watch?v=uMqx8NNT4xY), after which Tab works as usual (18/12/2026).

## What changed

- **Sample accounts (`pages/Auth/LoginPage.tsx`):** the account list is empty and the box is not drawn unless
  `import.meta.env.DEV` is true, so `npm run build` leaves out both. The email box's example is
  "vd: ten.ban@truong.edu.vn" (no seeded account), and the helper below is off for it, as for the forgot-password email
  box.
- **Tab fill (new `src/dev/tabFillPlaceholder.ts`, loaded from `src/main.tsx` only when `import.meta.env.DEV`):** in an
  empty text box whose placeholder is an example ("Ví dụ: …", "VD: …"), Tab puts the example in; a box can give its own
  value with `data-dev-fill="…"` (the contact book's link box: a YouTube link; the class name box: "4D") or turn the
  helper off with `data-dev-fill="off"`. Only an empty box is filled, so the next Tab moves on; Shift+Tab is never
  changed. Each box Tab would fill shows a small Tab key icon.
- **Build (`vite.config.ts`, plugin `sawp-strip-dev-fill-attributes`):** `vite build` removes the `data-dev-fill`
  attributes from the `.tsx` files before the JSX is compiled, and stops the build if the text is still in its output.
- **Docs:** new `docs/dev-only-features.md` (the rule for any development helper and the list of helpers) and
  `docs/dev-tab-fill-fields.md` (every box with a Tab value).

## How it was checked

- Type check passes; lint shows the same warnings as `main`; `tools/check_user_text_ids.py` finds none.
- A production build (`npx vite build --outDir …`) was searched: no sample password, no sample account email, no
  `data-dev-fill`, no Tab helper and no YouTube link of the helper; only the style sheet keeps the class name of the
  sample account box.
- In the browser on a copy of the demo database: with the production build, the sign-in page has no sample accounts and
  Tab leaves the contact book's link box empty; with Vite's development server, the sample accounts show, Tab leaves the
  sign-in email empty, and in the contact book's link box the first Tab fills the YouTube link and keeps the focus, the
  next one moves on.

## Left open

- None.
