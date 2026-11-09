# E-Procurement System — Project Plan

**Document type:** Greenfield planning (no implementation without explicit approval)  
**Last revised:** Traceability §21 ref; Phase 6 AI completion criteria; envelope gate test 3 (FastAPI never called)

---

## Document traceability

| Label | Meaning |
|-------|---------|
| **Confirmed** | Fixed project requirement (see Section 2) |
| **Recommendation** | Technical choice proposed for this project; may change before implementation |
| **Assumption** | Working hypothesis until supervisor or stakeholder confirms |
| **Open question** | Must not be implemented as hard business rule until confirmed (Section 21) |

---

## 1. Project overview

### 1.1 Purpose

A government electronic procurement and tender management platform supporting **multiple independent government entities** on one central platform, with **foundational tenant isolation**, **authenticated** tender access (no public tender portal in initial scope), **bilingual** Arabic (RTL) and English (LTR), **confidential bids** until authorized opening, **deterministic official scoring in C#**, and **advisory-only AI** via a separate FastAPI service.

### 1.2 Success criteria (high level)

- Each entity manages tenders, users, committees, and procurement autonomously; data is isolated by default.
- Central platform administrators manage the platform and cross-entity operations only through explicit, audited mechanisms.
- Suppliers authenticate before viewing tenders or submitting bids.
- Official scores and rankings are produced **only** by the C# scoring engine; AI outputs are advisory and never alter official state.
- Sensitive actions (bid access, opening, scoring, awards, cross-entity access) are auditable.

```mermaid
flowchart TB
  subgraph clients [Clients]
    WebApp[React_TS_WebApp]
  end
  subgraph core [Core_Platform]
    API[ASP_NET_Core_WebAPI]
    DB[(PostgreSQL_RLS)]
    Blob[Tenant_Prefixed_Storage]
    Jobs[Tenant_Aware_Jobs]
    API --> DB
    API --> Blob
    API --> Jobs
  end
  subgraph ai [Advisory_Only]
    AISvc[FastAPI_No_DB_Access]
  end
  WebApp -->|HTTPS_JWT| API
  Jobs -->|internal_HTTP_gated| AISvc
```

---

## 2. Confirmed requirements and decisions

| Area | Decision | Status |
|------|----------|--------|
| Multi-entity scope | Per-entity tenders, users, committees; central platform administration | **Confirmed** |
| Isolation | Entity data isolated; cross-entity access only via explicit grants | **Confirmed** |
| Portal | Login required; no unauthenticated public tender browsing in v1 | **Confirmed** |
| Languages | Arabic + English; RTL/LTR; multilingual content in DB/API where needed | **Confirmed** |
| Stack | React+TS, ASP.NET Core Web API (.NET 10), PostgreSQL, FastAPI, Git/GitHub | **Confirmed** |
| Official scoring | C# only: deterministic, explainable, auditable | **Confirmed** |
| AI | Advisory only; separate service; no procurement authority | **Confirmed** |
| Greenfield | No reuse of prior implementation source code | **Confirmed** |

---

## 3. Supporting technology recommendations

| Technology | Status | Rationale |
|------------|--------|-----------|
| ASP.NET Identity + JWT (access + refresh) | **Recommendation** | Standard auth; permission claims; backend enforcement |
| FluentValidation | **Recommendation** | Request validation in Application layer |
| EF Core 10 + Npgsql | **Recommendation** | Aligns with layered backend; PostgreSQL native |
| PostgreSQL RLS | **Recommendation** | Defense-in-depth tenant isolation from first tenant tables |
| Tenant-prefixed object storage + API-mediated download | **Recommendation** | Avoid storage URL IDOR; entity-scoped keys/paths |
| i18next + react-i18next | **Recommendation** | Phase 0 translation infrastructure |
| Logical CSS (Tailwind or MUI + logical properties) | **Recommendation** | RTL/LTR without duplicate layouts |
| OpenAPI (Swagger) | **Recommendation** | Client and AI contract documentation |
| xUnit + WebApplicationFactory + Testcontainers | **Recommendation** | Integration tests including isolation |
| Playwright | **Recommendation** | E2E with Arabic/English and `dir` checks |
| Serilog + correlation IDs | **Recommendation** | Audit-friendly logs (no bid body content) |
| DB-backed job queue (outbox table) | **Recommendation** | Tenant-aware async work; AI jobs carry `GovernmentEntityId` |
| Redis | **Recommendation (optional later)** | Not required for MVP |

---

## 4. System actors, roles, and permissions

### 4.1 Permission scopes

Permissions are enforced in **five scopes** (backend is authoritative; UI reflects capabilities only):

1. **Platform** — `platform:*` (no default tenant context; heavily audited)
2. **Entity** — `entity:*` (requires valid `GovernmentEntityId` in request context)
3. **Tender** — `tender:{tenderId}:*` (assignment table; e.g. TenderCreator on one tender)
4. **Committee** — `committee:{committeeId}:*` (evaluation forms, post-opening bid views per policy)
5. **Supplier organization** — `supplier:*` (supplier users; no entity tenant context for submission ownership)

**Confirmed:** Backend must enforce all scopes independently of frontend navigation.

### 4.2 Role definitions and restrictions

| Role | Scope | Responsibilities | Explicit restrictions |
|------|--------|------------------|------------------------|
| **PlatformAdministrator** | Platform | Create/suspend entities, platform configuration, view cross-entity operational reports, manage `CrossEntityGrant` | Does not participate in entity procurement decisions by default; privileged reads/writes are **audited**; no routine access to sealed bid content |
| **EntityAdministrator** | Entity | Entity users, role assignments, entity settings, supplier eligibility workflow (per policy) | Cannot override bid confidentiality or opening rules without assigned opening/evaluation roles |
| **ProcurementOfficer** | Entity | Tender pipeline coordination, publication (if permitted), scheduling, award workflow preparation | Does **not** automatically hold `entity.scoring.run_official`; **Assumption:** final award may require **AwardApprover** |
| **TenderCreator** | Entity / tender | Draft tender, documents, criteria drafts | Cannot publish, open bids, or run official scoring unless explicitly granted |
| **BidOpeningOfficer** | Entity / tender | Execute authorized opening transition | Cannot modify evaluation criteria or official scores |
| **CommitteeMember** | Committee | Enter evaluation inputs post-opening (per workflow profile) | No sealed bid access pre-opening; **cannot approve final award** unless also **AwardApprover** (supervisor confirmation) |
| **CommitteeChair** | Committee | Coordinate committee evaluation, consolidate committee notes | Same as CommitteeMember; chair does **not** imply award authority |
| **FinancialReviewer** | Entity / tender | Financial envelope review per workflow | Does **not** automatically hold `entity.scoring.run_official`; envelope access only when **WorkflowProfile** permits — **pending supervisor decision** |
| **AwardApprover** | Entity / tender | Record final award decision | Separate role; not merged with committee chair by default |
| **SupplierOrgAdmin** | Supplier org | Company profile, supplier users, bid submission oversight | No access to other suppliers’ bids or entity internal drafts |
| **SupplierUser** | Supplier org | View published tenders, submit/manage own org bids per rules | No committee or entity admin capabilities |
| **AuthorizedAuditor** | Platform or entity (granted) | Read audit trails and reports | Sealed bid content access **open question** |

