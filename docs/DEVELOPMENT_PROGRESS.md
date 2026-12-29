# Development progress

## Verified local MVP (2026-12-29)
- Solution build succeeds with 0 warnings and 0 errors.
- Domain tests: 159 passed.
- Integration tests: 110 passed.
- Angular unit tests: 57 passed across 7 files.
- Angular production build succeeds.
- Translation key check passes; Amharic and Afaan Oromo remain machine-draft.
- Docker API, web and PostgreSQL images start; full-stack browser E2E passes citizen submission,
  MFA staff review and approval.
- Remaining work is production integration and operations: real identity/provider onboarding,
  official rules, malware scanning, encrypted object storage, email/SMS delivery, hosting,
  native translation review and load testing.

## Phase 2: Foundation (delivered 2026-11-15)
Verified locally on 2026-11-19: build succeeds, 55 domain tests and 13 integration tests pass, the migration exists, the Angular app
builds and its 10 tests pass, and both Docker images build.

Still to confirm by hand (PostgreSQL port 5432 is blocked by Windows on the developer machine, so use `POSTGRES_PORT=5433`)
- [ ] `docker compose up -d --build` starts postgres, api, web; http://localhost:8080 shows the directory
- [ ] `dotnet run --project backend/src/OneGov.Api` starts with the user-secrets connection string (port 5433)

## Phase 3, slice A: Identity (delivered 2026-11-20)
Written without a .NET SDK, so **not yet compiled**. The TOTP test helper was checked against the RFC 6238 test vector in Python.

New: domain roles, permissions and refresh-token rotation; `IAuthService` with an ASP.NET Core Identity implementation; JWT bearer
authentication; permission policies; endpoints `/api/v1/auth/{register,login,refresh,logout,mfa/enroll,mfa/confirm}`, `/api/v1/me`,
`/api/v1/audit/verify`; seeded roles and development accounts; 15 domain tests and about 18 integration tests.

Verification checklist
- [ ] `dotnet restore OneGov.slnx` (if a package version is not found, use the version restore suggests)
- [ ] `dotnet build OneGov.slnx` succeeds (also try `-p:TreatWarningsAsErrors=true`, which CI uses)
- [ ] `dotnet ef migrations add IdentityAndSessions ...` creates a migration; open it and check it creates `users`, `roles`, `user_roles`, `refresh_tokens` and does not drop anything
- [ ] `dotnet test backend/tests/OneGov.Domain.Tests` passes
- [ ] `dotnet test backend/tests/OneGov.IntegrationTests` passes (Docker running)
- [ ] API starts; sign in as `officer@example.test`; `GET /api/v1/me` works; `GET /api/v1/audit/verify` is refused until MFA is enrolled

Report any failure with the exact error text.

Slice B delivered and verified locally (81 domain and 39 integration tests): append-only audit trigger, password re-entry for MFA
enrolment, agency data isolation.

Angular sign-in slice (written, not yet run): sign-in with MFA code step, registration, account page with MFA setup and recovery codes,
auth guard, token interceptor with single refresh-and-retry, translations (en, am, om; am and om are machine drafts).
Verified locally: 27 frontend tests; sign-in screens tried in the browser.

National ID (Fayda) sign-in: backend verified (51 integration tests). Browser side written, not yet run: a "Sign in with Fayda"
button on the sign-in page (shown only when the API reports it is available), a development-only mock identity page, and a callback
page that checks the returned state matches the one it sent. To try it: run the API in Development (the mock is on there), then
open http://localhost:4200/sign-in.
## Phase 4a: applications API (written, not yet compiled)
`/api/v1/applications`: start a draft, save form data, submit, track, and staff transitions on the workflow engine. Reference numbers
(for example OG-TAXFILING-2026-000123) come from a database sequence on first submit. Rules beyond role permissions: only the applicant can submit, provide
documents or withdraw; staff cannot work on their own application; separate roles review and decide. Optimistic concurrency stops two
officers acting at once. Every action is audited. Needs a new migration (the reference sequence): `dotnet ef migrations add ApplicationReferences ...`.
Browser screens for applications (written, not yet run): apply from a service page, My applications list with state filter and paging, application page with a temporary free-text form, submit/withdraw/provide documents, staff actions with notes, and the history. Dates show in the Ethiopian and Gregorian calendars.
## Phase 4b: in-app notifications (written, not yet compiled)
`/api/v1/notifications` (list, unread count, mark read, mark all read). A notification is saved in the same database transaction as the
workflow step it describes, so it can neither be lost nor describe something that did not happen. The applicant is notified when staff act
and gets a confirmation when they submit. Stores facts (step, new state, note), so the web app shows the text in the reader's language.
Needs a new migration (the notifications table): `dotnet ef migrations add Notifications ...`.
Backend verified (94 domain and 70 integration tests). Browser side written, not yet run: a Notifications link with an unread count in the header (refreshed every minute while signed in), and a Notifications page where each item opens its application and is marked read.
## Phase 5a: structured forms (written, not yet compiled)
Each service can have a form definition (fields, types, limits, choices, a conditional "required when" rule) in three languages. The
same definition drives the server's checks and, in the next step, the web form. Saving a draft accepts a partly filled form but refuses
wrong values and unknown fields; submitting, or sending documents back to review, needs every required field. Refused data comes back
with the fields named (`errors` in the problem response). An application remembers the form version it started on. The sample forms for
tax filing and ID renewal use SAMPLE rules, not official ones. Needs a migration (`form_version` on applications):
`dotnet ef migrations add ApplicationFormVersion ...`. Existing integration tests now fill in a valid form before submitting.

