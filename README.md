# E-Procurement System

E-Procurement System is a bilingual platform for government tenders. Multiple government entities share one deployment, with access scoped to the active entity or supplier organization.

## Project status

- **Phase 1 complete.** Sign-in, session rotation, context switching, role-based permissions, membership administration, platform audit, and Arabic and English navigation are available.
- **Phase 2 underway.** Staff can draft, edit, and publish tenders in Arabic and English. Eligible suppliers can browse published tenders and read their details in either language. PostgreSQL row-level security enforces tenant and supplier access to tender content.
- **Bilingual bid submission and sealed envelopes.** Eligible suppliers can open a published tender, save technical and financial PDFs, submit a final bid, and retrieve their files and receipt in English or Arabic.
- **Bilingual opening and evaluation.** Committee managers assign reviewers on the published tender. Opening officers release technical envelopes after closing and financial envelopes after technical review. Assigned reviewers enter compliance, quality, and quoted prices.

- **Day 9 itemized pricing and official scoring.** Tender publishers set the quantities, currency, and evaluation weights. Suppliers submit sealed unit prices and award officers record an audited ranking after financial review.
- **Day 10 awards.** Award approvers confirm a unique top-ranked bid. The winning supplier receives an in-app notification.
- **Day 11 bid advisory.** Reviewers can generate English or Arabic notes from a released bid PDF using the local FastAPI demo provider or Ollama. See the [local advisory setup](src/services/ai-advisory/README.md).

See the [14-day delivery plan](14_DAY_DELIVERY_PLAN.md) for milestones and the [project plan](PROJECT_PLAN.md) for architecture and scope.

## Technology stack

| Layer | Technology |
|-------|------------|
| Frontend | React, TypeScript, Vite, react-router-dom, i18next (en/ar, RTL) |
| Backend | ASP.NET Core Web API (.NET 10), Clean Architecture layers |
| Database | PostgreSQL 17 (Docker for local dev; EF Core + Npgsql) |
| AI advisory | FastAPI with a demo provider or local Qwen via Ollama |

## Repository structure

```
PROJECT_PLAN.md
14_DAY_DELIVERY_PLAN.md
README.md
docker-compose.yml
docs/adr/
docs/database.md
src/client/          # React + TypeScript (Vite)
src/server/          # EProcurement.sln (Domain, Application, Infrastructure, Api)
src/services/ai-advisory/   # Local FastAPI bid advisory
tests/               # Unit + integration tests
.github/workflows/ci.yml
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- EF Core CLI (`dotnet ef`, 10.x) to apply database migrations
- [Node.js](https://nodejs.org/) (LTS 22+ recommended for CI parity)
- [Docker Desktop](https://www.docker.com/) (for local PostgreSQL and Testcontainers integration tests)

## Environment configuration

From the repository root, copy the environment template and choose local PostgreSQL passwords in `.env`.

```powershell
Copy-Item .env.example .env
```

### PostgreSQL (`.env`)

| Variable | Purpose |
|----------|---------|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_PORT` | Docker PostgreSQL instance |
| `POSTGRES_MIGRATE_PASSWORD` | `eprocurement_migrate` role (EF migrations) |
| `POSTGRES_APP_PASSWORD` | `eprocurement_app` role (API runtime) |

See **[docs/database.md](docs/database.md)** for roles, connection strings, and migration commands.

### API environment variables

Set these in the PowerShell session that will run the migrations and API. Replace the password placeholders with the matching values in `.env`. Update the host, port, and database if you changed the defaults.

```powershell
$env:ConnectionStrings__App = 'Host=127.0.0.1;Port=5434;Database=eprocurement;Username=eprocurement_app;Password=<POSTGRES_APP_PASSWORD>'
$env:ConnectionStrings__Migrate = 'Host=127.0.0.1;Port=5434;Database=eprocurement;Username=eprocurement_migrate;Password=<POSTGRES_MIGRATE_PASSWORD>'

# Optional local platform administrator for the demo
$env:Seed__PlatformAdminEmail = 'admin@local.test'
$env:Seed__PlatformAdminPassword = '<choose-a-local-password>'
```

Development generates a temporary JWT signing key when `Auth__SigningKey` is empty. Set a private key of at least 32 bytes to keep sessions valid across restarts. Staging and Production require a configured key.