### 4.3 Role–permission matrix (summary)

**Platform permissions**

| Permission | PlatformAdministrator |
|------------|:---------------------:|
| `platform.entities.create` | ✓ |
| `platform.entities.suspend` | ✓ |
| `platform.entities.configure` | ✓ |
| `platform.cross_entity_grant.manage` | ✓ |
| `platform.audit.read` | ✓ |
| `platform.reports.cross_entity` | ✓ |
| `platform.users.break_glass` | ✓ (audited) |

**Entity permissions** (typical assignments; exact mapping in seed data)

| Permission | EntityAdmin | ProcurementOfficer | TenderCreator | BidOpeningOfficer | AwardApprover | FinancialReviewer |
|------------|:---:|:---:|:---:|:---:|:---:|:---:|
| `entity.users.manage` | ✓ | — | — | — | — | — |
| `entity.settings.manage` | ✓ | — | — | — | — | — |
| `entity.supplier.eligibility.manage` | ✓ | ✓* | — | — | — | — |
| `entity.tenders.create` | ✓ | ✓ | ✓ | — | — | — |
| `entity.tenders.publish` | ✓ | ✓* | — | — | — | — |
| `entity.tenders.manage_committee` | ✓ | ✓ | — | — | — | — |
| `entity.bids.open` | — | ✓* | — | ✓ | — | — |
| `entity.evaluation.submit` | — | — | — | — | — | ✓ |
| `entity.scoring.run_official` | — | — | — | — | — | — |
| `entity.awards.decide` | — | — | — | — | ✓ | — |
| `entity.audit.read` | ✓ | ✓* | — | — | — | — |

\*May be delegated per entity policy — **open question**.

**Scoring permission (`entity.scoring.run_official`):** **Confirmed** as an **independently assignable** entity permission (via role seed, custom entity role, or explicit `TenderRoleAssignment` if policy allows). It is **not** implied by **ProcurementOfficer**, **FinancialReviewer**, **CommitteeMember**, or **CommitteeChair** unless explicitly granted.

**Tender-specific** (via `TenderRoleAssignment`)

| Permission | Notes |
|------------|--------|
| `tender.update` | Draft/edit while status allows |
| `tender.view_internal` | Entity staff; not suppliers |
| `tender.documents.manage` | Metadata + upload within draft/review |

**Committee-specific** (via `CommitteeMembership`)

| Permission | Notes |
|------------|--------|
| `committee.bids.view_opened` | After opening, per profile (may split into `view_technical` / `view_financial`) |
| `committee.bids.view_technical` | Technical envelope when `TechnicalVisibilityLifted` |
| `committee.bids.view_financial` | Financial envelope when `FinancialVisibilityLifted` |
| `committee.evaluation.record` | Per criterion inputs; not official score override |

**Supplier organization**

| Permission | SupplierOrgAdmin | SupplierUser |
|------------|:----------------:|:------------:|
| `supplier.org.manage` | ✓ | — |
| `supplier.users.manage` | ✓ | — |
| `supplier.tenders.view_published` | ✓ | ✓ |
| `supplier.bids.submit` | ✓ | ✓ |
| `supplier.bids.view_own` | ✓ | ✓ |
| `supplier.bids.withdraw` | ✓* | ✓* |

\*Subject to configurable rule — **open question**.

### 4.4 Multi-entity user membership

- **User** — global identity (one login). **Confirmed**
- **EntityMembership** — `UserId` + `GovernmentEntityId` + entity roles
- **SupplierMembership** — `UserId` + `SupplierId` + supplier roles
- **JWT / session** carries: `sub`, `active_entity_id` (government users), `supplier_org_id` (supplier users), flattened permission claims derived server-side
- **Entity context switch** — server validates membership before accepting new context; all queries use resolved tenant

---

## 5. Supplier and government entity relationships

### 5.1 Conceptual model (**Confirmed** structure, **open** policies)

| Concept | Description |
|---------|-------------|
| **Supplier** | Global organization record (legal identity). A supplier may interact with **multiple** government entities. |
| **SupplierUser** | User linked via **SupplierMembership** to one or more supplier orgs. |
| **GovernmentEntity** | Independent tenant; owns tenders, committees, entity users. |
| **EntitySupplierRegistration** | Per-entity link: eligibility status, prequalification grade, valid-until, entity-specific supplier code, attachments. |

**Recommendation:** Published tenders check `EntitySupplierRegistration` when entity policy requires prequalification (**open question**).

**Assumption:** Supplier account registration may be global; **entity approval** may be required before first bid on that entity’s tenders.

```mermaid
erDiagram
  Supplier ||--o{ SupplierMembership : has
  User ||--o{ SupplierMembership : works_for
  GovernmentEntity ||--o{ EntitySupplierRegistration : registers
  Supplier ||--o{ EntitySupplierRegistration : eligible_for
  GovernmentEntity ||--o{ Tender : owns
  Tender ||--o{ Bid : receives
  Supplier ||--o{ Bid : submits
```

---

## 6. Business workflows

### 6.1 Platform and entity onboarding

1. **PlatformAdministrator** creates **GovernmentEntity** (tenant record + storage namespace).
2. **EntityAdministrator** invited; configures default language, workflow profile reference, document types.
3. Suppliers register (global) and/or apply per entity (**open question**).

### 6.2 Tender lifecycle stages