Phase 5a backend verified (144 domain and 90 integration tests). Browser side written, not yet run: the application page draws the
service's form from its definition (text, long text, number, date with the Ethiopian date shown beneath, choice, yes/no), shows which
fields are required (including conditional ones), marks the fields the server refused with a message each, and shows the form read-only
once the application is locked. Applications without a form keep the old free-text box.

## Phase 6a: staff workbench backend (written, not yet compiled)
`GET /api/v1/applications/summary` counts the caller's visible applications by state (for officers: their agency's queue; nothing without
a second factor). The list accepts `sort=oldest|newest` by the time of the last change, so staff can work the longest-waiting first.
`/api/v1/me` now says whether this sign-in used a second factor (`mfaSession`). No migration needed.

Browser side of the workbench (written, not yet run): a Workbench link for staff, a page with a card per queue (waiting for review, under
review, waiting for documents, ready for decision) with counts, a notice explaining why the queue is empty when the sign-in had no second
factor, and the application list with a sort choice (oldest first by default for staff) and how long each case has waited.

## Phase 6b: staff management (written, not yet compiled)
`/api/v1/admin`: list staff, find a registered person by exact email, give or take away a staff role, disable or enable an account.
Needs `user:manage` and so a second-factor sign-in. Platform administrators manage everyone; agency administrators manage the officers
and approvers of their own agency. Rules (all tested): nobody changes their own role or account; a person holds at most one staff role
on top of citizen; an agency administrator cannot hand out administrator roles, touch another administrator or reach into another
agency; every staff role except platform administrator needs an agency. Disabling ends the person's sessions. Changes are audited.
Role changes reach existing access tokens within their 10-minute life (documented limit). No migration. Also `GET /api/v1/admin/agencies` (all agencies for a platform administrator, only their own for an agency administrator).
Browser side (written, not yet run): a Staff page, shown to administrators, to find a registered person by email, give or remove a staff role (with an agency choice for platform administrators), disable or enable the account, and see the staff list.

## Phase 4c: document upload (written, not yet compiled)
`/api/v1/applications/{id}/documents`: upload (multipart field `file`), list, download, delete. PDF, PNG and JPEG only, recognised by their
first bytes rather than the name or the type the browser claims; at most 5 MB each and 10 per application; names are sanitised
and files are stored under random keys, so nothing a user types becomes part of a disk path. Only the applicant can add or remove
files, and only while the application is open for changes (draft, or after staff ask for documents). Anyone who can see the application
can list and download; every download is audited. Files are always sent as downloads with nosniff. Needs a migration
(`application_documents`): `dotnet ef migrations add ApplicationDocuments ...`. Docker stores files in the `documents` volume.
Browser side (written, not yet run): a Supporting documents section on the application page. The applicant can add files (checked in the browser first, then by the server), download and remove them while the application is open for changes; staff can list and download. Downloads are fetched with the sign-in token and saved by the browser.
Known gaps: no malware scanning yet (documents are marked not_scanned; connect a scanner such as ClamAV before real use), no
encryption of files beyond disk or volume encryption, files in a local folder rather than object storage.

Not built yet: email/SMS delivery through an outbox with retries, notifying staff of new submissions.

Not built yet: document upload, form schemas per service (the free-text form is a stand-in), a dedicated staff queue view.

Still to do: the real Fayda adapter (needs onboarding with the provider), QR code for authenticator setup.
