# Dependencies and "use an existing solution" decisions

Why SAWP uses each third-party library, and the checks it hands to a library or to the platform instead of writing
its own code. Read this before adding a package or writing a parser or validator for a standard format (email, phone,
dates, Unicode, Excel, …).

## Rules for a new dependency

- Prefer what the platform already has (.NET base library, the browser). Add a package only when that is missing or
  wrong for our case, never for a single small helper.
- The `Core` project has no package references (Figure 1.1.3 of Report 4, `docs/DEVELOPER_GUIDE.md`): put code that
  needs a package in Services or Infrastructure, as the email check is.
- A package must be widely used, maintained, and under a permissive licence (MIT, Apache-2.0, BSD).
- Add it to the project that needs it, and add a row to the tables below and, for a check SAWP relies on, a decision
  entry: what it does, the version, the licence, why it was chosen, and what was rejected.
- No Docker or other containers, for building, running or testing.

## Backend (`SAWP.Backend`)

| Package | Version | Project | Used for |
| --- | --- | --- | --- |
| EmailValidation | 1.4.0 | Services | Email address format check (`EmailAddressRules.IsValid`), see [Email addresses](#email-addresses) |
| ClosedXML | 0.104.2 | Services | Reading and writing the Excel import and export files |
| BCrypt.Net-Next | 4.2.0 | Services, Infrastructure | Password hashing |
| MailKit | 4.18.1 | Infrastructure | Sending email over SMTP (`EmailService`) |
| Microsoft.EntityFrameworkCore.SqlServer / .Design | 8.0.13 | Infrastructure, API | Data access, code-first migrations |
| YamlDotNet | 18.1.0 | Infrastructure | Reading the demo seed data (`DemoSeedData`) |
| Microsoft.AspNetCore.Authentication.JwtBearer | 8.0.13 | API | Sign-in tokens |
| Swashbuckle.AspNetCore, Microsoft.AspNetCore.OpenApi | 6.6.2, 8.0.13 | API | Swagger / OpenAPI page |

## Tools (`tools/`)

Not part of the app: not in `SAWP.sln`, never deployed.

| Package | Version | Project | Used for |
| --- | --- | --- | --- |
| Microsoft.CodeAnalysis.CSharp (Roslyn, MIT) | 4.5.0 | `tools/UserTextReader` | Reading C# texts for `tools/check_user_text_ids.py`; the same version EF Core's design package already brings into the API |
| typescript (the web client's own dev dependency) | as in `sawp-frontend/package.json` | `tools/user_text_reader.cjs` | Reading TypeScript texts for the same check; no package added |

The id check first read the source with regular expressions, which missed texts over several lines (raw and verbatim
C# strings, template literals, JSX text) and took attributes and log calls for texts. The compilers' own syntax trees
read the code as the compilers do, so the check parses with them instead of writing its own parser.

## Demo scripts (`docs/demo`, Python 3)

Not part of the app: run by hand to seed a demo database or make demo files. Install with
`pip install pyyaml openpyxl pillow`.

| Package or program | Version (tested) | Used by | Used for |
| --- | --- | --- | --- |
| PyYAML (MIT) | 6.0 | `seed_demo_via_api.py` | Reading `demo-data.yaml` |
| openpyxl (MIT) | 3.1 | `make_import_xlsx.py`, `make_demo_files.py` | Writing the Excel import files and their "Expected" sheet |
| Pillow (MIT-CMU) | 11.3 | `make_demo_files.py` | Drawing the sample JPG and PNG documents and turning them into PDFs |
| LibreOffice (MPL-2.0), optional | 24.2 | `make_demo_files.py` | Converting the samples to `.doc` and `.xls`; without it those two files are skipped |
| DejaVu fonts (free licence) | system package | `make_demo_files.py` | Vietnamese text in the sample documents |

The scripts call the API with Python's own `urllib`, so no HTTP package is needed.

## Frontend (`sawp-frontend`)

| Package | Used for |
| --- | --- |
| react, react-dom | User interface |
| react-router | Pages and navigation |
| axios | Calls to the API |
| react-hot-toast | Toast messages |
| lucide-react | Icons |

No validation library: the frontend checks are quick feedback while typing, and the backend has the final word.

## Decisions

### Email addresses

Decided 08/12/2026.

- **Backend:** `EmailAddressRules.IsValid` (Services project) calls `EmailValidator.Validate(address, allowTopLevelDomains:
  false, allowInternational: false)` from the **EmailValidation** package (MIT; by Jeffrey Stedfast, the author of
  MailKit and MimeKit; no further dependencies on .NET 8). It follows RFC 5321 / 5322 and refuses letters outside ASCII
  and one-word domains (`user@localhost`).
- **SAWP policy on top of it**, as plain checks in the same function: at most 254 characters (the SMTP path limit), no
  quoted local part (`"a b"@example.com`) and no IP address as the domain (`user@[127.0.0.1]`). Both are valid in the
  RFC, but no school or personal mailbox uses them.
- **Frontend:** `isEmailFormatValid` in `src/utils/validation.ts` asks the browser, with the rule it uses for
  `<input type="email">` (HTML standard, "valid e-mail address"), and also requires a dot in the domain, as the backend
  does. Every email check in the frontend uses it.
- **Rejected:**
  - our own regular expressions and label-by-label rules: hard to read, and they missed cases;
  - `System.Net.Mail.MailAddress`: a mail-header parser, not a validator (it accepts display names and comments);
  - the `[EmailAddress]` attribute: it only checks for one "@" that is not at either end;
  - an npm package (e.g. validator.js) for one function, when the browser already has the check.
- **Limit:** a format check cannot tell whether the mailbox exists or belongs to the person. The activation email
  (BR-63) proves that.
- Never write another email regex; call these two functions.

### Address ranges of trusted proxies

Decided 11/12/2026 (`Core/Configuration/ReverseProxyOptions.cs`, README "Running behind Cloudflare").

- The ranges in `ReverseProxy:CloudflareNetworks` and `ReverseProxy:TrustedNetworks` (CIDR form, `104.16.0.0/13`,
  `2400:cb00::/32`) are read with the built-in `System.Net.IPNetwork.TryParse` (.NET 8). No library is needed.
- **SAWP check on top of it:** the address before the slash must be the first address of its range. .NET 8 refuses
  `10.0.0.5/8`, but newer .NET versions round it down to `10.0.0.0/8` without a word, which would trust far more
  proxies than meant; the plain check keeps the same answer on every version.
- **Rejected:** our own parser (the platform already reads the format); downloading Cloudflare's list at start-up
  (the API would need internet access to start and would trust whatever it downloaded).

### Vietnamese text: composed and decomposed forms

Decided 08/12/2026 (OVR-16, details in [name-format.md](name-format.md) and `Core/Common/UnicodeText.cs`).

- Names and addresses are converted to the composed Unicode form (NFC) with the built-in `string.Normalize` (.NET) and
  `String.prototype.normalize` (browser). No library is needed.
- Searching needs no conversion: the database collation (`SQL_Latin1_General_CP1_CI_AS`) already treats both forms as
  equal.