| Stage | Responsible | Required permissions | Outputs | Audit |
|-------|-------------|----------------------|---------|-------|
| Creation / draft | TenderCreator | `tender.update`, `entity.tenders.create` | Draft tender, translations, criteria draft | Create/update tender |
| Internal review | Entity approver role **TBD** | `entity.tenders.submit_for_approval` **TBD** | Approval or return | Status change |
| Publication | ProcurementOfficer | `entity.tenders.publish` | `Published` tender | Publish event |
| Supplier participation | SupplierUser | `supplier.tenders.view_published` | Intent to bid (**optional**) | Login/view metadata |
| Bid submission | SupplierUser | `supplier.bids.submit` | Sealed **Bid** | Submit + file audit |
| Deadline | System | — | `ClosedForSubmission` | Lock job |
| Opening | BidOpeningOfficer | `entity.bids.open` | `Opened`; confidentiality lift per rule | Opening ceremony record |
| Evaluation | Committee / FinancialReviewer | `committee.*`, `entity.evaluation.submit` | **EvaluationRecord** (inputs only) | Per-field audit optional |
| Official scoring | User with `entity.scoring.run_official` only | `entity.scoring.run_official` | **OfficialScore** | **ScoringExecutionAudit** (explicit request) |
| AI advisory | System job (post-gate) | Internal service identity | **AiAnalysisRecord** | Job + access log |
| Award | AwardApprover | `entity.awards.decide` | **AwardDecision** | Award audit |
| Notification | System | — | In-app / email **TBD** | Notification log |
| PO / contract | ProcurementOfficer | `entity.po.create` **TBD** | **PurchaseOrder** **TBD** | PO audit |

### 6.3 Tender lifecycle statuses

| Status | Description |
|--------|-------------|
| `Draft` | Editable |
| `PendingInternalApproval` | Internal review |
| `RejectedInternally` | Returned |
| `ApprovedForPublication` | Ready to publish |
| `Published` | Accepting bids until deadline |
| `ClosedForSubmission` | Deadline passed; not opened |
| `OpeningInProgress` | Opening started |
| `Opened` | Authorized roles may view bid content per policy |
| `UnderTechnicalEvaluation` | Optional phase |
| `UnderFinancialEvaluation` | Optional phase |
| `UnderCommitteeReview` | Human review |
| `ScoringCompleted` | Official scores finalized |
| `AwardPending` | Awaiting decision |
| `Awarded` | Winner recorded |
| `Cancelled` / `Archived` | Terminal |

**WorkflowProfile** (entity or tender level) enables/disables phases — **open question** which profiles the university requires.

**BidStatus:** `Draft`, `Submitted`, `Withdrawn` (if allowed), `Locked`, `Opened`, `Disqualified` (human/rule-based, not AI), `Awarded`, `NotAwarded`.

---

## 7. Multi-entity architecture and tenant isolation

### 7.1 Strategy (**Recommendation**)

**Shared PostgreSQL database, shared schema, `GovernmentEntityId` on all tenant-owned rows**, with **application enforcement** and **PostgreSQL RLS** from the first migration that creates tenant data.

| Option | Isolation | Fit |
|--------|-----------|-----|
| DB per tenant | Strongest | Too heavy for university MVP |
| Schema per tenant | Strong | Migration duplication |
| **Shared schema + TenantId + RLS** | Strong when combined | **Recommended** |

### 7.2 Isolation controls (layered)

| Layer | Control |
|-------|---------|
| API | `TenantResolutionMiddleware`: JWT `active_entity_id` must match route/body tenant; reject mismatch |
| Application | Every command validates `ITenantContext` against resource `GovernmentEntityId` |
| EF Core | **Global query filters** on `ITenantEntity`; `DbContext` sets `CurrentTenantId`; platform policies use explicit `IgnoreQueryFilters()` only in audited services |
| PostgreSQL | **RLS** on tenant tables; normal API/job **application DB role must not** have `BYPASSRLS` (see §7.2.1). Optional separate break-glass DB role only for audited platform ops |
| Jobs | Job payload **must** include `GovernmentEntityId`; worker sets tenant context before DbContext use |
| Storage | Path pattern `{governmentEntityId}/{tenderId}/{bidId}/...`; API never returns long-lived public URLs without auth check |
| Cross-entity | **`CrossEntityGrant`**: source entity, target entity, scope enum, expiry, created by platform admin; all usage audited |
| Platform admin | Break-glass and cross-entity reporting via dedicated policies; **FileAccessAudit** for any bid document access |

### 7.2.1 PostgreSQL RLS and connection pooling (**Recommendation**)

| Rule | Detail |
|------|--------|
| Application role | The role used by ASP.NET Core and tenant-aware workers **must not** bypass RLS (`BYPASSRLS` unset). RLS policies enforce `GovernmentEntityId` against `current_setting('app.current_tenant', true)`. |
| Break-glass (optional) | A **separate** low-usage DB role with `BYPASSRLS` may exist for audited platform maintenance only — never the default connection string for request handling. |
| Tenant context scope | Set `app.current_tenant` at the **start of each transaction** (or unit-of-work), via `SET LOCAL` within an explicit transaction **Recommendation**, so the setting does not leak to the next lease of a pooled connection. |
| Pool reuse | On connection open/return: reset session state (`DISCARD ALL` or equivalent interceptor) so a recycled connection never retains a prior tenant’s `app.current_tenant`. |
| Platform requests | When no entity tenant applies, use a dedicated policy path (fail closed for tenant tables, or set a documented platform sentinel only in audited services) — never “empty” tenant on tenant data. |
| Jobs | Same rules: worker opens transaction, `SET LOCAL`, runs work, commits; always assert `GovernmentEntityId` on job payload. |

**Mandatory integration tests (Phase 1+):** missing `app.current_tenant` (expect deny/empty), wrong tenant context for a resource (expect deny), and **connection-pool tenant leakage** (sequential requests for tenant A then B on shared pool without reset must not return cross-tenant rows).

### 7.3 Cross-entity reporting

- **Recommendation:** Platform reports use aggregated/anonymized views or explicit grant to read another entity’s operational metrics — never implicit join across tenants.
- Entity users see **only** their tenant unless grant exists.

### 7.4 Phase allocation for tenant isolation (**Confirmed planning**)

| Protection | Phase 0 | Phase 1 | Later hardening |
|------------|---------|---------|-----------------|
| ADR + conventions (`ITenantEntity`, no raw queries without tenant) | ✓ | | |
| EF global query filters + integration tests | | ✓ | |
| Tenant middleware + command validators | | ✓ | |
| PostgreSQL RLS + transaction-scoped `SET LOCAL` + pool reset interceptor | | ✓ | Policy tuning per table |
| RLS/pool integration tests (missing/wrong tenant, pool leakage) | | ✓ | Expanded each phase |
| Tenant-aware job runner | | ✓ (infrastructure) | More job types |
| Tenant-prefixed storage + access checks | | ✓ (contract) | Full encryption Phase 3 |
| `CrossEntityGrant` + platform audit UI | | ✓ (data model + API) | Reporting dashboards Phase 8 |
| Periodic isolation penetration test suite | | ✓ | Expanded in each phase |

