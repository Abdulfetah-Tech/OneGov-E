# Roadmap

Estimates: one full-time developer with an AI coding agent. Not included: legal review, agency onboarding, translator review.

| # | Phase | Status | Contents |
|---|---|---|---|
| 1 | Discovery | done | Audit, requirements, architecture, risks (separate documents) |
| 2 | Foundation | done (verified 2026-11-19: 55 + 13 backend tests, frontend build and 10 tests) | Solution, domain core, registry API, audit chain, Docker, CI, Angular shell, i18n, calendar |
| 3 | Identity and security (2 wk) | done, locally verified | Local accounts, login, lockout, TOTP MFA, recovery codes, JWT, refresh rotation, roles, permissions, agency scoping and Fayda mock |
| 4 | Workflow and documents (2 wk) | done, locally verified | Persisted applications, reference numbers, document storage, notifications and staff transitions |
| 5 | Services (2 wk) | done for sample flows | Tax filing and ID renewal structures, citizen dashboard, application tracking |
| 6 | Agency and admin (2.5 wk) | done for sample workflows | Officer queues, verification, admin screens and staff management |
| 7 | Access and AI (2 wk) | planned | PWA/offline drafts, facilitator role, AI assistant with strict guardrails |
| 8 | Quality (2 wk) | planned | Full E2E, security review, accessibility audit, load tests |
| 9 | Deployment (1.5 wk) | planned | Production images, manifests, backups, runbook (after the hosting decision, ADR 0006) |

## Definition of done for the MVP
Citizens register and log in with MFA; both workflows run end to end with synthetic data; officers process applications;
agency isolation, RBAC and audit are tested; uploads are secure; E2E flows pass; `KNOWN_LIMITATIONS` lists every mock.

## Blocked on decisions outside engineering
Hosting location and data residency (ADR 0006); Fayda partner onboarding; official tax and ID rules; native-speaker review of translations.
