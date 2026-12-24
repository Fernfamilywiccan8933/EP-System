# Day 12 verification

This report describes the Day 12 build. The cross-entity grant feature was subsequently retired. The Arabic project brief records the change for the university report.

The rehearsal ran in Microsoft Edge against the production frontend build, the ASP.NET Core API, a fresh PostgreSQL 17 database, and FastAPI using the local Qwen3.5-4B model. All 21 database migrations applied from scratch. The separate development database was already up to date.

## Browser rehearsal

| Interface | Issuing entity | Suppliers | Official outcome |
| --- | --- | --- | --- |
| English (LTR) | Education office | Cedar Furnishings and Olive Supplies | Cedar passed technical review and was awarded at 91.00. Olive's financial envelope stayed sealed. |
| Arabic (RTL) | Health services | Cedar Furnishings and Olive Supplies | Olive passed technical review and was awarded at 91.00. Cedar's financial envelope stayed sealed. |

Both runs covered staff sign-in and organization selection, creating and publishing a bilingual itemized tender with a requirements PDF, assigning a reviewer, uploading separate technical and financial PDFs for each supplier, itemized quotes and receipts, separate openings, committee evaluations, official scoring, and award confirmation. The rehearsal advanced only the disposable tender deadlines after the two final bids had arrived and after checking that opening before the deadline was refused.

The same suppliers placed bids with both entities. Browser-session API checks denied cross-entity and cross-supplier access, including after the platform administrator created an Operational report grant between the entities. An assigned reviewer could read the released technical PDF, with downloaded bytes matching the original file. Financial file and advisory requests were denied before financial opening. After opening, those requests were still denied for the bid that failed technical review. Role checks also denied opening to the reviewer, document access to the opening officer, scoring to the reviewer, and awarding to the publisher.

Local Qwen returned technical review notes before scoring and financial review notes after the award in each language. The browser rehearsal compared the stored scoring and award responses before and after financial advisory and found both unchanged. In each run, the winning supplier received the award notification and the losing supplier's inbox lacked that tender. Receipt, results, award and inbox screens fit at 320 CSS px. The platform audit page showed the scoped grant with localized entity names and also fit at 320 CSS px. Platform audit access was allowed to the platform administrator and denied to publishers.

## Database audit and automated checks

- The browser-generated database records showed ten procurement audit action types for each tender. The checks matched the actor role, issuing entity and correlation ID for publication, committee assignment, both openings, evaluations, document access, scoring and award. Each tender had one scoring event, one award event and two advisory document accesses scoped to the released envelopes of the winning bid.
- The integration suite now runs the two-entity, two-bidder scenario using both request languages. It checks supplier eligibility across the two catalogs, localized sealed-envelope errors, the advisory payload language, permissions, tender audit attribution and the stored outcome. A separate case still verifies that a tied top rank holds the award.
- Results were 26 .NET unit tests, 52 PostgreSQL integration tests, 36 frontend tests and 3 FastAPI tests passed. Frontend lint, type checking and the production build passed. The runs reported existing frontend lint and bundle-size warnings and existing .NET dependency notices.