**Confirmed:** Tenant isolation design is **not** deferred to a “later hardening only” mindset; RLS and EF filters are **Phase 1** deliverables.

---

## 8. Bid confidentiality

### 8.1 Principles (**Confirmed**)

- Submitted bids are confidential until an **authorized opening** transition.
- AI service **must not** receive unopened bid content (**Confirmed**).
- Confidentiality enforced at API, application, storage, jobs, and AI gateway.

### 8.2 Permissions

| Action | Who | Precondition |
|--------|-----|--------------|
| Create bid draft | SupplierUser (own org) | Tender `Published`, registration/eligibility satisfied |
| Upload bid documents | SupplierUser | Bid in `Draft` or policy allows replace until deadline |
| Submit bid | SupplierUser + `supplier.bids.submit` | Before deadline; entity registration valid |
| View own submitted bid (metadata) | SupplierUser | Own `SupplierId`; may exclude competitor pricing visibility rules **TBD** |
| View bid **content** (files, prices) | Roles with envelope-specific permission | Deadline closed; official opening recorded; per-envelope visibility lifted (§8.4.1) |
| Download bid file | Authorized roles | `FileAccessAuthorizationService` + `FileAccessAudit` |
| AI analysis on bid | Internal worker | `AiDataReleaseGate` passes per-envelope checks (§8.10.1); at least one eligible envelope with lifted visibility |

### 8.3 Modification and withdrawal (**Assumption:** configurable)

| Rule | Implementation approach |
|------|-------------------------|
| Edit before deadline | **EntityBidPolicy** flag `AllowBidAmendmentUntilDeadline` |
| Withdraw before deadline | Flag `AllowBidWithdrawal`; status → `Withdrawn`; audit |
| No changes after deadline | Domain guard on `ClosedForSubmission` |

Supervisor must confirm actual rules (Section 21).

### 8.4 Pre-opening restrictions

- API returns **404 or 403** (policy choice: prefer **403** for authorized but wrong phase) for bid file endpoints when not opened — **Recommendation:** 403 for authenticated unauthorized phase, 404 for cross-tenant IDOR.
- Evaluation and committee endpoints disabled until opening.
- Background jobs: classifier rejects AI/export jobs on confidential bids.
- Search/index: no full-text index of bid bodies in shared indexes without encryption **Recommendation**.

### 8.4.1 Deadline, opening, and envelope visibility (distinct concepts)

These are **separate** states/permissions. Exact rules are **configurable** via **WorkflowProfile** and **EntityBidPolicy** — **pending supervisor confirmation**; the platform must not hard-code one legal opening procedure.

| Concept | Meaning | Typical status / flag | Access impact |
|---------|---------|----------------------|---------------|
| **Submission deadline closure** | No new submissions; existing bids locked | `ClosedForSubmission` | Suppliers cannot amend (unless policy flag allows — §8.3); bid content still **confidential** |
| **Official bid opening** | Authorized opening act recorded | `OpeningInProgress` → `Opened` (or sub-states) | Does **not** by itself grant every role all documents; unlocks **configured** visibility gates |
| **Technical-envelope access** | Permission to view technical bid documents / inputs | e.g. `BidDocument.EnvelopeType = Technical` + `TechnicalVisibilityLifted` | Granted only to principals with explicit permission **and** profile gate (e.g. `committee.bids.view_technical`) |
| **Financial-envelope access** | Permission to view financial/pricing content | e.g. `Financial` + `FinancialVisibilityLifted` | Often after technical phase — **pending supervisor decision**; requires `committee.bids.view_financial` or equivalent |

**Confirmed:** Tender transition to `Opened` does **not** automatically grant **all** committee members access to **all** bid content (technical and financial). Access is enforced per envelope type, assignment, and workflow profile.

### 8.5 Opening authorization

- Only principals with `entity.bids.open` (and tender assignment if used) may call `OpenTender` / `OpenLot` / envelope-specific open actions per **WorkflowProfile**.
- Requires tender in `ClosedForSubmission` (or allowed early opening — **open question**).
- Records: `OpeningEvent` (who, when, witness notes field optional), status transitions per profile; `ConfidentialityState` and per-envelope visibility flags updated **explicitly** (not implicit “all open”).

### 8.6 Post-opening access

- Committee members: only envelopes and lots covered by **CommitteeMembership** + `committee.bids.view_technical` / `committee.bids.view_financial` (or unified `view_opened` where profile collapses envelopes — **configurable**).
- Financial reviewer: financial envelope only when `FinancialVisibilityLifted` and role permits — not automatically on tender `Opened`.
- Suppliers: **typically** no access to other bidders’ content (**Assumption**); may see own opened submission — **open question**.

### 8.7 Encryption and key management

**Minimum requirements for MVP (bid documents):**

| Layer | Requirement | MVP tag |
|-------|-------------|---------|
| In transit | TLS for all client/API and internal API/AI calls | **MVP essential** |
| At rest (storage) | Provider/object-store encryption enabled for bid blob storage | **MVP essential** |
| Access control | No direct public URLs; decryption only via authorized API stream after §8 gates | **MVP essential** |
| Application-level encryption | Encrypt bid blob bytes before write using a **Data Encryption Key (DEK)** wrapped by a **Key Encryption Key (KEK)** held outside the repo | **Security decision (ADR required)** — see below |
| Per-entity keys | Separate DEK (or equivalent) per `GovernmentEntityId` for bid documents | **Security decision (ADR required)** — see below |

**Key-management boundary:** Application code stores **ciphertext** and key **references** (e.g. `KeyVersion`, `EntityDataKeyId`) only. **KEK material** lives in environment secrets, university KMS, or HSM — never in source control. Rotation and custody follow university policy — **pending supervisor decision**.

**Documented choices (not silent omissions):** Before Phase 3 bid storage is implemented, record **ADR-003 Document Encryption** with an explicit decision for each of:

1. Storage-provider-only encryption **vs** additional application-level encryption for bid blobs.
2. Single deployment-wide DEK **vs** per-entity keys for bid documents.

Until ADR-003 is approved, implementation uses **MVP essential** rows only; enhanced rows remain planned capability, not dropped.

University/key custody policy — **open question** (§21).

### 8.8 Secure document download

- **No** direct unauthenticated storage URLs to clients.
- API streams file after: tenant check, tender/bid authorization, confidentiality state, opening check.
- Short-lived signed URL optional **only** if bound to user session and single object — prefer streaming through API for MVP.

### 8.9 File access audit

