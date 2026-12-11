# Sign-in and account security events: what the app answers and logs, and why

How `AuthService.LoginAsync` (`POST /api/auth/login`) behaves, and the security reasons behind each part. Read this
before changing the login, its messages or its audit entries. Requirements: UC-01, BR-01, BR-48, BR-63; Jira
SSAWP-339 (sign-in audit).

## 1. Email address only

Users sign in with the email address of their account and its password. There is no username (OVR-09 in
[srs-overrides.md](srs-overrides.md)). The request is `{ email, password }`.

## 2. Order of the checks

| Step | Check | Answer when it fails |
| --- | --- | --- |
| 1 | Email and password both given | MSG01, HTTP 400 |
| 1b | The email address entered is not refused for too many failed sign-ins (BR-82, OVR-33) | MSG332 (no waiting time in the text), HTTP 429 |
| 2 | An account uses this email | MSG02, HTTP 401 |
| 3 | The password matches the stored BCrypt hash (an account waiting for activation has no password yet, so nothing matches) | MSG02, HTTP 401 |
| 4 | The account is Active | MSG03, HTTP 401 |
| – | Everything passes | MSG05, HTTP 200 with the token |

**The password is checked before the account status.** Unknown email, wrong password and "no password yet" all get
the same MSG02. Only a caller who knows the correct password learns that the account is not active (MSG03). If the
status were checked first, anyone who types an email address would learn whether an account exists and what state
it is in.

Do not move the status check before the password check, and do not give an unknown email its own message.

### Why MSG03 is shown at all

MSG03 ("Tài khoản hiện không hoạt động. Vui lòng liên hệ quản trị viên.") goes only to a caller who has just proved
they hold the account, by typing its correct password. Strangers never see it.

- **Why tell the holder.** A teacher whose account was disabled types the right email and password. With MSG02
  ("Email hoặc mật khẩu không chính xác.") they would think they typed the password wrong. They would try again and
  use "forgot password" (which sends no link to a disabled account), and still be stuck. MSG03 names the real
  problem and what to do: contact the administrator. UC-01 and BR-63 ask for this message.
- **Why only after the correct password.** Whether an account exists, and whether it is disabled, is private.
  Checked before the password, MSG03 would tell anyone who types a teacher's email address, with any password, that
  the account exists and is disabled.

| Who is trying | What they type | Answer | What they learn |
| --- | --- | --- | --- |
| A stranger | Any email, a guessed password | MSG02 | Nothing: unknown email, wrong password and disabled account look the same and take the same time (section 3) |
| The holder of a disabled account | Their email and the correct password | MSG03 | Their account is disabled, so they contact the school |
| The holder of an account waiting for activation | Their email, any password | MSG02 | Nothing new: the account has no password yet, so they use the activation email |

**What is left.** Someone who has stolen a password also gets MSG03. They only learn that the stolen account is
disabled, which protects it anyway.

**The stricter alternative.** Answer MSG02 even for the correct password on an account that is not active. That
reveals nothing to anyone, but disabled users get no explanation and the school gets more support calls. It is a
one-line change in `LoginAsync` (return MSG02 instead of MSG03 in the status check), to be made only if the team
decides so.

## 3. Same response time for every MSG02

A BCrypt check takes about 0.1–0.2 s on purpose. If an unknown email (or an account without a password) skipped
it, that answer would come back much faster, and the response time alone would show whether an account exists.

So when there is no real hash to check, `LoginAsync` checks the typed password against a placeholder hash:
`PlaceholderPasswordHash`, a BCrypt hash of a random value, made once with the default work factor (the same as
real passwords). The result is thrown away; only the time matters.

- Keep `VerifyAgainstPlaceholderHash` in both places: user not found, and `PasswordHash` empty.
- If the work factor of real passwords changes, the placeholder must use the same one.
- Unit test: `LoginAsync_UnknownEmailAndNoPassword_TakeAsLongAsAWrongPassword` in `AuthServiceTests`.

## 4. Audit log (SSAWP-339)

Every sign-in writes one audit entry (`Core/Constants/AuditActions.cs`), followed by `SaveChangesAsync`:

| Action | User (actor) | Entity | New values |
| --- | --- | --- | --- |
| `USER_LOGIN` | the account that signed in | `User`, its id | `LoggedInAt` |
| `USER_LOGIN_FAILED` | none: nobody is signed in | `User`, its id when an account was found, else none | `Email`, `Reason` |

`Reason` is one of:

| Reason | Meaning | Answer |
| --- | --- | --- |
| `UnknownEmail` | no account uses the email | MSG02 |
| `WrongPassword` | the password does not match | MSG02 |
| `NoPasswordYet` | Pending Activation, no password set yet | MSG02 |
| `AccountNotActive` | correct password, account not Active | MSG03 |

The reason stays in the log; the caller always sees the message of the table in section 2.

`Email` is stored only when the typed value is a valid email address (`EmailAddressRules.IsValid`). People
sometimes type their password into the email field; such a value is never written to the log. Never store the typed
password, not even a part of it.

