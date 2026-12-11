# Instructions for AI coding agents

**Documents:** before writing or changing any project document (SRS, Report 4, User Guide, Final Report, test
reports, slides), read [docs/documents-status.md](docs/documents-status.md). Several documents on Drive are out of
date; do not draft or "complete" a report from a sample or from them. Tell the user to contact the document owner
named there first.

**Code:** read [docs/srs-overrides.md](docs/srs-overrides.md) before changing sign-in, accounts, guardians,
attendance or imports, and [docs/import-spec.md](docs/import-spec.md) before changing an import.

**No requirement or message ids in user-facing text:** never put a use case, rule, decision or message id (`UC-53`,
`BR-80`, `OVR-24`, `MSG65`, …) in text the user sees: UI labels, toasts, dialogs, API error messages, import result
texts and generated files. Code comments, test names and docs may cite them. When you change code whose user-facing
text still carries such an id, remove the id in the same change and update the tests that check the text.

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