**FileAccessAudit** fields: `Timestamp`, `UserId`, `GovernmentEntityId`, `BidId`, `DocumentId`, `Action` (View/Download), `IpAddress`, `CorrelationId`, `Outcome`.

### 8.10 Threat channels

| Channel | Mitigation |
|---------|------------|
| REST API | Policies + resource handlers checking confidentiality and per-envelope visibility (§8.4.1) |
| Storage URLs | Opaque IDs; API gateway only |
| Background jobs | Tenant + envelope visibility assert at dequeue |
| AI integration | `AiDataReleaseGate` in Core API: envelope-aware payload build (§8.10.1) |

### 8.10.1 `AiDataReleaseGate` — envelope-level release (**Confirmed**)

The gate must **not** rely solely on overall `Bid.ConfidentialityState` or aggregate tender `Opened` status. It evaluates **each envelope** against **WorkflowProfile**, opening records, and visibility flags before any FastAPI call.

**Per-envelope rules:**

- Evaluate **Technical** and **Financial** (and any other configured envelope types) **separately**.
- **Technical envelope opened / visibility lifted** does **not** authorize sending **financial-envelope** documents to AI.
- Payload construction includes **only** `BidDocument` rows whose `EnvelopeType` has **explicitly lifted** visibility per the applicable **WorkflowProfile** and recorded opening/visibility event.
- Before building the payload, validate: **tender**, **bid**, **envelope type**, relevant **OpeningEvent** / visibility transition, tenant context, and (for external provider) existing approval flags (§11.4 — unchanged).
- If **no** envelope is eligible, **no** bid document content is sent to FastAPI (job fails closed or records `NoEligibleEnvelope`).

**Mandatory integration tests (Phase 3 gate stub, Phase 6 full):**

1. Technical visibility lifted, financial **not** lifted → AI receives **technical content only** (assert financial blobs absent from payload).
2. Financial visibility lifted **later** → financial content included **only after** that explicit transition (re-run analysis or incremental job per policy).
3. **Neither** technical nor financial visibility lifted → **FastAPI endpoint is never called** (assert zero outbound HTTP to AI service; empty outbound requests are **not** acceptable).

See also §11.3 and Phase 6 tests.

```mermaid
sequenceDiagram
  participant Sup as SupplierUser
  participant API as Core_API
  participant Store as Storage
  participant Job as BackgroundJob
  participant AI as FastAPI
  Sup->>API: SubmitBid
  API->>Store: Store_encrypted_blob
  Job->>API: Request_AI_analysis
  API->>API: Gate_not_opened_reject
  Note over API,AI: No payload sent
  API->>API: OpenTender_authorized
  Job->>API: Request_AI_analysis
  API->>API: Gate_envelope_visibility_only
  API->>AI: HTTPS_technical_only_if_lifted
  AI-->>API: Advisory_JSON_only
```

---

## 9. Bilingual architecture (Arabic / English)

### 9.1 Requirements (**Confirmed**)

- Full application Arabic and English; RTL for Arabic, LTR for English.
- Language switching app-wide.
- Tender **content** via DB translations, not duplicated UI trees.

### 9.2 Phase 0 foundation (**Confirmed planning**)

| Item | Deliverable |
|------|-------------|
| i18next | Installed and configured in React shell |
| `lang` and `dir` | Set on `<html>` on locale change |
| Logical CSS | Project rule: prefer `margin-inline-*`, `padding-inline-*`, `inset-inline-*` |
| Locale routing or context | User preference persisted (profile + localStorage) |
| API | `Accept-Language` header for localized error messages |
| Tests | Smoke test: render shell in `ar` and `en`, assert `dir` |

### 9.3 UI patterns

- Navigation, forms, tables, dialogs: use shared layout primitives that respect `dir`.
- Icons with direction (chevrons): mirror where needed via CSS `transform` or directional components.
- Dates/numbers: `Intl` APIs with active locale.

### 9.4 Database-backed tender content

- **TenderTranslation**: `Language` (`ar` | `en`), `Title`, `Description`, rich text fields.
- API returns requested language with fallback chain (**Recommendation:** entity default → `en`).

### 9.5 Per-phase bilingual acceptance

Every phase that introduces UI **must** include:

- All new strings in both `ar` and `en` resource files.
- Manual or automated check: no hardcoded user-visible strings.
- RTL layout check for new screens (Playwright or checklist).
- Tender content: both languages creatable where applicable.

---

## 10. Official C# scoring engine

### 10.1 Authority (**Confirmed**)

Only the **C# scoring engine** produces **OfficialScore** and official **Rank**. AI does not supply score inputs, modify scores, or influence ranking.

### 10.2 Engine placement

- **Domain/Application:** `IScoringEngine` interface; pure deterministic logic in dedicated assembly (no AI, no HTTP references).
- **Infrastructure:** Persists results; never recalculates outside engine except explicit `ReRunScoring` command (authorized, audited).

### 10.3 Configurable evaluation criteria

| Concept | Description |
|---------|-------------|
| **EvaluationCriterion** | Weight, type (`Numeric`, `BooleanPassFail`, `Formula`, **TBD** types), `Order`, `ConfigJson` (min/max, thresholds) |
| **Criterion set** | Snapshotted at scoring time into **ScoringInputSnapshot** |

Weights **Recommendation:** normalize to sum 100 or use explicit total weight in formula; document in criterion set.

### 10.4 Weighted scoring

- `TotalScore = Σ (criterionScore × normalizedWeight)`
- Per-criterion score computed by typed handler registered in engine (**Strategy** pattern per criterion type).

### 10.5 Pass/fail criteria

- **WorkflowProfile** may require `MustPassTechnical` before financial scores count — **open question**.
- Engine supports `PassFail` criteria: failure may flag bid as `TechnicallyNonCompliant` in snapshot without AI disqualification.

### 10.6 Missing or invalid inputs

| Situation | Engine behavior (**Recommendation**) |
|-----------|--------------------------------------|
| Missing required input | Scoring run **fails** with explicit validation errors; no partial official score persisted |
| Optional missing | Policy in criterion config: treat as 0, exclude, or fail — **supervisor confirmation** |
| Out of range | Validation error before calculation |

### 10.7 Decimal precision and rounding

- Store scores as `decimal` in DB; use **MidpointRounding** policy fixed per engine version (document in `ScoringEngineVersion`).
- Display rounding (2 dp) separate from stored precision.

### 10.8 Tie-breaking

- **Not assumed.** Config placeholder: `TieBreakRule` enum in snapshot (`None`, `LowestPrice`, `EarliestSubmission`, etc.) — **open question**.

### 10.9 Versioning

- `ScoringEngineVersion` string (semver) on every run.
- Criterion **snapshot** includes full config JSON at run time.

