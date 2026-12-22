# SAWP - School Administrative & Welfare Platform

**Capstone Project:** SEP490 - Group 45  
**Topic:** Primary School Administrative and Boarding Welfare Management Platform  
**Live Demo / Repository Reference:** [https://github.com/NguyenNHA1702/SAWP-Demo](https://github.com/NguyenNHA1702/SAWP-Demo)  
**Detailed Developer Documentation:** See [docs/DEVELOPER_GUIDE.md](docs/DEVELOPER_GUIDE.md)  
**UI/UX & Mobile Guidelines (For Developers & AI Agents):** Before modifying any frontend UI, read [docs/UI_IMPROVEMENT_PLAN.md](docs/UI_IMPROVEMENT_PLAN.md) (keep the Playful Geometric theme, follow the calm border/contrast & mandatory **Mobile-Friendly UI** rules, and update the `[x]` checklist for your Workflow).

---

> **Writing a report or other project document?** Read [docs/documents-status.md](docs/documents-status.md) first:
> several documents on Drive are out of date, and document work starts by contacting the document owner.

## 1. Project Overview

**SAWP (School Administrative and Welfare Platform)** is a specialized school administrative prototype designed for primary schools. It streamlines daily educational administration, boarding lunch service management, class schedules, attendance tracking, and school administrative requests (leave requests, class transfer requests, official document issuance) between parents, teachers, office staff, service staff, and the school board.

### Core Portals & Actors
1. **Parent Portal:** Track student attendance, submit leave requests, register/cancel school lunches, view announcements.
2. **Teacher Portal:** Manage class roster, perform daily attendance, verify leave requests, check homeroom timetable.
3. **Office Staff Portal (Giáo vụ):** Manage student/guardian profiles, handle grade assignments, import data via Excel, process document requests.
4. **Service Staff Portal (Bếp / Bán trú):** Monitor daily lunch counts, track special diets, finalize daily meal reports before cutoff times.
5. **School Board Portal (Ban Giám hiệu):** Executive dashboards, overview analytics (attendance, boarding welfare), approval of class transfers.
6. **System Admin Portal:** User account provisioning, role-based access control (RBAC), and immutable security audit logs.

---

## 2. Architecture & Tech Stack

### Backend
- **Framework:** ASP.NET Core 8 Web API (.NET 8.0 LTS)
- **Database & ORM:** Microsoft SQL Server (LocalDB / Express), Entity Framework Core 8 (Code-First)
- **Architecture Pattern:** Clean / Onion Architecture with Contract-First separation:
  - `Core`: Domain Entities, Enums, DTOs, Repository & UnitOfWork Interfaces (Zero external dependencies).
  - `Services`: Business Logic Service Interfaces & Implementations, Excel Importers (`ClosedXML`), email address check (`EmailValidation`).
  - `Infrastructure`: EF Core `ApplicationDbContext`, Fluent API Configurations, Repositories, Migrations, External Integrations (`MailKit`, File Storage).
  - `API`: ASP.NET Core Controllers, Custom Middlewares (JWT, Exception Handling, Data Scope Filter), Swagger OpenAPI, and DI Composition Root.

Why each library is used, and the checks left to a library or the platform instead of our own code (email
addresses, Vietnamese text): [docs/dependencies.md](docs/dependencies.md).

### Frontend
- **Framework:** React 19, TypeScript, Vite
- **HTTP Client:** Axios with centralized interceptors (Bearer token handling)
- **Icons:** Lucide React
- **Design System:** Playful Geometric (Memphis Modern Pop style tailored for primary educational platforms)
- **UI Improvement & Mobile Plan (AI/Dev Note):** See [docs/UI_IMPROVEMENT_PLAN.md](docs/UI_IMPROVEMENT_PLAN.md) — **Part 1**, **WF 2**, and **WF 6** are completed (`[x]`); owners/AI agents working on **WF 1, WF 3, WF 4, WF 5** must follow the Mobile-Friendly UI rules and mark their items `[x]` after verifying `npm run lint` and `npm run build`.

---

## 3. Getting Started

### Prerequisites
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or higher
- [Node.js](https://nodejs.org/) (v18+ or v20+) and `npm`
- Microsoft SQL Server LocalDB (`(localdb)\mssqllocaldb`) or SQL Server Express
- [MailHog](https://github.com/mailhog/MailHog) – local SMTP server that catches outgoing email (see [Email (MailHog)](#email-mailhog))

### Local Configuration (`appsettings`)

Configuration files live in `SAWP.Backend/API/`:

| File | Tracked by Git? | Purpose |
|------|-----------------|---------|
| `appsettings.json` | Yes | Shared base/default settings. **Do not edit it for your machine.** |
| `appsettings.Development.json` | Yes | Shared settings for the Development environment. **Do not edit it for your machine.** |
| `appsettings.Local.example.json` | Yes | Template for your personal overrides. |
| `appsettings.Local.json` | **No** (git-ignored) | Your own machine-specific overrides (e.g. connection string). Optional. |

Files are loaded in this order, and later files override earlier ones key by key:
`appsettings.json` -> `appsettings.Development.json` -> `appsettings.Local.json`
(the launch profiles set `ASPNETCORE_ENVIRONMENT=Development`; the last file is added in `Program.cs`). Put only the keys you need to change in `appsettings.Local.json`. Because it is git-ignored, `git status` stays clean and pulls never touch it.

**First-time setup:**
```bash
cd SAWP.Backend/API
cp appsettings.Local.example.json appsettings.Local.json
```
Then edit `appsettings.Local.json` to match your local SQL Server, e.g. LocalDB `(localdb)\mssqllocaldb`, or Docker/Express with your own `User Id`/`Password`. Never commit real passwords or production keys.

**Rules for the team:**
- Only change `appsettings.json` / `appsettings.Development.json` when a setting must change for **everyone**, and commit it.
- If you add a setting that people commonly override, add it to `appsettings.Local.example.json` too.
- If you previously edited `appsettings.Development.json` for your machine, move those edits into `appsettings.Local.json`, then run `git checkout -- SAWP.Backend/API/appsettings.Development.json` to discard them before pulling.

### Backend Setup
```bash
# Navigate to Backend folder
cd SAWP.Backend

# Restore dependencies & build solution
dotnet restore
dotnet build

# Apply database migrations to SQL Server LocalDB
dotnet ef database update --project Infrastructure --startup-project API

# Run Web API
dotnet run --project API
```
- Swagger UI will be available at: `http://localhost:5299/swagger` (or the configured port). It is published only in
  Development, or where `Swagger:Enabled` is `true` (e.g. a demo server), so a production server does not show its API list.

### Email (MailHog)

In Development the backend sends all email to MailHog, which keeps it in memory and shows it in a web inbox.
Nothing reaches real recipients. The settings are in `appsettings.Development.json` (`Smtp` section:
`localhost:1025`, no TLS, no login). Run MailHog natively; do not use Docker for it.

1. Download the binary for your OS from the [MailHog v1.0.1 release](https://github.com/mailhog/MailHog/releases/tag/v1.0.1):
   - Windows: `MailHog_windows_amd64.exe`
   - Linux: `MailHog_linux_amd64` (then `chmod +x MailHog_linux_amd64`)
   - macOS: `brew install mailhog`
2. Start it before running the API (no arguments needed):
   ```bash
   ./MailHog_linux_amd64
   ```
   SMTP listens on port `1025`, the web inbox on port `8025`.
3. Open `http://localhost:8025` to read the emails the API sent.

Activation and password recovery emails (UC-06) contain a link to the web client. The link uses the address the
user is on (the request's `Origin`, `X-Forwarded-Host` or `Host`) only if it is listed in
`AccountLinks:FrontendOrigins`; otherwise the first entry (`http://localhost:5173` in `appsettings.Development.json`).
A request can name any host, so an unlisted address is never put in a link (password-reset poisoning). New staff accounts
start in Pending Activation without a password: open the activation email in MailHog to set the first password.
The demo accounts seeded in Development keep `Password@123`.

If MailHog is not running, "Quên mật khẩu" answers MSG59 ("Không thể gửi email lúc này...") and new accounts
are created without their activation email; the holder can request a new link later from "Quên mật khẩu".
To send through a real SMTP server instead, put its `Smtp` settings in `appsettings.Local.json`.
For production, see [docs/EMAIL_SERVER_SETUP.md](docs/EMAIL_SERVER_SETUP.md) (one-script setup:
`deploy/mail-server/sawp-mail-server.sh`).

### Startup Data and Secrets (outside Development)

On every start the API applies pending migrations and seeds the roles. What else it needs depends on the environment:

| Setting | Development | Any other environment |
|---|---|---|
| `Jwt:Key` (signs login tokens) | Taken from `appsettings.Development.json` | **Required**, at least 32 bytes, e.g. `Jwt__Key=$(openssl rand -base64 48)`. The app stops if it is missing. |
| `AccountLinks:FrontendOrigins` (addresses of the web client that emailed links may use; the first is the default) | `["http://localhost:5173"]` | **Required**, e.g. `AccountLinks__FrontendOrigins__0=https://sawp.example.edu.vn`, `AccountLinks__FrontendOrigins__1=https://sawp.truong.vn`. The app stops if the list is empty or an entry is not `http(s)://host[:port]`. Set `AllowedHosts` to the same host names (e.g. `AllowedHosts=sawp.example.edu.vn;sawp.truong.vn`) so other `Host` headers are rejected. |
| `Seed:DemoData` | `false` by default: only the demo accounts (`Password@123`), the school year and the classes 1A-1C are created; `docs/demo/start-fresh.sh` fills the rest (see "Demo data") | `false` by default. Set `true` only on a demo server, never in production. A Release build has no demo data (see "Demo data and Release builds"). |
| `Seed:Admin:Email`, `Seed:Admin:Password` | Not needed (the demo `admin@sawp.edu.vn` exists) | Creates the first Admin account while none exists. The password must meet the password policy. |
| `SignInLimit:MaxFailures`, `WindowMinutes`, `LockMinutes` | 5, 15, 15 | Same. After `MaxFailures` failed sign-ins for one email address within `WindowMinutes`, the address is refused for `LockMinutes`, also with the right password (MSG332, OVR-33). |
| `AccountLinks:MaxRequestsPerClientPerWindow` | 200 (`appsettings.Development.json`: all system tests run from one machine) | 10: password and activation link requests from one client address within `AccountLinks:RequestWindowMinutes` (MSG58). |
| `ReverseProxy:TrustCloudflare`, `ReverseProxy:CloudflareNetworks`, `ReverseProxy:TrustedNetworks` | Not needed | `TrustCloudflare` is `true` behind the Cloudflare proxy; Cloudflare's address ranges ship in `appsettings.json`; see "Running behind Cloudflare". The app stops if a range is wrong. |
| `Swagger:Enabled` | On | `false` by default: no API list on a production server. |

First production start:

1. Set `Jwt__Key`, `Seed__Admin__Email` and `Seed__Admin__Password` as environment variables
   (or in a secret store). Never put them in a committed file.
2. Start the API. The log shows `Created the first admin account ...`.
3. Remove `Seed__Admin__Password` and restart. Log in as that admin and create the other accounts in the app.

> **Note:** there is no username (OVR-09 in [docs/srs-overrides.md](docs/srs-overrides.md)): every user, the first
> Admin included, signs in with their email address.

If no Admin exists and `Seed:Admin` is not set, the log warns `No admin account exists ...`.

Full procedure, security checklist and lockout recovery: [docs/FIRST_ADMIN_SETUP.md](docs/FIRST_ADMIN_SETUP.md).

### Serving the web client

In production the API also serves the web client, from the same address: `/` opens the app, `/api/...` is the API.

1. Build the client: `cd sawp-frontend && npm run build` (output in `sawp-frontend/dist`).
2. Publish the API: `cd SAWP.Backend && dotnet publish API/API.csproj -c Release -o <publish folder>`.
3. Copy the content of `sawp-frontend/dist` into `<publish folder>/wwwroot`.

Every address that is not a file and not `/api/...` returns the app's `index.html`, so a reload on a page such as
`/parent/leave` opens that page. An unknown `/api/...` address stays a 404. The client calls the relative `/api`, so it
needs no setting. `SAWP.Backend/API/wwwroot/` is git-ignored. Without a bundle in `wwwroot` (a developer machine, where
the app runs on Vite), `/` opens Swagger.

### Running behind Cloudflare

Behind the Cloudflare proxy every request reaches the API from a Cloudflare address. Set `ReverseProxy__TrustCloudflare=true`:
the API then trusts the forwarded headers only from Cloudflare's address ranges and reads the visitor's address from
`CF-Connecting-IP`. The audit log and the per-client limit of link requests then see the visitor, and HTTPS
redirection sees the `https` scheme the visitor used.

Cloudflare's ranges are the list `ReverseProxy:CloudflareNetworks` in `API/appsettings.json`, copied from
<https://www.cloudflare.com/ips/> (`CloudflareNetworksSource` notes when; it is a note, not a setting). Compare them
with that page before going live and when Cloudflare announces a change:

- **To change the list,** edit it in `appsettings.json` (in the published folder too) and restart the API; no rebuild.
  Change it there, not with environment variables: settings from several sources are merged entry by entry
  (`CloudflareNetworks__0`, `__1`, ...), so another source can replace or add entries but cannot make the list shorter.
- **The start stops** with a message naming the setting when a range is wrong or when `TrustCloudflare` is `true` and
  the list is empty. Each range is written as its first address and a prefix length (`104.16.0.0/13`); `104.16.0.5/13`
  is refused.

A header sent from any other address is ignored, so a visitor cannot pretend to come from somewhere else. Another
proxy in front of the API (e.g. on the same network) is added as an address range:
`ReverseProxy__TrustedNetworks__0=10.0.0.5/32`. A proxy on the same machine (loopback) is trusted by default.

### Demo data and Release builds

The demo data (`Infrastructure/Data/SeedData/demo-data.yaml`, with the demo accounts and their shared password) is built
into the API only in Debug builds. `dotnet publish -c Release` leaves it out, so a production server never carries it.
A demo server builds with `-p:IncludeDemoData=true` and sets `Seed:DemoData` to `true`. A Release build started with
`Seed:DemoData` `true` stops with "The embedded resource demo-data.yaml is missing ..." before anything is seeded.

### If the start stops at OneRolePerAccount

An account has exactly one role (OVR-50 in [docs/srs-overrides.md](docs/srs-overrides.md)). The migration
`OneRolePerAccount` makes the database enforce it. On a database where an account still has several roles (given with
the old role editor), the API does not start and the log shows:

```text
OneRolePerAccount: an account may have one role only, but these accounts have several: teacher@example.com (OfficeStaff, Teacher). ...
```

The migration never picks a role and never deletes a database. Fix it yourself in one of two ways, then start the API
again; the migration runs and creates the index.

**1. Keep your data.** For each account listed, delete the roles it should not keep. The API, and so the role editor,
cannot start until the migration has run, so use SQL (SSMS, Azure Data Studio or `sqlcmd`) on the SAWP database:

```sql
-- See every account with several roles
SELECT u.Email, r.Name AS Role
FROM UserRoles ur
JOIN Users u ON u.Id = ur.UserId
JOIN Roles r ON r.Id = ur.RoleId
WHERE ur.UserId IN (SELECT UserId FROM UserRoles GROUP BY UserId HAVING COUNT(*) > 1)
ORDER BY u.Email, r.Name;

-- Remove one role from one account (repeat until each account has one role)
DELETE FROM UserRoles
WHERE UserId = (SELECT Id FROM Users WHERE Email = 'teacher@example.com')
  AND RoleId = (SELECT Id FROM Roles WHERE Name = 'OfficeStaff');
```

**2. A development database you can lose** (only demo data, or test data you can enter again): drop it and start the
API, which migrates the new database and creates the demo accounts again (full demo data:
`docs/demo/start-fresh.sh`). Any of:

- `docs/demo/reset-db.sh` (Linux, macOS, Git Bash; it stops the API on port 5299 first);
- `dotnet ef database drop --project Infrastructure --startup-project API` (in `SAWP.Backend`);
- in SSMS: right-click the database, Delete, tick "Close existing connections".

Never drop a database that holds real school data: use way 1 there.

### Demo data (`SeedData/demo-data.yaml`)

All demo data is described in one file, `SAWP.Backend/Infrastructure/Data/SeedData/demo-data.yaml`, built from rules (no
random numbers). Two seeders read it; use one or the other on an empty database, not both:

- **API script, for the demo** (`docs/demo/start-fresh.sh`, which runs `docs/demo/seed_demo_via_api.py`; needs
  `Seed:DemoData` `false`, the default). It goes through the real API day by day on the dev clock
  (`/api/dev/clock`), so the app also has the notifications, audit log entries and request histories. It takes one to
  two minutes: independent requests are sent 8 at a time (`--parallel 1` sends one at a time). It fills:
  - **People:** the demo accounts of every role (password `Password@123`), 14 Teachers (8 of them homeroom teachers),
    200 students: 194 in 8 classes (1A, 1B, 1C, 2A, 3A, 4A, 5A, and 1D, full at 35 of 35) plus 6 active students without
    a class (HS195-HS200), one guardian each. Four Parent accounts:
    `parent1@gmail.com` (HS001 in 1A, HS031 in 1B, HS077 in 2A), `parent2@gmail.com` (HS002),
    `parent3@gmail.com` (HS003), `parent4@gmail.com` (HS028). Other guardians have an email but no account, for UC-14.
  - **History, 05/10 to 30/11/2026:** attendance of every class and session, contact notes on most unexcused absences,
    lunch service days with the dish catalog and two weekly menus (menu A on every service day), registrations,
    locked meal lists, weekly evaluations and class posts, approved leave requests
    of HS001, announcements (to everyone, to the Teachers, to class 1A) and an issued document.
  - **Demo day, 01/12/2026 at 07:30** (`demo_day` in the YAML): empty attendance sheets for today; lunch service days
    to the end of December (the three children of `parent1@gmail.com` are registered for the whole month, the other
    registered students for the first ten school days); Parent lunch cancellations; leave requests waiting for the Teacher, waiting for the School
    Board, waiting for more information and rejected; class transfers waiting for Office Staff, for the School Board
    and to be applied; document requests waiting for Office Staff, for the School Board and for the Parent's amendment;
    another request; a re-attendance request; a superseded contact note; a Parent comment, reaction and acknowledged
    evaluations.
- **C# seed, off by default** (`DbInitializer.SeedFullDemoAsync`; it has no waiting requests, notifications or
  contact book, so it does not fit a demo). To use it, set `"Seed": { "DemoData": true }` in `appsettings.Local.json`
  before the first start on an empty database:
  the same people, attendance, lunch and approved leave requests written straight to the database, and the dish
  catalog and weekly menu templates. It does not create the `activity` and `demo_day` items.

### Demo files for the uploads (`docs/demo/make_demo_files.py`)

Makes every file a demo uploads, from the data of the running API, in one folder per feature group of Report 3:
the Excel files of the student import (add new and update), the class import of the Draft school year and the staff
import, each in normal and refused variants, and attachments for leave requests, administrative requests and contact
book posts (sample JPG, PNG, PDF, Word and Excel files, plus each kind of file an upload refuses). Each Excel file has a
last sheet "Expected" with the result of every row; the folder's `README.md` lists every file with its screen and
its expected result. It only reads: `--check` sends each Excel file to its import preview and compares the answer.

```bash
python3 docs/demo/make_demo_files.py --check            # into docs/demo/output/demo_files/<UTC time>/ (ignored by git)
python3 docs/demo/make_import_xlsx.py --list            # only the import files, by type
```

Make the files again after a reset or after confirming an import. Needs Python 3 with openpyxl and Pillow, the DejaVu
fonts and LibreOffice for the `.doc` / `.xls` samples ([docs/dependencies.md](docs/dependencies.md)).

`DemoSeedDataTests.Dump_matches_the_python_script` checks that both seeders generate the same students and attendance:
run it with `SAWP_SEED_DUMP=<file>` and compare the file with `python3 docs/demo/seed_demo_via_api.py --dump-rules`.

### Frontend Setup
```bash
# Navigate to Frontend folder
cd sawp-frontend

# Install dependencies
npm install

# Start Vite dev server
npm run dev
```
- Local dev application will be available at: `http://localhost:5173`.

---

## 4. Standard System Messages & Error Codes (SRS MSG01 - MSG50)

The system adheres strictly to the **Report 3 SRS Message Dictionary** (Section 5.3), standardizing all user feedback into 50 predefined codes (`MSG01` to `MSG50`).

### Backend Developer Usage (`Core.Constants.SystemMessages`):
```csharp
using Core.Constants;
using Core.DTOs;

// 1. Returning standardized responses from Services / Controllers:
return ApiResponse<bool>.Ok(true, SystemMessages.MSG08);  // Toast (Success): "Lưu thông tin thành công."
return ApiResponse<bool>.Ok(true, SystemMessages.MSG18);  // Toast (Success): "Đã lưu điểm danh."
return ApiResponse<bool>.Fail(SystemMessages.MSG01);      // Error: "Vui lòng kiểm tra và nhập đầy đủ thông tin hợp lệ."
return ApiResponse<bool>.Fail(SystemMessages.MSG27);      // Error: "Đã quá thời hạn đăng ký hoặc hủy ăn trưa cho ngày này."

// 2. Dynamic Dictionary lookup by string key:
SystemMessage? msg = SystemMessages.GetByCode("MSG01");   // null-safe case-insensitive lookup
SystemMessage direct = SystemMessages.All["MSG08"];
```

### Frontend Developer Usage (`SYSTEM_MESSAGES`):
Located in `sawp-frontend/src/constants/messages.ts`:
```tsx
import { SYSTEM_MESSAGES, getSystemMessage } from '@/constants/messages';

// 1. Dictionary lookup by key:
const sysMsg = getSystemMessage("MSG08"); // or direct: SYSTEM_MESSAGES["MSG08"]

// 2. Showing standard notifications or toasts:
const code = response.data.code; // e.g. "MSG08"
const msg = code ? getSystemMessage(code) : undefined;
toast.success(msg?.content ?? response.data.message);
```

For the complete catalog of all 50 codes, contexts, and messages, consult [docs/DEVELOPER_GUIDE.md](docs/DEVELOPER_GUIDE.md#3-standard-system-messages--error-codes-srs-msg01---msg50).

---

## 5. Documentation & Guidelines
For in-depth project structure, file locations, coding conventions, and standard AI UI generation prompt, refer to:
- 📖 [docs/DEVELOPER_GUIDE.md](docs/DEVELOPER_GUIDE.md)
- 📥 [docs/import-workflow-redesign.md](docs/import-workflow-redesign.md) – planned redesign of the batch imports
  (students, class placement, staff). Read it before touching any import code.
- 🪪 [docs/guardian-id-number-removal.md](docs/guardian-id-number-removal.md) – why SAWP keeps no guardian ID number.
- 📌 [docs/srs-overrides.md](docs/srs-overrides.md) – what each `OVR-xx` decision cited in code comments means.
- 🧭 [docs/system-parts.md](docs/system-parts.md) – the system split into parts (UI → UI code → API → controller →
  service → database) and who owns each.
- 🔎 [docs/import-code-walkthrough.md](docs/import-code-walkthrough.md) – the batch imports traced from the button to
  the tables.

---

## 6. Test Data and Binary Files

**Never commit binary Excel files** (`.xlsx`, `.xlsm`, `.xlsb`, `.xls`) or other binary office files to this
repository, including test data and demo data. A binary file shows no change in `git diff`, so nobody can review what
was added or changed, and generated or AI-written data slips in unread. `.gitignore` ignores these files; do not
force-add them (`git add -f`).

Instead, commit the **source** and the **script** that generates the file:

- Write the data as text (YAML, CSV or JSON) with the rules it tests: a valid base row, the fields each case changes,
  and the expected result. Every change then shows in `git diff` and can be reviewed line by line.
- Generate the workbook with a script into an ignored folder, and test the expectations in a unit test so the data
  stays true when the rules change.
- Review the generated files before you commit: check `git status` and `git diff --cached` for files you did not mean
  to add (an AI agent may create test files on its own).

Example – the student import test files (UC-10):

| File | Role |
|---|---|
| `docs/CAPSTONE_TEST_DOCS/import_test_cases.yaml` | Source: columns of the import template, each test file's rows and expected preview result |
| `docs/CAPSTONE_TEST_DOCS/make_import_test_files.py` | Generator: writes `docs/CAPSTONE_TEST_DOCS/out/*.xlsx` (ignored) and prints each row's expected result |
| `StudentImporterTests.ImportTestCasesYaml_*` | Unit tests: the columns equal the app's template; every row gets its expected result |

```bash
pip install pyyaml openpyxl
python3 docs/CAPSTONE_TEST_DOCS/make_import_test_files.py
```

Then upload a file from `docs/CAPSTONE_TEST_DOCS/out/` in **Học sinh → Nhập Excel**. To add a test case, add a row
to the YAML file (with its `expect`), run the unit tests and the generator.
