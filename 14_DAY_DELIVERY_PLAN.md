# 14-Day E-Procurement Delivery Plan

Deliver a university demo in which a procurement officer publishes a bilingual tender, eligible suppliers submit sealed bids, an authorized officer opens the eligible envelopes, a committee records evaluations, a C# scoring run produces a ranking, and an authorized approver records an award. Use two government entities and two suppliers to demonstrate data isolation. Run the main flows in English and Arabic and show that advisory AI leaves official results unchanged.

This schedule assumes a local Docker Compose demo, seeded accounts and supplier eligibility, and a local stub for AI advisory. Confirm the submission deadline, available hours, grading requirements, and demo environment on Day 1. The [Phase 1 sign-off requirements](README.md#next-phase) apply before starting the tender implementation. Confirm the opening profile and scoring rules for the demo before implementing those steps. See the [project roadmap](PROJECT_PLAN.md#18-implementation-phases) for the full scope.

| Day | Work | End-of-day check |
| --- | --- | --- |
| 1 | Run the Phase 1 build, tests, migrations, and login on a clean database. Review the existing `Program.cs` edit, agree on sign-off, and verify Git push access. Confirm the supervisor rubric and assign work if teammates are available. | Phase 1 smoke checks pass or blockers are recorded. Required demo rules and deliverables are identified. |
| 2 | Add the tenant-owned tender model, translations, deadline, lifecycle, migrations, EF filters, and PostgreSQL RLS. | Database and API tests enforce tenant boundaries and valid tender transitions. |
| 3 | Build the bilingual draft and publish screens and the authenticated supplier tender list and detail screens. Apply supplier eligibility and audit publication. | An officer publishes a tender in both languages. An eligible supplier sees it, while drafts and ineligible tenders stay hidden. |
| 4 | Add the bid model and submission API. Enforce supplier ownership, eligibility, and the submission deadline on the server. | An eligible supplier submits before the deadline. Late submissions and access to another supplier's bid are denied. |
| 5 | Implement bid file upload and authorized download, document envelope metadata, and file access auditing. Record the storage and encryption decision in ADR-003. | A sealed bid file cannot be downloaded by another supplier or by the committee before release. Authorized downloads produce audit records. |
| 6 | Finish the bilingual bid submission and confirmation UI. Add the first automated flow from publishing to submitting with seeded demo accounts. | Two suppliers can submit from the UI. The deadline and confidentiality tests pass. |
| 7 | Add authorized opening, committee assignment, and explicit envelope release for the confirmed workflow profile. | The opening officer can release an envelope after the deadline. The assigned committee can read released content, and unreleased envelopes stay sealed. |
| 8 | Add bilingual opening and evaluation screens and persist committee inputs against the tender's criteria. | An assigned reviewer records evaluations only for the bids and envelopes they may access. |
| 9 | Implement deterministic C# scoring with versioned input snapshots, a dedicated permission, audit records, and golden tests. | Repeating an official run on the same snapshot and engine version produces identical scores. Missing inputs and unauthorized runs are rejected. |
| 10 | Add bilingual results, the authorized award action linked to the final score snapshot, and a basic in-app notification. | An approver records an award, the supplier receives a notification, and the main workflow reaches its end from the UI. |
| 11 | Connect the FastAPI advisory stub through the bid envelope release gate and show the advisory result with a bilingual label. | The service receives only eligible released content. Calls with no eligible envelopes are blocked. Advisory output leaves scores and awards unchanged. |
| 12 | Run the end-to-end regression in English and Arabic. Verify tenant isolation, sealed files, role restrictions, audit records, and clean startup. | The full two-entity demo passes from a fresh database with test evidence for its critical controls. |
| 13 | Fix demo blockers, finalize reproducible setup and demo data, and prepare the walkthrough and any required submission artifacts. | The application starts from a fresh checkout using the written instructions. The final walkthrough is ready. |
| 14 | Rehearse from a fresh database, rerun release checks, reserve time for final fixes, and prepare the submission. | The team can replay the complete demo in the required environment and submit the verified revision. |

If a milestone slips, preserve Days 13 and 14 and reduce screen polish and optional reporting first. Keep tenant isolation, bid confidentiality, authorization, score reproducibility, and Arabic/English checks in scope. Full dashboards, email integration, purchase orders, and an external AI provider can follow the demo unless the rubric requires them.

## Git workflow

For each project prompt, review the diff and run the relevant checks, commit the prompt's changes with a descriptive message such as `feat(tenders): add bilingual tender drafts`, and push to the configured upstream. Report the commit hash, verification results, and push status. Include existing edits when the prompt explicitly covers them.