CORS allows `http://localhost:5173` in Development (`appsettings.Development.json`).

## PostgreSQL (Docker)

Start PostgreSQL (localhost only):

```powershell
docker compose up -d postgres
docker compose ps
```

Provision or refresh roles after password changes:

```powershell
.\scripts\database\provision-roles.ps1
```

Apply EF Core migrations (migrate role):

```powershell
dotnet ef database update --project src/server/EProcurement.Infrastructure/EProcurement.Infrastructure.csproj --startup-project src/server/EProcurement.Api/EProcurement.Api.csproj
```

Do **not** use `docker compose down -v` unless you intend to delete the database volume.

## Backend API

```powershell
dotnet restore src/server/EProcurement.sln
dotnet run --project src/server/EProcurement.Api/EProcurement.Api.csproj --launch-profile http
```

- API base URL is `http://localhost:5263`.
- `GET http://localhost:5263/health` returns `{ "status": "healthy" }`.
- Swagger UI is available in Development at `http://localhost:5263/swagger`.

### Auth (Phase 1)

| Endpoint | Description |
|----------|-------------|
| `POST /api/auth/login` | Sign in to the account's assigned organization and issue session cookies |
| `POST /api/auth/refresh` | Rotate session; requires `X-CSRF-Token` header matching `eprocurement.csrf` |
| `POST /api/auth/logout` | Revoke refresh family; CSRF required |
| `GET /api/auth/me` | Current user |
| `GET /api/auth/me/entity-memberships` | Own government membership records |
| `GET /api/auth/me/supplier-memberships` | Own supplier membership records |
| `POST /api/auth/context/entity` | Compatibility endpoint that reissues a token for the account's assigned government entity |
| `POST /api/auth/context/supplier` | Compatibility endpoint that reissues a token for the account's assigned supplier organization |
| `GET /api/me/capabilities` | Effective permissions for UI |

Administration endpoints cover platform entities, platform audit logs, entity memberships, and supplier memberships. Inspect them in Swagger or in the [Phase 1 integration tests](tests/EProcurement.IntegrationTests/Phase1/).

### Invite government and supplier users

1. Sign in as a platform administrator and open **User invitations**.
2. Choose **Government entity** or **Supplier organization**, then select the organization and role. For a new supplier, use **Add supplier organization** on the same page first. Government entities are created under **Government entities**.
3. Enter the user's email and select **Create invitation link**. Share the link privately with that person. It expires after 24 hours and stops working when the invited email has an account.
4. The recipient opens the invitation, chooses a password, and signs in. The assigned organization opens automatically.

An account can have one active organization membership across government entities and suppliers. Platform-only accounts sign in to platform scope. A supplier organization can still be eligible with multiple issuing entities.

Use **Entity Administrator** to bootstrap a government membership manager and **Procurement Officer** for the users who create and publish tenders. For tender reviewers, invite a government member without an organization-wide role and assign their technical or financial role on the tender. An entity account can have multiple roles.

Supplier accounts use **Supplier Representative**. A platform administrator can grant **Manage supplier users** while issuing an invitation or update the permission for an existing member on **User invitations**. Delegated representatives can invite coworkers, add existing accounts, and revoke ordinary memberships under **Supplier users**. Supplier organizations need an active registration with each issuing entity whose tenders they browse or bid on.

The API uses ASP.NET Core Data Protection for invitation links. Keep its key ring persistent and private when deploying or running multiple instances. Share links using the same frontend address the recipient can reach.

### Tender API

Sign in as a government user. Your active entity is set automatically. Use `/api/entities/{governmentEntityId}/tenders` as the base path.

In a tender draft, attach a requirements PDF and select **Extract from PDF**. With the local advisory model running, each proposed technical requirement includes a reason, page number, and checked source quote. Review the whole PDF, edit or add criteria, select **Confirm requirements**, then save the draft. Publishing locks the checklist and makes it visible to eligible suppliers. If the PDF is replaced after confirmation, the checklist must be confirmed again before publication.

