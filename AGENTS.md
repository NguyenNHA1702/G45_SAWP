# Instructions for AI coding agents

**Documents:** before writing or changing any project document (SRS, Report 4, User Guide, Final Report, test
reports, slides), read [docs/documents-status.md](docs/documents-status.md). Several documents on Drive are out of
date; do not draft or "complete" a report from a sample or from them. Tell the user to contact the document owner
named there first.

**Code:** read [docs/srs-overrides.md](docs/srs-overrides.md) before changing sign-in, accounts, guardians,
attendance or imports, and [docs/import-spec.md](docs/import-spec.md) before changing an import.

**Open work:** [docs/requirements-gaps.md](docs/requirements-gaps.md) lists what the app still has to build for the SRS,
and [docs/cleanup-backlog.md](docs/cleanup-backlog.md) lists unused code that can be removed. Take one item per change,
check the code again first (another change may have closed it), and set the item's status in that file.

**Dates and time of day:** read [docs/dev-clock.md](docs/dev-clock.md) before writing or testing anything that depends
on "today" or the time (cutoffs, deadlines, attendance, school weeks). The server takes them from `ISchoolClock`, the web
client from `schoolNow()` / `serverNow()` (never from the device), and a running API's clock is moved with `/api/dev/clock` (Development only); no faked computer
time is needed.

**Change notes:** every change to the app (a feature, a fix, a decision that gets built) adds a dated note to
[docs/change_notes/](docs/change_notes/README.md) in the same change: `yyyy-MM-dd_HH-mm_<short-topic>.md` (UTC), plus a
row in that folder's README. Write it for a reader who was not there: the problem, with an example; the decision or
requirement behind it (OVR-xx, use case, rule, message); what changed and why that way (files, behaviour, message
texts); how it was tested; and what was found but left open. The app is built largely with AI agents, so this context
is lost unless it is written down. A note records the day it was written and can go out of date: the code and the other
documents in `docs/` win, and later work gets a new note instead of a rewritten old one.
The time in the file name is **UTC** and must be right. A computer's clock can be far off (time sync turned off, a
hardware clock set to local time), so compare it with the internet every time before naming the file:

1. Read the internet time: the `Date:` header of a large site, e.g. `curl -sI https://www.google.com` (always UTC). If
   in doubt, check a second site (https://www.cloudflare.com).
2. Compare it with the computer's clock, `date -u`.
3. **Within a minute:** take the name from the computer's clock, `date -u +%Y-%m-%d_%H-%M`.
4. **More than a minute apart:** the computer's clock has drifted. Use the internet time for the name, and tell the
   user how far off the clock is (they can turn time sync on: `sudo timedatectl set-ntp true`, Windows
   `w32tm /resync`).
5. **No internet:** use the computer's clock only when `timedatectl show -p NTPSynchronized --value` says `yes`;
   otherwise ask the user for the time. Never take the name from local time.

[docs/change_notes/README.md](docs/change_notes/README.md) has the commands (bash and PowerShell).

**No requirement or message ids in user-facing text:** never put a use case, rule, decision or message id (`UC-54`,
`BR-80`, `OVR-24`, `MSG65`, …) in text the user sees: UI labels, toasts, dialogs, API error messages, import result
texts and generated files. Code comments, test names and docs may cite them. When you change code whose user-facing
text still carries such an id, remove the id in the same change and update the tests that check the text.
Before committing, run `python3 tools/check_user_text_ids.py` from the repository root: it lists every C# and TypeScript
text with such an id (comments skipped; it reads the code with the C# and TypeScript compilers, so it needs `dotnet`, Node and
`npm install` in `sawp-frontend`) and must find none. Never remove ids at run time: the app shows texts as they are,
because text typed by users may look like an id.

**Placeholder keys are ASCII:** a placeholder that code fills in (`{...}` in `SystemMessages.cs`, `messages.ts` or
any other text template) is named in ASCII lowerCamelCase: `{studentName}`, `{className}`, `{count}`, `{grade}`. Never a
Vietnamese or other non-ASCII key such as `{họ tên}` or `{số lượng}`: a key the code replaces must match byte for byte,
and a Vietnamese letter can be stored in two forms that look the same (see "Vietnamese text and names"), so the replace
can silently fail and show the raw key to the user.

- The SRS writes its placeholders in Vietnamese for the reader. The text in the code is the SRS text with each
  placeholder renamed to its ASCII key; every other character stays exactly as in the SRS, so the user sees the same
  words. Name the SRS placeholder of each key in the message's comment, e.g. `{studentName}` = SRS `{họ tên}`.
- Write each key once per message, as a constant named after the message: `MSG60_PLACEHOLDER_COUNT`. Two messages that
  both have `{count}` still get one constant each (`MSG60_PLACEHOLDER_COUNT`, `MSG325_PLACEHOLDER_COUNT`), because one
  message's keys may change without the other's. Build the text from the constant and fill it with the same constant,
  never with a `"{count}"` literal. For example, for a message "Created {count} parent accounts.":

  ```csharp
  // SAWP.Backend/Core/Constants/SystemMessages.cs, next to the message
  public const string MSG60_PLACEHOLDER_COUNT = "{count}";
  public static readonly SystemMessage MSG60 = new("MSG60", "Toast (Success)", "Parent accounts created",
      $"Created {MSG60_PLACEHOLDER_COUNT} parent accounts.");

  // SAWP.Backend/Services/Implementations/AccountRequestService.cs, where the message is filled
  var text = SystemMessages.MSG60.Content.Replace(SystemMessages.MSG60_PLACEHOLDER_COUNT, created.ToString());
  ```

  ```ts
  // sawp-frontend/src/constants/messages.ts, above SYSTEM_MESSAGES
  export const MSG60_PLACEHOLDER_COUNT = '{count}';
  //   MSG60: { ..., content: `Created ${MSG60_PLACEHOLDER_COUNT} parent accounts.` },

  // e.g. sawp-frontend/src/pages/OfficeStaffPortal/AccountRequestsPage.tsx, where the message is filled
  const text = SYSTEM_MESSAGES.MSG60.content.replace(MSG60_PLACEHOLDER_COUNT, String(created));
  ```

  The unit test `MessagePlaceholderTests` fails when a message text has an ASCII `{key}` without such a constant, or a
  constant names a message whose text does not have its key.
- Fill a placeholder by its ASCII key only; a placeholder left unfilled in a shown text is a bug.
- Existing Vietnamese keys: whoever changes a message, or the code that fills it, renames its keys in the same change,
  on both sides (backend and frontend) and in the tests that check the text.

**Sign-in:** read [docs/sign-in.md](docs/sign-in.md) before changing the login, the password pages or the emailed
links: the password is checked before the account status, every MSG02 takes the same time, and sign-ins, refused
password changes, "forgot password" requests and refused links are written to the audit log.

**Username:** there is none. Users sign in with their email address (OVR-09 in
[docs/srs-overrides.md](docs/srs-overrides.md)); the `Users.Username` column was dropped (migration `RemoveUsername`).
Do not bring a username back (properties, columns, form fields, import columns, lookups, messages); identify an account
by its email or id. `Smtp:Username` is the mail server's login, not a user's.

**Email addresses:** check them only with `EmailAddressRules.IsValid` (backend, EmailValidation library)
and `isEmailFormatValid` (frontend, the browser's own email check). Never write another email regex.

**Dependencies:** before adding a package, or writing a parser or validator for a standard format, read
[docs/dependencies.md](docs/dependencies.md): prefer the platform or a proven library, and record the decision there.
The `Core` project stays without packages.

**Lunch:** there is one standard lunch for every registered student (OVR-14 in
[docs/srs-overrides.md](docs/srs-overrides.md), built under SSAWP-589). Read
[docs/lunch-simplification.md](docs/lunch-simplification.md) before any lunch change. Never add meal types, diets,
meal profiles, allergen tags, allergy checks or a note on a lunch screen. A student's allergy, diet or other need is
the special-support note of the student record (Office Staff keep it; the homeroom Teacher reads it on the roster).

**UI text sizes, colours and small screens:** whoever changes a screen's UI code makes that screen follow
[docs/ui-guidelines.md](docs/ui-guidelines.md) in the same change: role tokens (`--type-*`, `--text-*`) only, no raw
`px`/`rem` font sizes or hex text colours in components, WCAG 2.2 AA contrast, nothing below 12 px. Each screen
has a size tier (table "Supported screen sizes" in the guideline): phone screens (sign-in, Parent portal, Teacher daily
screens) work at 360 x 640 and still fit at 320 px; the meal board at 768 x 1024; Office, Board and Admin screens at
1024 x 768. No tier may scroll sideways: `minmax(0, 1fr)` grid columns, wrapping flex rows, no fixed width above
320 px outside a scroll box, wide tables in their own scroll box (or as cards on phone screens), long emails and codes
wrapped. Large forms are pages and popups never close on an outside click. Check each changed screen as the guideline's
"How the rule is checked" says (Lighthouse or axe, and the device toolbar at its tier size).

**Vietnamese text and names:** a Vietnamese letter can be stored composed ("ễ" as one character, Unicode NFC) or
decomposed ("e" plus separate accent marks, NFD); both look the same but compare as different strings in C# and
JavaScript. Read [docs/name-format.md](docs/name-format.md) and OVR-16 in [docs/srs-overrides.md](docs/srs-overrides.md)
before changing names, addresses or their checks. In short:

- Person names and addresses are converted to NFC where they enter: put `[VietnameseText]` on every new `FullName`,
  `GuardianName`, `Address` or `ResidentialArea` DTO property (a unit test fails without it), and call
  `UnicodeText.Nfc` on a new import cell that holds a name or an address.
- Never convert other fields (codes, emails, phones, passwords, tokens): NFC maps look-alike characters to
  ASCII (the Kelvin sign becomes "K"), which lets invalid input pass its check. Check them as typed.
- Matching fixed Vietnamese words in code (e.g. "Nữ", "Bố") must accept both forms: compare
  `value.Normalize(NormalizationForm.FormC)`, never the raw string. Database searches already treat both forms as equal.
- Person names: at least 2 words of Vietnamese letters, single spaces, at most 100 characters
  (`StudentValidationHelper.ValidateFullName`, frontend `validatePersonFullName`). This holds for every person name
  (student, guardian, staff, own profile, first admin): call both checks on any new form, import or API field that
  takes a name, and store it trimmed only. Do not auto-format names (letter
  case, spaces, tone-mark placement). Letter case (OVR-17): each word starts with a capital; a wrong name is refused
  with the suggested form, and a new name field gets `NameCaseHint`, which puts the suggestion in only on a click.
