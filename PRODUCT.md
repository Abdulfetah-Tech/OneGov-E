# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

## Users

- **Primary — Citizens in Ethiopia:** Everyday residents (often on mobile or low-bandwidth web connections) looking up government services, reviewing eligibility and document requirements, submitting applications, uploading supporting files, and tracking progress in English, Amharic, or Afaan Oromo.
- **Secondary — Agency Staff:** Officers, reviewers, approvers, and administrators using the staff workbench to triage, review, verify, and decide agency-scoped applications under mandatory TOTP MFA and separation-of-duties controls.

## Product Purpose

OneGov is a unified e-government portal prototype for Ethiopia that brings fragmented public services into a single web experience where citizens can discover services, understand requirements, and complete or track applications end to end, while agency staff process cases transparently on a shared workflow engine.

Success means citizens can navigate services, complete structured forms, and follow case timelines clearly across supported languages and calendars, while staff workflows maintain agency isolation and tamper-evident auditability.

## Positioning

A citizen-first Ethiopian e-government portal combining trilingual runtime localization (`en`, `am`, `om`), dual Ethiopian and Gregorian calendar support, a configurable workflow engine, and a hash-chained audit log—operated explicitly as a transparent sample-data prototype rather than a live government system.

## Operating Context

- **Connection & device reality:** Built for mobile and low-bandwidth web access; CSS relies on zero-download system fonts with Ethiopic script fallbacks (`Noto Sans Ethiopic`, `Abyssinica SIL`, `Nyala`).
- **Language & calendar switching:** Users switch between English (`en`), Amharic (`am`), and Afaan Oromo (`om`) at runtime without page reload (`docs/adr/0007-i18n-and-calendar.md`), and dates display in both Ethiopian and Gregorian calendars.
- **Staff verification:** Agency staff must enroll and sign in with a second factor (TOTP MFA) before accessing agency-scoped queues (`workbench.page.ts`).
- **Development identity mock:** Local development includes a mock National ID (Fayda) sign-in flow when enabled by the API.

## Capabilities and Constraints

- **Current capabilities (in codebase):**
  - Public service directory with search, category filtering, pagination, and localized content with English fallback.
  - Trilingual runtime UI dictionaries (`frontend/onegov-web/public/i18n/{en,am,om}.json`) validated by `npm run i18n:check`.
  - Account registration, password sign-in with lockout, TOTP MFA enrollment and recovery codes, rotating refresh tokens, and dev-only Fayda mock sign-in.
  - Structured application forms driven by service definitions (including conditional required fields), draft saving, submission with generated reference numbers, withdrawal, supporting document uploads (PDF/PNG/JPEG, up to 5 MB each and 10 per application), and in-app notifications.
  - Staff workbench with state queue summaries, oldest-first sorting, workflow transitions, and hash-chained append-only audit verification.
- **Binding constraints:**
  - Everything uses sample data (e.g., sample tax filing and ID renewal rules) and mock external adapters; future work must keep prototype/sample-data disclaimers explicit and never claim live government, tax, or Fayda integration or regulatory compliance.
  - No secrets in Git; CI builds with warnings treated as errors (`README.md`).
- **Open decisions & planned gaps (`docs/ROADMAP.md`, `docs/DEVELOPMENT_PROGRESS.md`):**
  - Real Fayda OIDC partner onboarding and official agency tax/ID rules.
  - Native-speaker review of Amharic (`am`) and Afaan Oromo (`om`) machine-draft translations.
  - Hosting location and data residency (`docs/adr/0006-hosting-and-data-residency.md`).
  - Document malware scanning, encrypted object storage, outbound email/SMS outbox delivery, QR code for MFA setup, and planned Phase 7 offline/PWA drafts, facilitator role, and AI assistant.

## Brand Commitments

- Keep the working **OneGov** name and the explicit prototype notice banner (`app.prototypeNotice` in `frontend/onegov-web/src/app/layout/shell.component.ts`).
- No external brand guidelines, official ministry seals, or agency visual assets exist yet; do not invent official endorsements or emblems.

## Evidence on Hand

- Architecture, roadmap, security baseline, and ADRs: `README.md`, `docs/ARCHITECTURE.md`, `docs/ROADMAP.md`, `docs/DEVELOPMENT_PROGRESS.md`, `docs/SECURITY_BASELINE.md`, `docs/adr/0001`–`0007`.
- Runnable codebase: .NET 10 modular monolith (`backend/src/OneGov.*`, `backend/tests/*`) and Angular 22 SPA (`frontend/onegov-web/`).
- **Explicit absences (do not fabricate):** No real citizen testimonials, production agency throughput metrics, official compliance certifications, or live agency integrations.

## Product Principles

1. **Citizen clarity first:** Guide everyday citizens smoothly from service discovery to requirements, form validation, and application tracking in plain language.
2. **Transparent prototype boundaries:** Keep sample-data notices and mock indicators unmistakable; never imply official government or Fayda production status.
3. **Linguistic and calendar parity:** Support English, Amharic, and Afaan Oromo alongside dual Ethiopian and Gregorian dates as core product behavior, while flagging machine-draft translations for human review.
4. **Low-bandwidth respect:** Prefer lightweight web payloads, zero-download system/Ethiopic typography, and resilient error/retry states suitable for constrained connections.
5. **Accountable workflows:** Preserve clear role boundaries, staff MFA enforcement, and auditable state transitions across every citizen and staff action.

## Accessibility & Inclusion

- The Angular shell currently provides a skip-to-content link (`.skip-link`), `:focus-visible` outlines, 44px minimum header link hit targets, semantic landmarks, and Ethiopic font fallbacks (`frontend/onegov-web/src/styles.scss`, `shell.component.ts`).
- Amharic and Afaan Oromo dictionaries are machine drafts pending native-speaker review (`docs/adr/0007-i18n-and-calendar.md`).
- No formal accessibility or regulatory compliance certification is claimed (`docs/SECURITY_BASELINE.md`).