Select **Extract items from PDF** to prepare pricing rows from the same attachment. Check each suggested item against its quoted source, complete the English and Arabic names and units, and use **Add selected items**. This appends the reviewed rows to the draft's pricing table. Save the draft to keep the rows. Suppliers enter unit prices when they submit their quotes.

| Method and path | Access and behavior |
| --- | --- |
| `GET` at the base path | Lists assigned tenders for staff and all tenders for publishers in the active entity. |
| `POST` at the base path | Requires `entity.tenders.create`. Creates a draft with a future deadline and at least one translation, and grants the creator access to that tender. |
| `GET /{tenderId}` | Returns the tender and its translations to assigned readers and authorized publishers in the entity. |
| `PATCH /{tenderId}` | Requires `tender.update` for that tender. Updates the deadline or only the languages supplied in the request. |
| `POST /{tenderId}/publish` | Requires `entity.tenders.publish`. The publisher may supply a final `submissionDeadlineUtc`. Both translations and a future deadline are required. Publication locks the draft for editing. |

Draft requests use `submissionDeadlineUtc` (an ISO 8601 timestamp with an offset) and `translations` (objects with `language`, `title`, and `description`). The supported language codes are `ar` and `en`. Create, edit, and publish actions are audited in the same database transaction as the tender change.

An active supplier member with `supplier.tenders.view_published` can list and read tenders at `/api/supplier/organizations/{supplierOrganizationId}/tenders` and `/{tenderId}` under that path. The entity must be active and the supplier's registration must be active and within its validity period. Both list endpoints accept `?page=1` and return `items` and `hasNextPage`.

### Final bid registration and receipt

Apply the database migrations before using `/api/supplier/organizations/{supplierOrganizationId}/tenders/{tenderId}/bid`.

- `POST` requires `supplier.bids.submit` and both envelope files. Send an empty body. The API derives the supplier and submitter from the active authenticated context, locks the envelope files, and returns `201 Created` with the receipt URL and `id`, `tenderId`, `supplierId`, and `submittedAtUtc`.
- Only published tenders from active entities with a current supplier registration are eligible. Unavailable tenders return `404`. A duplicate final submission or a submission at or after the deadline returns `409`.
- `GET` requires `supplier.bids.view_own` and returns the active supplier organization's receipt, including after the deadline. Requests for a different supplier organization return `403`.

### Technical and financial documents

Use `/documents/technical` or `/documents/financial` under the bid route.

- `PUT` accepts raw PDF bytes with `Content-Type: application/pdf`, up to 5 MiB per envelope. The active eligible supplier can replace a draft file until final submission or closing, whichever comes first.
- `GET` requires `supplier.bids.view_own` and returns that supplier's file as a private, non-cacheable attachment. Committee members use the separate technical opening API.
- `GET /documents` under the bid route returns the active supplier's saved envelope metadata and final receipt, if one exists. Reloading the tender page restores this state without downloading the PDFs.
- Before using the file API, set `BidDocuments__EncryptionKey` to a persistent, secret Base64-encoded 32-byte key in the API environment. Use the same key after restarts. See [ADR-003](docs/adr/ADR-003-bid-document-encryption.md) for storage and setup.

### Committee assignments and technical opening

These routes start at `/api/entities/{governmentEntityId}/tenders/{tenderId}` and require the matching active government context.

| Method and route | Behavior |
| --- | --- |
| `GET /committee` | The committee manager lists active assigned members. |
| `POST /committee` | A procurement officer sets the tender-specific roles of an active member. Send `{ "email": "reviewer@example.test", "canReviewTechnical": true, "canReviewFinancial": false }`. At least one reviewer role is required. |
| `DELETE /committee/{membershipId}` | The committee manager removes the assignment. |
| `GET /opening/technical` | An opening officer, committee manager, or assigned member reads the technical release timestamp. Null means sealed. |
| `POST /opening/technical` | An officer with opening permission releases the technical envelopes for a published tender at or after its deadline. Retries return the original release timestamp. |
| `GET /opening/technical/bids?page=1` | Assigned active committee members list final bid references and technical file availability after release. |
| `GET /opening/technical/bids/{bidId}/document` | Assigned active committee members download a final bid's technical PDF after release. |

The audit log records assignments, removals, releases, evaluations, and authorized downloads. Opening officers need the corresponding tender reviewer role to read a released envelope. The technical and financial roles can be assigned independently.