### 10.10 Immutable snapshots and reproducibility

- **ScoringInputSnapshot**: tender id, bid id, criterion definitions hash, evaluation inputs JSON, created at scoring request.
- **OfficialScore**: `InputHash` (SHA-256 of canonical snapshot), `EngineVersion`, `ComputedAt`, breakdown JSON.
- Re-run with **same snapshot + version** yields **identical** scores (golden tests).

### 10.11 Audit records

**ScoringExecutionAudit**: `UserId`, `GovernmentEntityId`, `TenderId`, `SnapshotId`, `EngineVersion`, `InputHash`, `Outcome`, `DurationMs`.

### 10.12 Scoring execution authorization (**Confirmed**)

- Only principals with **`entity.scoring.run_official`** may invoke `RunOfficialScoring` / `ReRunScoring` (when policy allows re-run).
- Each execution is an **explicit, audited request**: command records requesting `UserId`, timestamp, tender/bid scope, and links to resulting `ScoringExecutionAudit` and `ScoringInputSnapshot`.
- Assignment is **independent** of ProcurementOfficer, FinancialReviewer, and committee roles unless an administrator explicitly grants the permission.
- UI and API both reject unauthorized runs; no background auto-scoring without a documented system identity and policy — **pending supervisor decision** if batch scoring is required.

---

## 11. AI service architecture (advisory only)

### 11.1 Boundaries (**Confirmed**)

- FastAPI: advisory analysis only.
- **No** direct PostgreSQL access; **no** official decisions.
- Core API owns data, confidentiality gate, and persistence in `AiAnalysisRecord`.

### 11.2 Communication

- Internal HTTPS; mTLS or HMAC-signed requests.
- Correlation: `analysis_request_id`, `GovernmentEntityId`, `TenderId`, optional `BidId`.

### 11.3 Confidentiality gate (Core API)

`AiDataReleaseGate` (§8.10.1) runs **before** any outbound AI call. Overall tender/bid confidentiality state and aggregate status may inform eligibility but **do not replace** per-envelope checks.

**Envelope-level checklist (all applicable steps):**

1. Resolve **tender**, **bid**, requested scope, and **envelope type(s)** for the analysis job.
2. For each candidate envelope, confirm visibility was **explicitly lifted** per **WorkflowProfile** and recorded opening/visibility event (§8.4.1).
3. **Exclude** documents from envelopes whose visibility is not lifted (e.g. financial remains blocked when only technical is opened).
4. If **zero** eligible envelopes → **abort**; send **no** bid content to FastAPI.
5. **Input minimization:** within eligible envelopes only, send extracts needed for summary/compare, not entire archive if avoidable.
6. **Redaction** configurable (PII patterns — **Recommendation**).
7. **External provider:** unchanged — `AllowExternalAiForOpenedBids` and related settings (§11.4) apply in addition to envelope gate (default external off).

**Mandatory integration tests:** same three scenarios as §8.10.1 (technical-only, financial after later lift, neither envelope lifted → **FastAPI never called**).

### 11.4 Provider configuration

- `AiProvider` setting: `Stub` | `Local` | `External`.
- **External** requires explicit `AllowExternalAiForOpenedBids` flag (**default false** — **Assumption** until university approves).

### 11.5 Prompt injection and untrusted content

- Treat supplier PDF/text as **untrusted**; system prompts forbid following instructions embedded in documents.
- Sandboxed parsing; limit token size; no tool execution from model on production DB.

### 11.6 Response handling

- JSON schema validation; reject malformed responses.
- Store: `ModelId`, `PromptVersion`, `ResponseSchemaVersion`, raw JSON, `Disclaimer`, `NonAuthoritative: true`.
- **No** fields like `official_rank` or `recommended_winner` persisted as authority — narrative only, clearly labeled in UI.

### 11.7 Failure handling

- Timeouts/circuit breaker; status `Failed`; official workflow continues.
- UI: “Advisory unavailable” — does not block scoring or award.

### 11.8 UI labeling

- Separate panel: “AI Advisory — not used for official scoring or award.”

---

## 12. Database model (initial)

### 12.1 Core entities

GovernmentEntity, User, EntityMembership, Supplier, SupplierMembership, EntitySupplierRegistration, Tender, TenderTranslation, TenderDocument, EvaluationCriterion, Committee, CommitteeMember, Bid, BidDocument, EvaluationRecord, ScoringInputSnapshot, OfficialScore, ScoringExecutionAudit, AiAnalysisRecord, AwardDecision, PurchaseOrder (scope TBD), Notification, AuditLog, FileAccessAudit, CrossEntityGrant, OpeningEvent, EntityBidPolicy, BackgroundJob / Outbox.

### 12.2 ER overview

```mermaid
erDiagram
  GovernmentEntity ||--o{ EntityMembership : has
  GovernmentEntity ||--o{ EntitySupplierRegistration : has
  Supplier ||--o{ EntitySupplierRegistration : registered
  GovernmentEntity ||--o{ Tender : owns
  Tender ||--o{ TenderTranslation : i18n
  Tender ||--o{ Bid : receives
  Bid ||--o{ BidDocument : has
  Bid ||--o{ EvaluationRecord : has
  Bid ||--o{ ScoringInputSnapshot : snapshot
  Bid ||--o{ OfficialScore : official
  Bid ||--o{ AiAnalysisRecord : advisory
  Tender ||--o{ AwardDecision : may_have
```

No migrations in planning phase.

---

## 13. Backend architecture (ASP.NET Core)

| Layer | Responsibility |
|-------|----------------|
| **Domain** | Entities, confidentiality state machine, scoring types |
| **Application** | Use cases, DTOs, validators, `IAiDataReleaseGate`, `IScoringEngine` |
| **Infrastructure** | EF Core + RLS interceptor (`SET LOCAL`, pool reset), storage, AI HTTP client, jobs |
| **Api** | Controllers, JWT, tenant middleware, ProblemDetails |

**Recommendation:** Thin controllers; no entity leakage in API responses.

Integration with FastAPI: only via Application interface; Polly for resilience.

---

## 14. Frontend architecture (React + TypeScript)

- Feature folders: `platform`, `entity`, `supplier`, `tenders`, `bids`, `opening`, `evaluation`, `scoring`, `ai-advisory`, `awards`, `audit`.
- Auth + entity/supplier context picker.
- Capabilities from `GET /api/me/capabilities`.
- React Query for server state.
- **Bilingual from Phase 0** (Section 9).

---

## 15. Security and confidentiality (summary)

