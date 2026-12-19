# Requirement ids in user texts: found in the source by a script, no longer removed at run time

## Problem

`stripSpecCodes` (`utils/apiError.ts`, added 30/11/2026) removed use case and rule ids ("(BR-61)", "Theo quy định
BR-12, …") from every API message and from several texts on the screens (25 calls). It had two faults:

- It hid developer slips. AGENTS.md forbids such ids in text the user sees; with the function in place nobody saw that
  a server text still had one (three were found and fixed: `2026-12-17_03-34_rule-ids-out-of-server-texts.md`).
- It changed texts it should not touch: it turned two spaces into one and removed a space before ".,;!?", also inside
  values typed by the user that a message quotes (a class name in the class import, see
  `2026-12-17_03-14_class-import-value-kept-whole.md`).

## Decision (17/12/2026)

- The app shows every text exactly as it is: no cleaning, and no check at run time either. A check in the running app
  was tried first (a console error in development for any API text with an id) and dropped the same day: texts typed by
  users (a contact note "BR-01") may hold the same patterns, so a run-time check cannot tell a slip from data.
- The slips are found in the source code instead, by a script that reads the C# and TypeScript texts and skips
  comments.

## What changed

- `stripSpecCodes` is removed from `utils/apiError.ts`, and with it the cleaning of every API answer in
  `services/apiClient.ts`. Its calls in `AccountRequestsPage.tsx`, `ParentAccountsAdminPage.tsx`,
  `ImportClassAssignmentsModal.tsx`, `ClassImportWarnings.tsx` and `TextWithKeys.tsx` show the text as it came;
  `TextWithKeys` no longer needs marks around values.
- `tools/check_user_text_ids.py` (new, Python standard library only), run from `code/`:
  `python3 tools/check_user_text_ids.py`. It prints `file:line: <id> in <text>` for each text with a requirement id and
  exits with 1 when it finds one, 0 otherwise. It checks:
  - the string literals of every `.cs` file of `SAWP.Backend` (not tests, migrations, build output); in
    `SystemMessages.cs` only each message's text, not its code or developer context;
  - the string literals of every `.ts` / `.tsx` file of `sawp-frontend/src` and the text between JSX tags; in
    `constants/messages.ts` only the `content` lines.

  It skips comments, literals that are only a code (`"MSG48"`), filled-in parts (`{studentName}`, `${x}`,
  `{SystemMessages.MSG23.Content}`) and lines that write to the server log or name a test. An id is one of the prefixes
  UC, BR, OVR, WFL, GAP, SRS or TC with a number ("BR-61", "TC_CTB_17"), or "MSG" with a number ("MSG99").
- `AGENTS.md`: run the script before committing; it must find none; never remove ids at run time.

## Tests

- The script on the current code: 0 findings in 351 source files (comments there cite hundreds of ids). With four slips
  planted on purpose (an API text, a message of `SystemMessages.cs`, a message of `messages.ts`, text between JSX tags)
  it listed all four with their lines and exited with 1; after restoring the files, 0 again.
- The account, class import, import result and file drop screens checked in the browser; unit tests 1154/1154; web
  client type check, lint and build pass.

## Result of the first run (17/12/2026)

- No user text carries a use case, rule or decision id any more (after the three fixed on 17/12).
- MSG118's text was "{nội dung MSG45} / (Gỡ liên kết …)": a filled placeholder, but its Vietnamese key named a message
  id. Renamed the same day (`2026-12-17_03-44_unlink-guardian-placeholders-ascii.md`).
- Not covered: texts built at run time from parts (for example "BR-" + a number) and literals spread over several lines.
