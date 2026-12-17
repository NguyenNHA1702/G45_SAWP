# The id check reads the code with the C# and TypeScript compilers

## Problem

`tools/check_user_text_ids.py` (2026-12-17_03-39) found requirement ids in user texts with hand-written regular
expressions over one line at a time. A test with planted texts showed what that misses and what it takes wrongly:

- **Missed:** a C# raw string `"""…"""` and a verbatim `@"…"` string over several lines, a template literal over
  several lines, JSX text over several lines, and a literal inside the filled-in part of an interpolated string
  (`$"Kết quả: {(ok ? "Đạt yêu cầu UC-30" : "Không")}"`).
- **Taken wrongly for a user text:** an attribute argument (`[Obsolete("… BR-77 …")]`), a string type
  (`type Mode = "… BR-90 …"`), a `console.error("… UC-56 …")` call.

## Decision

The user asked to use the real parsers instead (17/12/2026). The Python script stays the one command to run.

## What changed

- `tools/UserTextReader/` (new): a small console program on Roslyn (`Microsoft.CodeAnalysis.CSharp` 4.5.0, the
  version EF Core's design package already uses). It prints each string literal and interpolated string of the C#
  files it is given, skipping attributes, server log calls and, in `SystemMessages.cs`, everything but the message
  text. Not in `SAWP.sln`; `dotnet run` builds it on first use.
- `tools/user_text_reader.cjs` (new): the same for `.ts` and `.tsx`, with the TypeScript compiler of
  `sawp-frontend/node_modules`: string and template literals and JSX text, skipping module names, string types,
  `console` calls and, in `messages.ts`, everything but `content`.
- `tools/check_user_text_ids.py`: chooses the files, runs both readers and applies the same id rules as before
  (prefixed ids, `MSG` ids, a literal that is only a code, filled-in parts). Exit code 2 when a reader cannot run.
- `docs/dependencies.md`: a "Tools" table; `AGENTS.md`: the check needs `dotnet`, Node and `npm install`.

## Tests

- The current code: 0 findings in 351 files (about 5 s).
- Planted texts in two files: the new check found all 8 slips and none of the 5 texts that must be skipped; the old one
  found 3 of the 8 and took 3 skipped texts for slips. Planted ids in a `SystemMessages.cs` text and a `messages.ts`
  `content` were found; ids in their developer context lines were not. All files restored afterwards.

## Left open

- Texts built from parts at run time ("BR-" plus a number) cannot be seen in the source.