The audit log page (`AuditLogsPage.tsx`) shows the actions as "Đăng nhập hệ thống" and "Đăng nhập thất bại", the
reasons in Vietnamese, and "Người dùng chưa đăng nhập" as the actor of a refused sign-in.

## 5. Other account security events

The password and link pages write audit entries too (same constants file, each followed by `SaveChangesAsync`):

| Action | When | User (actor) | Entity | New values |
| --- | --- | --- | --- | --- |
| `USER_CHANGE_PASSWORD` | own password changed | the user | `User`, its id | `ChangedAt` |
| `USER_CHANGE_PASSWORD_FAILED` | own password change refused: wrong current password (`WrongCurrentPassword`) or account no longer Active (`AccountNotActive`) | the user | `User`, its id | `Reason` |
| `USER_PASSWORD_LINK_REQUEST` | "forgot password" form sent (UC-66) | none | `User`, its id when an account uses the email | `Email`, `Result` |
| `USER_LINK_REJECTED` | an activation, recovery or email-change link refused with MSG57, on opening its page (`Open`) or on submitting it (`Use`) | none | `User`, its id when the link exists | `Purpose`, `Step`, `Reason` |
| `USER_RECOVER_PASSWORD`, `USER_ACTIVATE_BY_LINK`, `USER_CHANGE_EMAIL` | a link used successfully | the account | `User`, its id | time, old and new email |
| `USER_EMAIL_CHANGE_NOTICE` | after a confirmed email change, the notice to the old address (MSG340, OVR-63) | the account | `User`, its id | `To` (the old address), `Sent` |

- A refused password change is logged only for the two reasons above. Input errors (empty fields, weak, repeated or
  unconfirmed new password) are not: they say nothing about who is using the session.
- `Result` of a link request: `LinkSent` (a link is emailed in the background), `NoAccount`, `NoLinkForAccount`
  (System Administrator account, BR-04), `TooManyRequests` (MSG58), `EmailServiceDown` (MSG59). The caller gets MSG56
  for the first three whatever the result. Every MSG56 path writes exactly one entry, so the answer takes the same
  time for a registered and an unknown email; keep it that way (the link itself is created and sent after the answer).
- `Reason` of a refused link: `UnknownLink` (no link has this value), `AlreadyUsed`, `Expired`, `NotForThisAccount`
  (the account changed since, e.g. it was disabled). `IAccountLinkService.FindAnyAsync` looks the link up whatever its
  state, only to name the reason; never use it to accept a link. The link value itself is never stored.
- Requests that are refused before any check (`MSG01`: empty or invalid email on the "forgot password" form) are not
  logged.

## 6. Limits (OVR-33, Jira SSAWP-179, SSAWP-346)

- **Failed sign-ins, per email address entered (BR-82):** steps 2 and 3 count a failure for the address as typed
  (trimmed, any letter case), whether or not an account uses it. After 5 failures within 15 minutes the address is
  refused for 15 minutes (step 1b), also with the correct password; the refusal is audit logged with the reason
  `TooManyFailedSignIns`. The correct password (step 4 reached) clears the count. A refusal at step 4 (MSG03) is not
  counted. Settings: `SignInLimit:MaxFailures`, `WindowMinutes`, `LockMinutes`.
- **Link requests, per client address (BR-04):** at most `AccountLinks:MaxRequestsPerClientPerWindow` (10) "forgot
  password" requests from one address within 15 minutes, whatever emails they name (MSG58, audit result
  `TooManyRequestsFromClient`), on top of the limit of 3 per email address.
- **Where the counts live:** `ISignInAttemptStore`, implemented by `MemorySignInAttemptStore`: in the memory of the API
  process, each entry expiring with its window, at most `SignInLimit:MaxTrackedAddresses` entries. A restart clears
  the counts (it only shortens a wait). Several API servers would need a shared store (a table or Redis) behind the
  same interface.
- **The client address** comes from the connection; behind a proxy only a trusted proxy may pass on the visitor's
  address (README, "Running behind Cloudflare").

## 7. Not built yet

- Who may read the security entries of the audit log: Jira SSAWP-537. Today Admin, Office Staff and the School Board
  can read the whole log, including the emails typed on refused sign-ins and link requests.
- Not audited: changes to one's own profile (name, phone, address), refused access (HTTP 403 / MSG10) and sessions
  ended because the token is out of date.

## 8. Tests

Unit tests in `AuthServiceTests`: `LoginAsync_*` (order of the checks, MSG02 / MSG03, timing, the audit entries, no
value that is not an email address stored), `ChangePasswordAsync_*`, `RequestPasswordLink_*`, `CheckPasswordLink_*`,
`SetPasswordWithLink_*` and `ConfirmEmailChange_*` (the audit entries of section 5).
`OVR33_*` cover the limits of section 6 (lock after 5 failures, also with the correct password; unknown addresses;
letter case and spaces; clearing; one client's link requests).