| Area | Controls |
|------|----------|
| Authentication | Identity + JWT; refresh rotation; lockout |
| Authorization | Policy + resource handlers; tender/committee assignments |
| Tenant isolation | Middleware + EF filters + RLS + tests |
| Bid confidentiality | State machine + file gate + AI gate |
| API security | HTTPS, rate limits on auth (**Recommendation**), validation |
| Audit | Append-only logs for sensitive actions |
| Platform privilege | Break-glass audited; cross-entity grants time-boxed |

---

## 16. Testing strategy

| Area | Tests |
|------|-------|
| Unit | Scoring reproducibility, status transitions, permission helpers |
| Integration | Tenant isolation (user A ≠ entity B); RLS with missing/wrong `app.current_tenant`; **pool reuse** without tenant leakage (§7.2.1) |
| Bid confidentiality | Pre-opening download denied; supplier cannot read others |
| Scoring | Golden files; hash stability; missing input failure |
| AI | Envelope gate §8.10.1 (technical-only, financial after lift, neither lifted → FastAPI never called); invalid JSON rejected; scoring unchanged when AI returns “winner” text |
| Frontend | i18n keys; RTL smoke per phase |
| E2E | Playwright: publish → bid → open → score paths in `ar` and `en` |

---

## 17. Repository structure (**Recommendation**)

```
EProcurement-System/
├── PROJECT_PLAN.md
├── docs/
│   ├── adr/
│   └── architecture/
├── src/
│   ├── client/                    # React + i18n Phase 0
│   ├── server/
│   │   ├── EProcurement.Domain/
│   │   ├── EProcurement.Application/
│   │   ├── EProcurement.Infrastructure/
│   │   └── EProcurement.Api/
│   └── services/
│       └── ai-advisory/           # FastAPI, no DB
├── tests/
│   ├── EProcurement.UnitTests/
│   ├── EProcurement.IntegrationTests/
│   └── e2e/
├── docker-compose.yml
└── .github/workflows/
```

---

## 18. Implementation phases

Phases are incremental for Cursor-assisted development. Each phase lists **dependencies**, **completion criteria**, **tests**, and **MVP priority** (capabilities remain in the plan; tags clarify delivery focus).

**Priority legend**

| Tag | Meaning |
|-----|---------|
| **MVP essential** | Required for university end-to-end demo (§19) |
| **Deferred enhancement** | Planned; may ship after MVP demo without removing from scope |
| **Pending supervisor decision** | Build hooks/config only until rule confirmed (§21) |

Phases **0–7** are **MVP essential** at core; individual items below may be deferred or pending.

### Phase 0 — Foundation, DevEx, and i18n shell

| Item | Detail |
|------|--------|
| **Objective** | Repo skeleton, CI, PostgreSQL compose, bilingual UI shell, tenant isolation ADR |
| **Scope** | Solution/projects shell; React app with i18next, `dir`/`lang`, logical CSS lint note; `docker-compose`; GitHub Actions build; ADR-001 Tenant Isolation; ADR-002 Bilingual; health endpoint stub |
| **Dependencies** | None |
| **Tenant / security** | Conventions documented; no tenant data yet |
| **Completion criteria** | `dotnet build` and `npm run build` green; switching `ar`/`en` changes `dir`; PostgreSQL container starts |
| **Tests** | Shell renders both locales; health check smoke |
| **Bilingual AC** | App chrome in ar/en; RTL smoke on home shell |
| **MVP priority** | **MVP essential** |

### Phase 1 — Identity, tenancy, RBAC, RLS, tenant jobs

| Item | Detail |
|------|--------|
| **Objective** | Auth, JWT, entity/supplier contexts, permissions, **EF global filters**, **PostgreSQL RLS**, cross-entity grant model, tenant-aware job infrastructure |
| **Scope** | User, GovernmentEntity, EntityMembership, Supplier, SupplierMembership; permission seed; Tenant middleware; transaction-scoped `SET LOCAL` + pool session reset; RLS policies (non-bypass app role); `CrossEntityGrant`; platform admin APIs (audited); job table with `GovernmentEntityId` |
| **Dependencies** | Phase 0 |
| **Completion criteria** | User logs in, switches entity; API rejects cross-tenant ID; RLS blocks raw SQL without tenant setting; platform create entity works |
| **Tests** | **Mandatory:** multi-entity isolation; RLS missing/wrong tenant; **connection-pool tenant leakage**; permission negative tests |
| **Bilingual AC** | Login and context picker in ar/en |
| **MVP priority** | **MVP essential** |

### Phase 2 — Tender core and translations

| Item | Detail |
|------|--------|
| **Objective** | Tender CRUD, **TenderTranslation**, documents metadata, Draft → Published |
| **Scope** | Tender aggregate, tender-scoped roles, file storage tenant prefix, supplier authenticated tender list |
| **Dependencies** | Phase 1 |
| **Completion criteria** | Entity user publishes bilingual tender; supplier sees only published tenders for eligible entity |
| **Tests** | Translation fallback; publish audit; tenant isolation on tender APIs |
| **Bilingual AC** | Tender create/edit UI both languages; RTL form layout |
| **MVP priority** | **MVP essential** |

### Phase 3 — Bids and confidentiality

| Item | Detail |
|------|--------|
| **Objective** | Bid submission, deadline lock, **confidentiality enforcement**, file access audit, secure download |
| **Scope** | Bid aggregate, `EntityBidPolicy` flags (amend/withdraw configurable), `FileAccessAuthorizationService`, **ADR-003** encryption decision, MVP storage encryption (§8.7 minimum); envelope type metadata on `BidDocument` |
| **Dependencies** | Phase 2 |
| **Completion criteria** | Supplier submits; committee **cannot** download before opening; `FileAccessAudit` written on download |
| **Tests** | **Mandatory:** confidentiality suite (API, storage path, wrong role); job attempts AI pre-opening **rejected** at gate (gate stub) |
| **Bilingual AC** | Bid submission flow ar/en |
| **MVP priority** | Core: **MVP essential**; application-level / per-entity keys: **Security decision (ADR-003)** |

### Phase 4 — Opening and evaluation capture

| Item | Detail |
|------|--------|
| **Objective** | Opening ceremony, status to Opened, committee assignment, evaluation **input** records (not official scores) |
| **Scope** | `OpeningEvent`, Committee, EvaluationRecord; per-envelope visibility flags; post-opening access per §8.4.1 (not blanket committee access) |
| **Dependencies** | Phase 3 |
| **Completion criteria** | Opening officer opens tender; committee sees bids per assignment; pre-opening access still denied |
| **Tests** | State machine; opening role required; audit trail |
| **Bilingual AC** | Opening and evaluation screens ar/en |
| **MVP priority** | **MVP essential** (profile defaults); two-envelope sequencing: **Pending supervisor decision** |