### Evaluation and financial opening

Open a published tender under **Entity tenders** and look for **Opening and evaluation**. The screen shows actions available to the opening officer, committee manager, or assigned reviewer.

- The demo uses the same criteria on every tender. Reviewers mark technical compliance as pass or fail and enter a quality score from 0 to 100 for a passing bid. The committee keeps a single current review per bid and can revise it until financial opening. Each save is audited.
- Financial opening requires a saved decision on every final bid and at least one pass. The opening officer enters one three-letter currency code for the tender. The release locks the technical reviews. Only technically passing bids can appear in the financial list or yield a financial PDF.
- Assigned reviewers confirm the submitted itemized total and can add notes. For legacy tenders without items, they enter the quoted price manually.

### Day 9 — Tender items, sealed pricing, and official scores

- In **Create tender** or **Edit draft**, add item names and units in English and Arabic, quantities, specifications, and a currency. A supporting PDF up to 5 MiB is optional. Publication freezes the items, PDF, currency, and scoring weights. The web form requires items before publishing new tenders.
- Suppliers upload the existing technical and financial envelopes and quote a tax- and delivery-inclusive unit price for every item. The API rounds each quantity × unit-price line to two decimal places, then sums the lines. Prices stay encrypted until released to the assigned reviewers for bids that passed technical evaluation. Suppliers can see their own quote on the receipt.
- Before publication, enter the technical and financial percentages. Each can range from 0 to 100 with up to two decimal places, and the two must total 100. The default is 60/40. Publication locks the weights. Technical compliance remains pass/fail, including when the technical scoring weight is zero. After financial reviewers confirm all passing bids’ totals, an **Award officer** can run official scoring. An officer who recorded a technical or financial evaluation on the tender cannot record its award.
- The lowest eligible bid total earns 100 price points. Other passing bids receive `100 × lowest eligible total ÷ bid total`. The API adds the two weighted scores and rounds the total to four decimals. Equal totals share a rank. The audit log records the scoring run and the saved ranking locks financial review.
- Tenders that were already published without items keep their existing financial review flow and use 60/40. The scoring run does not issue an award.

Under the same tender route, use `GET /opening` for status and capabilities, `PUT /opening/technical/bids/{bidId}/evaluation` for technical review, and `POST /opening/financial` for release. Assigned reviewers then use `GET /opening/financial/bids`, `GET /opening/financial/bids/{bidId}/document`, and `PUT /opening/financial/bids/{bidId}/evaluation`.

## Frontend

The Vite dev server proxies `/api` to `http://localhost:5263`.

```powershell
cd src/client
npm ci
npm run dev
```

Open `http://localhost:5173` and sign in with a provisioned user. Choose a government entity and open **Entity tenders** to create or edit drafts and publish with the relevant permissions. Choose a supplier organization and open **Published tenders** to browse its eligible tenders. The language switch changes the interface and tender content, and Arabic uses a right-to-left layout. For local setup, see [seed supplier eligibility](docs/database.md#seed-supplier-eligibility-for-the-demo).

## Tests and builds

**Backend** (from repository root):

```powershell
dotnet restore src/server/EProcurement.sln
dotnet build src/server/EProcurement.sln
dotnet test src/server/EProcurement.sln
```

**Frontend**:

```powershell
cd src/client
npm ci
npm run lint
npm run typecheck
npm test
npm run build
```

Start Docker before running the integration tests. Testcontainers provisions a fresh PostgreSQL database for migrations, authentication, tenant isolation, and tender persistence checks.

## CI

GitHub Actions workflow [`.github/workflows/ci.yml`](.github/workflows/ci.yml) builds the .NET solution, runs tests, and runs frontend lint, typecheck, tests, and build on push/PR.

## Architecture decisions

- [ADR-001 — Tenant isolation](docs/adr/ADR-001-tenant-isolation.md)
- [ADR-002 — Bilingual architecture](docs/adr/ADR-002-bilingual-architecture.md)

## Next phase

Phase 1 readiness was verified before starting Phase 2. The [delivery plan](14_DAY_DELIVERY_PLAN.md#day-1-phase-1-readiness) records the check results and the tender work scheduled next.
