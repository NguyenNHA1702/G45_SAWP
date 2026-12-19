# Development-only features

Helpers that make testing and demos faster and must never reach the school's users. Each one exists only while the web
client runs in development (`npm run dev`, Vite's development server). A production build (`npm run build`) replaces
`import.meta.env.DEV` with `false`, and the bundler drops the code behind it.

## The rule

- Put every development helper behind `import.meta.env.DEV`, written out exactly like that (Vite replaces this exact
  expression; a copy in a variable of another module may not be dropped).
- Load a whole helper module with `if (import.meta.env.DEV) { void import('./dev/…') }` so that the module itself is left
  out of the production files.
- Never put a password, token or other secret in an attribute or a constant outside such a branch.
- Attributes in JSX are not inside such a branch. The one attribute of a helper, `data-dev-fill`, is removed by a build
  plugin in `vite.config.ts` (see [dev-tab-fill-fields.md](dev-tab-fill-fields.md)); a new helper attribute needs the
  same, or the helper must not use one.
- List the helper below.
- After adding one, check the production build: `npx vite build --outDir /tmp/sawp-prod` in `sawp-frontend`, then search the
  built files (`grep -r "Password@123" /tmp/sawp-prod`) to see that the helper and its data are gone.

## The helpers

| Helper | Where | What it does |
|---|---|---|
| Sample accounts on the sign-in page | `src/pages/Auth/LoginPage.tsx` (`DEMO_ACCOUNTS`, the "Tài khoản mẫu" box) | A click fills in the email and password of a seeded account. In production the list is empty and the box is not drawn, so no sample password is in the built files. |
| Tab fills an example value | `src/dev/tabFillPlaceholder.ts`, loaded from `src/main.tsx` | In an empty text box whose placeholder is an example ("Ví dụ: …", "VD: …"), Tab puts the example in (without the prefix and the trailing dots). A box can give its own value with `data-dev-fill="…"` (the contact book's link box fills a YouTube link; the class name box fills "4D") or turn it off with `data-dev-fill="off"`. Only an empty box is filled, so the next Tab moves on as usual; Shift+Tab is never changed. Each box Tab would fill shows a small Tab key icon at its right edge. A plugin in `vite.config.ts` removes the `data-dev-fill` attributes from the production build. Every field is listed in [dev-tab-fill-fields.md](dev-tab-fill-fields.md). |
| Faster server clock sync | `src/main.tsx` (`CLOCK_SYNC_INTERVAL_MS`) | Every 5 s instead of 5 min, because the development clock (`/api/dev/clock`, [dev-clock.md](dev-clock.md)) can be moved at any moment. |

The server's development clock endpoint (`/api/dev/clock`) is the server-side equivalent: it answers only when the API
runs in the Development environment ([dev-clock.md](dev-clock.md)).
