# Instructions for AI coding agents

**Documents:** before writing or changing any project document (SRS, Report 4, User Guide, Final Report, test
reports, slides), read [docs/documents-status.md](docs/documents-status.md). Several documents on Drive are out of
date; do not draft or "complete" a report from a sample or from them. Tell the user to contact the document owner
named there first.

**Code:** read [docs/srs-overrides.md](docs/srs-overrides.md) before changing sign-in, accounts, guardians,
attendance or imports, and [docs/import-spec.md](docs/import-spec.md) before changing an import.

**Username:** the username is being removed: users sign in with their email address (OVR-09 in
[docs/srs-overrides.md](docs/srs-overrides.md), which lists what still uses it). Do not add new uses of `Username`
(properties, columns, form fields, import columns, lookups, messages); identify an account by its email or id.

**Email addresses:** check them only with `EmailAddressRules.IsValid` (backend, EmailValidation library)
and `isEmailFormatValid` (frontend, the browser's own email check). Never write another email regex.

**Dependencies:** before adding a package, or writing a parser or validator for a standard format, read
[docs/dependencies.md](docs/dependencies.md): prefer the platform or a proven library, and record the decision there.
The `Core` project stays without packages.

**Lunch:** the lunch system is being simplified (one standard lunch, no meal types, diets or allergy tracking). Read
[docs/lunch-simplification.md](docs/lunch-simplification.md) before any lunch change, and do not build on meal types,
meal profiles or allergen tags.

**Vietnamese text and names:** a Vietnamese letter can be stored composed ("ễ" as one character, Unicode NFC) or
decomposed ("e" plus separate accent marks, NFD); both look the same but compare as different strings in C# and
JavaScript. Read [docs/name-format.md](docs/name-format.md) and OVR-16 in [docs/srs-overrides.md](docs/srs-overrides.md)
before changing names, addresses or their checks. In short:

- Person names and addresses are converted to NFC where they enter: put `[VietnameseText]` on every new `FullName`,
  `GuardianName`, `Address` or `ResidentialArea` DTO property (a unit test fails without it), and call
  `UnicodeText.Nfc` on a new import cell that holds a name or an address.
- Never convert other fields (codes, emails, phones, usernames, passwords, tokens): NFC maps look-alike characters to
  ASCII (the Kelvin sign becomes "K"), which lets invalid input pass its check. Check them as typed.
- Matching fixed Vietnamese words in code (e.g. "Nữ", "Bố") must accept both forms: compare
  `value.Normalize(NormalizationForm.FormC)`, never the raw string. Database searches already treat both forms as equal.
- Person names: at least 2 words of Vietnamese letters, single spaces, at most 100 characters
  (`StudentValidationHelper.ValidateFullName`, frontend `validatePersonFullName`). Do not auto-format names (letter
  case, spaces, tone-mark placement).