### Phase 5 — Official C# scoring engine

| Item | Detail |
|------|--------|
| **Objective** | Deterministic scoring, snapshots, rankings, audit |
| **Scope** | Scoring assembly, `ScoringInputSnapshot`, `OfficialScore`, `ScoringExecutionAudit`, results UI; `entity.scoring.run_official` enforcement (§10.12) |
| **Dependencies** | Phase 4 |
| **Completion criteria** | Authorized run produces scores; same hash + version → identical output; AI not referenced in engine |
| **Tests** | **Mandatory:** golden scoring tests; unauthorized user cannot run scoring; missing input fails; tie-break if enabled |
| **Bilingual AC** | Results tables and labels ar/en; RTL tables |
| **MVP priority** | **MVP essential**; tie-break rules: **Pending supervisor decision** |

### Phase 6 — AI advisory integration

| Item | Detail |
|------|--------|
| **Objective** | FastAPI service, async jobs, advisory UI, confidentiality gate |
| **Scope** | FastAPI (no DB); worker; `AiAnalysisRecord`; stub provider default; schema validation |
| **Dependencies** | Phase 4 (opened bids); parallel with Phase 5 after opening exists |
| **Completion criteria** | AI advisory only after the **relevant envelope’s** visibility is **explicitly lifted**; payload contains **only** documents from currently eligible envelopes; **tender opened alone** does not expose every envelope to AI; gate failure / no eligible envelope does not affect OfficialScore |
| **Tests** | **Mandatory:** envelope gate §8.10.1 (3 scenarios); malicious document prompt-injection fixture does not change API state; no official rank field stored |
| **Bilingual AC** | Advisory disclaimer ar/en |
| **MVP priority** | Stub/local advisory: **MVP essential**; external provider: **Pending supervisor decision** |

### Phase 7 — Award and notifications

| Item | Detail |
|------|--------|
| **Objective** | **AwardApprover** decision, notifications, optional PO record |
| **Scope** | AwardDecision; in-app notifications; PO if confirmed in scope |
| **Dependencies** | Phase 5 |
| **Completion criteria** | Only award permission records winner; immutable link to final OfficialScore snapshot |
| **Tests** | Committee chair without award permission cannot award; audit |
| **Bilingual AC** | Award UI ar/en |
| **MVP priority** | Award + in-app notification: **MVP essential**; email, PO depth: **Deferred enhancement** / **Pending supervisor decision** |

### Phase 8 — Audit, reporting, cross-entity, hardening

| Item | Detail |
|------|--------|
| **Objective** | Auditor views, platform cross-entity reports with grants, E2E bilingual regression |
| **Scope** | Audit UI, export, isolation regression suite, accessibility pass |
| **Dependencies** | Prior phases |
| **Completion criteria** | Playwright ar/en smoke green; cross-entity access without grant fails |
| **Tests** | Full E2E; grant expiry honored |
| **Bilingual AC** | Audit/report screens ar/en |
| **MVP priority** | Regression + core audit views: **MVP essential**; full cross-entity dashboards, a11y certification depth: **Deferred enhancement** |

---

## 19. Final acceptance (university demo)

- Two government entities on one deployment with demonstrated isolation.
- End-to-end: publish → bid → open → evaluate → **official score** → **award** (by AwardApprover).
- AI advisory visible, labeled non-authoritative; never changes official data.
- Arabic and English on major flows with correct RTL/LTR.
- Evidence: scoring reproducibility tests, bid confidentiality tests, tenant isolation tests.

---

## 20. Risks and assumptions

### 20.1 Assumptions

- Docker and PostgreSQL acceptable for local development.
- External LLM may be disallowed; stub/local provider sufficient for demo.
- In-app notifications sufficient for MVP if email not configured.

### 20.2 Technical risks

| Risk | Mitigation |
|------|------------|
| Missing tenant filter in new query | `ITenantEntity` marker, code review checklist, RLS, integration tests |
| AI perceived as decision-maker | UX separation, schema without authoritative fields |
| Key management complexity | ADR-003 records explicit choice for app-level and per-entity keys before enhanced encryption ships |
| Scope creep on procurement law | WorkflowProfile + open questions gate |

---

## 21. Questions requiring supervisor confirmation

### Procurement workflow (existing)

1. Applicable procurement rules: two-envelope bidding, competition period, opening witnesses?
2. Bid opening: technical/financial order and visibility rules?
3. Evaluation order: technical pass/fail before financial?
4. Committee vs **AwardApprover**: who may record final award?
5. Bid withdrawal/amendment before deadline?
6. Supplier registration: global vs per-entity prequalification requirements?
7. Disqualification authority and grounds?
8. Scoring formulas: fixed template vs entity-configurable?
9. Tie-breaking policy?
10. Pre-opening AI: any exception to “no AI on sealed bids”?
11. Purchase orders/contracts in MVP scope?
12. Mandatory internal approver before publication?
13. Formal Q&A/addenda module required?
14. Standstill/protest period before PO?
15. Auditor access to sealed bids?
16. Joint cross-entity tenders?
17. Document retention/legal hold periods?

### Added (architecture review)

18. **Tenant administration:** Can platform admins view aggregate bid counts without document access?
19. **Entity-specific supplier eligibility:** Required before first bid or only for restricted categories?
20. **Opening authorization:** Single officer or dual control?
21. **Evaluation committee structure:** Minimum members, chair voting rights?
22. **Scoring configuration:** Who may edit criteria after publication (if ever)?
23. **Audit retention:** Minimum retention period and export format for university?
24. **Encryption and key management:** University-mandated KMS or acceptable dev keys?
25. **AI data-processing:** Is external processing of **opened** bid content permitted? Written approval required?
26. **Modification policy defaults** for `EntityBidPolicy` until rules confirmed?
27. **Supplier visibility** of other bids after opening (always denied?)?
28. **Break-glass:** When may platform admin access entity bid documents?

### Added (final clarifications)

29. **Who receives `entity.scoring.run_official`** by default (dedicated role vs per-tender assignment)?
30. **Envelope opening:** Single ceremony vs separate technical/financial opening acts?
31. **ADR-003:** Approve application-level encryption and/or per-entity DEKs for MVP vs post-MVP?
32. **Committee envelope permissions:** Default deny financial until technical phase completes?

---

## 22. Document approval

Implementation (including Phase 0) starts **only** after explicit stakeholder approval of this plan.

---

*End of PROJECT_PLAN.md*
