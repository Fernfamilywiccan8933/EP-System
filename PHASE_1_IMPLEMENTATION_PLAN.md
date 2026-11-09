# Phase 1 — Identity, Tenancy & RBAC — Implementation Plan

**Status:** Planning only (awaiting explicit approval before implementation)  
**Authority:** [PROJECT_PLAN.md](./PROJECT_PLAN.md), [ADR-001](./docs/adr/ADR-001-tenant-isolation.md), [ADR-002](./docs/adr/ADR-002-bilingual-architecture.md)  
**Prerequisite:** Phase 0 completed and approved  
**Revised:** Security and architecture review (documentation only)  
**Date:** 2026-11-09

---

## 0. Executive summary

Phase 1 delivers **authentication**, **global user identity**, **government entity (tenant) registry**, **entity and supplier membership data models**, **permission-based authorization**, **EF Core global query filters** (defense in depth), **PostgreSQL RLS** with transaction-scoped tenant context, **cross-entity grant model**, **append-only audit foundation**, **minimal `BackgroundJobs` table** (database only—**no worker**), and **bilingual frontend** for login, membership discovery, context selection, and administration.

No tender, bid, evaluation, scoring, AI, award, or procurement workflow features are in scope.

### Intentional scope note — tenant-aware jobs (PROJECT_PLAN alignment)

[PROJECT_PLAN.md](./PROJECT_PLAN.md) Phase 1 lists **tenant-aware job infrastructure** and a **job table with `GovernmentEntityId`**. Per **approved user decision (option B)**:

| Included in Phase 1 | Deferred to later phases |
|---------------------|---------------------------|
| `BackgroundJobs` **table only** with `GovernmentEntityId NOT NULL`, status/metadata columns, RLS policies, tenant isolation tests | Background worker, queue processing/consumers, scheduling, retries, outbox dispatch, enqueue API, job execution/processing APIs |

This is a deliberate **narrowing** of full job infrastructure until Phase 3+ (notifications) or Phase 6 (AI jobs). See §2 and **Phase 1.14** (table only; **no worker, queue, or enqueue API**).

---

## 1. Current repository baseline (inspection)

| Area | State |
|------|--------|
| Backend | Layered solution `src/server/EProcurement.sln`: Domain, Application, Infrastructure, Api (`net10.0`); `GET /health` only |
| Frontend | Vite React TS; i18n (en/ar), foundation shell; no auth |
| Database | Docker Compose `postgres:17`, host port **5434**; **API not connected** to PostgreSQL |
| Tests | Integration: health; Unit: shell; Vitest: i18n; **no Testcontainers yet** |
| CI | .NET build/test + client lint/typecheck/test/build |
| ADRs | ADR-001 tenant isolation; ADR-002 bilingual |

**Note:** `PHASE_1_IMPLEMENTATION_PLAN_REVISED.md` is not present in the repository. As of the latest repository check, this file is **untracked** (`git ls-files` empty; `git log -- PHASE_1_IMPLEMENTATION_PLAN.md` empty).

---

## 2. Scope boundary

### In scope (Phase 1)

- ASP.NET Core **Identity** + **JWT** (access) + **refresh tokens** (HttpOnly cookie) on PostgreSQL  
- Domain/data: **User** (Identity), **GovernmentEntity**, **EntityMembership**, **Supplier**, **SupplierMembership**, **RoleDefinition**, **RolePermission**, assignments, **CrossEntityGrant**, **AuditLog**, **BackgroundJobs** (minimal schema only)  
- EF Core + Npgsql, migrations, global query filters, `ITenantEntity`  
- **`IUnitOfWork`**: explicit transactions; `set_config('app.current_tenant', …, true)` on same connection as EF operations  
- PostgreSQL **RLS** (`USING` / `WITH CHECK`, `FORCE ROW LEVEL SECURITY`); roles **`eprocurement_migrate`** vs **`eprocurement_app`**  
- Membership **discovery** APIs (self only); **context switch** with revalidation  
- Authorization **freshness** (not JWT-expiry-only for revocation)  
- Tenant middleware, policies, `/api/me/capabilities`  
- Platform admin APIs (entities, grants) — **audited**  
- Entity admin APIs (memberships, roles) — **audited**  
- Frontend: login, shell, entity + supplier context pickers/switching, platform/entity admin (bilingual per ADR-002)  
- Mandatory isolation, RLS, transaction/pool tests (Testcontainers)

### Out of scope (do not implement in Phase 1)

- Tenders, bids, documents, opening, evaluation, scoring, AI, awards, POs  
- **`TenderRoleAssignment`**, **`CommitteeMembership`** tables/workflows (tender/committee permissions may be **seeded** in catalog only for Phase 2+)  
- **Supplier organization registration/creation workflows** and public supplier APIs until supervisor decision **Q-S4**  
- `EntitySupplierRegistration` workflows (Phase 2+)  
- Background **worker**, **queue processing**, **scheduling**, **retries**, **outbox dispatch**, and **any enqueue API** (including dev-only hooks)  
- Email confirmation production, external IdP, Redis, object storage, FastAPI  
- Playwright E2E (optional smoke; not blocking)  
- ADR-003 encryption  
- Modifying `PROJECT_PLAN.md` or existing ADRs  

---

## 3. Authentication and token security

### Approach (PROJECT_PLAN §3, jwt-auth-rbac conventions)

**ASP.NET Core Identity** (EF stores on PostgreSQL) + **JWT Bearer** for access + **refresh token** persisted server-side.

| Concern | Design |
|---------|--------|
| Passwords | Identity hasher only; configurable lockout and complexity (**Q-S3** supervisor) |
| Access token | Short-lived JWT (e.g. 15 min); held in SPA **memory** (not localStorage) |
| Refresh token | Random opaque token; **SHA-256 hash** at rest; **rotation** on each refresh |
| Reuse detection | Presenting a superseded refresh token → revoke **entire token family** / session |
| Refresh transport | **HttpOnly**, **Secure**, **SameSite** per deployment profile (see below) |
| CSRF | Cookie-based refresh/logout: **anti-forgery** (double-submit token header or ASP.NET antiforgery for those POSTs) |
| Rate limiting | Login and refresh endpoints (e.g. fixed window per IP + per account) |
| Errors | Generic messages; no user enumeration |
| Claims | `sub` from verified identity; `active_entity_id` / `supplier_org_id` only after validated context switch; permissions **recomputed server-side** for sensitive operations |

### Identity primary keys (Guid — mandatory)

One identifier type end-to-end; do not mix string/`int` Identity keys with `uuid` domain FKs.

| Component | Type |
|-----------|------|
| **`ApplicationUser`** | `IdentityUser<Guid>` |
| **Identity roles (if used)** | `IdentityRole<Guid>` |
| **`ApplicationDbContext` (Identity)** | `IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>` (or equivalent custom generic base) |
| **ASP.NET Identity PK columns** | `uuid` in PostgreSQL (`uuid` / `uniqueidentifier` mapping) |
| **Domain FKs** | `Guid` / `uuid`: `EntityMembership.UserId`, `SupplierMembership.UserId`, `RefreshToken.UserId`, `PlatformUserRole.UserId`, `AuditLogs.ActorUserId`, bootstrap GUC `app.current_user_id`, etc. |
| **JWT `sub`** | String form of the same **`ApplicationUser.Id`** (`Guid`); parse to `Guid` server-side; never accept a client-supplied user id |

Seed, migrations, and integration tests must use **Guid** user ids consistently.

### Deployment assumptions (CORS vs SameSite)

**CORS** is **origin-based** (scheme + host + **port**). **SameSite** is **site-based** (registrable domain; ports on the same host are generally the **same site** for cookie purposes).

| Deployment | Typical behavior |
|------------|------------------|
| **Local dev** (e.g. `http://localhost:5173` → `http://localhost:5263`) | Different **origins**, same **site** (`localhost`). CORS must allow the SPA origin with credentials. **SameSite=Lax** or **Strict** is usually sufficient; **do not assume** different ports require **SameSite=None**. |
| **Production same-site** (e.g. `https://app.example.gov` + `https://api.example.gov`, same registrable domain) | Configure CORS for the SPA origin; **SameSite=Lax** or **Strict** with **Secure**. |
| **True cross-site** (SPA and API on unrelated registrable domains) | CORS + **Secure** + **SameSite=None** on refresh cookie; heightened CSRF controls—document explicitly if adopted. |

| Topic | Assumption |
|-------|------------|
| HTTPS | Required in production for `Secure` cookies |
| CORS | Explicit allowed origins; `AllowCredentials: true` when refresh cookie is used |
| Dev | Document chosen profile in README; resolve ambiguity via **Q-S7** |

### Token lifecycle

1. **Login** → access JWT + Set-Cookie refresh (hashed in DB) + audit success/failure.  
2. **API calls** → Bearer access token + authorization policies.  
3. **Refresh** → validate cookie, rotate refresh, new access JWT; reuse → revoke family.  
4. **Logout** → revoke refresh family; clear cookie.  
5. **Context switch** → revalidate membership/entity status → new access JWT (see §5).

---

## 4. Multi-tenancy, transactions, and pooling

### Layer responsibilities

| Layer | Responsibility |
|-------|----------------|
| **API — TenantResolutionMiddleware** | After auth, read JWT context; **fail closed** on route/body `GovernmentEntityId` mismatch **before** `IUnitOfWork`; membership revalidation **inside** transaction (§6) |
| **Application** | Commands validate `ITenantContext`; platform operations use dedicated audited services |
| **Application — `IUnitOfWork`** | Begin explicit DB transaction before tenant-scoped EF work |
| **Infrastructure — EF Core** | Global filters on `ITenantEntity`; all tenant reads/writes inside active transaction on connection with tenant GUC set |
| **Infrastructure — tenant session** | At transaction start: `SELECT set_config('app.current_tenant', @id::text, true)` when tenant required |
| **PostgreSQL RLS** | Enforces tenant predicate on protected tables; **default deny** when GUC missing/empty |
| **EF global filters** | **Not** a substitute for RLS—defense in depth only |

### Transaction / unit-of-work design (mandatory)

Tenant **membership authorization** and **business DML** share one transaction so RLS-protected tables (e.g. `EntityMemberships`) are readable only after `app.current_tenant` is set. See **§6 protected-request sequence** (distinct from §5 bootstrap).

```mermaid
sequenceDiagram
  participant MW as TenantResolution
  participant Handler
  participant UoW as IUnitOfWork
  participant EF as DbContext
  participant PG as Npgsql
  MW->>MW: JWT_validate_route_match
  Handler->>UoW: BeginTransactionAsync
  UoW->>PG: BEGIN
  UoW->>PG: set_config_tenant_true
  Handler->>EF: Load_membership_roles
  Handler->>EF: Authorize_then_command
  EF->>PG: SQL_under_RLS
  UoW->>PG: COMMIT_or_ROLLBACK
```

| Rule | Detail |
|------|--------|
| Tenant-protected EF operations | **Must** run inside `BeginTransactionAsync` |
| GUC scope | `set_config(..., true)` — transaction-local; cleared on COMMIT/ROLLBACK |
| Same connection | Tenant GUC and EF commands share the transaction’s connection |
| Missing tenant | Application rejects before DB when tenant required; RLS sees empty GUC → **no rows** (fail closed) |
| Malformed tenant GUC | Non-UUID string may cause PostgreSQL cast **error**—validate UUID in application before `set_config` |
| Platform operations | Do not set tenant GUC; access only global tables or audited platform paths |

### Connection pooling (Npgsql) — alignment with PROJECT_PLAN §7.2.1

[PROJECT_PLAN.md](./PROJECT_PLAN.md) §7.2.1 requires transaction-scoped tenant context and **pool safety** so a prior tenant cannot leak on the next use of a pooled connection. This plan satisfies that requirement as follows.

| Topic | Design |
|-------|--------|
| **Why transaction-local clears tenant context** | `set_config('app.current_tenant', value, **true**)` (equivalent to `SET LOCAL`) stores the GUC **only for the current transaction**. PostgreSQL discards transaction-local settings on **COMMIT** or **ROLLBACK**, before the connection is returned to the Npgsql pool. |
| **How this meets the pool-reset requirement** | The next lease of the same physical connection does **not** inherit `app.current_tenant` from a completed request unless a new transaction explicitly sets it again. Cross-request leakage via **tenant GUC** is therefore prevented without mandatory `DISCARD ALL` on every `Open`. |
| **`DISCARD ALL` / session reset** | **Not mandatory** in Phase 1. Adopt a connection-open `DISCARD ALL` (or `RESET ALL`) interceptor **only if** Testcontainers prove residual session state after COMMIT (e.g. a future non-transaction-local GUC or custom session variable). Document the finding in implementation notes. |
| **Other session-level state** | **Bootstrap GUC** `app.current_user_id` also uses `set_config(..., true)` inside a short transaction—cleared on commit. **Prepared statements** (Npgsql/EF) are unaffected by transaction-local GUCs; do not store tenant identity in prepared-statement SQL text. **Identity/authorization** must not rely on session variables that survive COMMIT without the same transaction-local pattern. |
| **Malformed vs missing GUC** | **Missing/empty** `app.current_tenant` → RLS predicate fails closed (no rows). **Malformed UUID** in GUC → possible PostgreSQL cast error; **validate UUID in application** before `set_config`. |
| **Mandatory tests** | Testcontainers + Npgsql pool: (1) tenant A transaction completes; (2) tenant B request on same pool; (3) assert B cannot read A’s tenant-protected rows and missing/wrong GUC denies access (PROJECT_PLAN §7.2.1). Sub-phase **1.9** and **1.16**. |

### Cross-entity access

- Default **deny** cross-tenant reads.  
- **`CrossEntityGrant`**: platform admin; usage audited; enforcement helper for future phases; CRUD in Phase 1.

---

## 5. Membership discovery and context selection

### Problem

Users must list **their own** memberships **before** selecting `active_entity_id`, without tenant GUC that would block cross-entity self-read.

### Bootstrap flow

```mermaid
flowchart TD
  login[Login_success]
  meGov[GET_me_entity_memberships]
  meSup[GET_me_supplier_memberships]
  pick[User_picks_context]
  ctx[POST_context_entity_or_supplier]
  jwt[New_access_JWT]
  login --> meGov
  login --> meSup
  meGov --> pick
  meSup --> pick
  pick --> ctx
  ctx --> jwt
```

### Security boundaries

| Requirement | Enforcement |
|-------------|-------------|
| User identity | `sub` from validated JWT only—**client cannot supply UserId** |
| Self-only discovery | Queries filter `UserId == sub`; integration tests assert user B cannot see user A’s memberships |
| No arbitrary entity | Context switch **re-queries** active membership + **entity Active** status |
| No tenant bypass for normal ops | Discovery uses **bootstrap transaction** (see below); entity admin listing **other** users requires tenant GUC + `entity.users.manage` |

### Bootstrap transaction (membership discovery)

At start of bootstrap transaction (no tenant GUC):

1. `set_config('app.current_user_id', sub, true)`  
2. RLS policy **`membership_self_read`** on `EntityMemberships`:  
   `USING ("UserId" = NULLIF(current_setting('app.current_user_id', true), '')::uuid)`  
3. Similar pattern for `SupplierMemberships` if RLS enabled there in Phase 1 (supplier table may remain global with app-layer filter only—if global, app enforces `UserId == sub`).

**PostgreSQL policy behavior:** Policies are **permissive** by default (OR logic). Use **one clear policy per operation class** on tenant tables during normal operations (`tenant_isolation` only), and invoke bootstrap only through a **dedicated application service** that does not set tenant GUC. Avoid overlapping permissive policies that could widen access—integration tests must prove isolation.

### Context switch (`POST /api/auth/context/entity`)

1. Authenticated `sub`.  
2. Load membership: active + entity not suspended.  
3. Reload role assignments.  
4. Issue new access JWT with `active_entity_id` and updated permission snapshot for UI (sensitive checks still hit DB).

Supplier: `POST /api/auth/context/supplier` — parallel rules.

---

## 6. Authorization freshness

Do **not** rely on JWT claims alone. Access tokens may cache context for UX, but **every protected tenant-scoped request** must revalidate against the database before executing tenant work (reads and writes).

### Mandatory checks (entity tenant-scoped routes)

Each protected entity request performs the checks in **protected request sequence** (below): route match **before** the transaction; items 1–4 here **inside** the transaction after `app.current_tenant` is set (steps 5–6):

1. **`EntityMembership`** for `(UserId, GovernmentEntityId)` is **`Active`** (not revoked).  
2. **`GovernmentEntity`** is **`Active`** — **technical default: fail-closed** if suspended (see **Q-S6** for final business rules).  
3. **Route/body tenant** matches the validated membership’s `GovernmentEntityId` (and JWT `active_entity_id` if present).  
4. **Role assignments** and permissions are loaded from current DB state for authorization decisions (not JWT permission claims alone).

Supplier-scoped routes: parallel checks on **`SupplierMembership`** (active) and `supplier_org_id` match.

### Event handling

| Event | Enforcement |
|-------|-------------|
| Membership revoked | Next protected request (**read or write**) fails authorization; context switch blocked |
| Entity suspended | Fail-closed on tenant-scoped requests (**Q-S6** may later define exceptions) |
| Role changed | Effective on next protected request; admin UI capabilities refreshed via `/api/me/capabilities` |
| Supplier membership revoked | Same pattern for supplier context |
| Refresh token valid but user disabled | Refresh fails; audit |

### Caching (not default in Phase 1)

A permission cache may be introduced **later** only with a documented **`permissions_version` / invalidation** mechanism and a **bounded stale window**. Phase 1 default: **no stale-permission cache** for authorization.

### Protected entity request sequence (every entity-scoped API call)

JWT `active_entity_id` is a **candidate context**, not proof of current membership. Route/body tenant checks that need no RLS run **before** opening a tenant transaction; **membership, entity status, roles, and business data** run **inside** the tenant `IUnitOfWork` after `app.current_tenant` is set.

| Step | Action |
|------|--------|
| 1 | Validate JWT (signature, issuer, audience, expiry); extract `sub` (`Guid`) and `active_entity_id` (if required). |
| 2 | **Reject early** if route/body/query `GovernmentEntityId` ≠ JWT `active_entity_id` (or missing when required)—no tenant DML. |
| 3 | `BeginTransactionAsync` on the request DbContext connection. |
| 4 | `set_config('app.current_tenant', <validated active entity uuid>, true)`. |
| 5 | In the **same transaction**, load `EntityMembership` (`UserId == sub`, `GovernmentEntityId == active_entity_id`, `Active`) and `GovernmentEntity` (`Active` — fail-closed if suspended pending **Q-S6**). |
| 6 | Load current `EntityMembershipRole` assignments; run `IPermissionEvaluator` for the operation. |
| 7 | Execute business query/command + same-transaction audit (if applicable) only after steps 5–6 succeed. |
| 8 | `COMMIT` on success; **`ROLLBACK`** and deny (403/404) on any failure. |

**Platform routes:** no `app.current_tenant`; use `app.platform_access` only on designated platform services (§10); platform permission checks before/within platform transaction.

**§5 bootstrap (unchanged):** discovery/context-picker uses a **separate** short transaction with `app.current_user_id` and **no** `app.current_tenant`; not used for protected entity admin or tenant APIs.

### Protected supplier request sequence (equivalent)

| Step | Action |
|------|--------|
| 1–2 | Validate JWT; extract `sub` and `supplier_org_id`; reject supplier id mismatch on route/body. |
| 3–4 | Begin transaction; if supplier tables use RLS in Phase 1, set `app.current_supplier_org` (transaction-local) to the validated org id; otherwise keep supplier membership tables global with app-layer `UserId == sub` filter inside the transaction. |
| 5 | Verify active `SupplierMembership` for `(UserId, SupplierId)`. |
| 6 | Load `SupplierMembershipRole` assignments; evaluate `supplier:*` permissions. |
| 7–8 | Business work + audit; commit or rollback. |

Supplier routes do **not** set `app.current_tenant`. Government entity context and supplier context remain **mutually exclusive** per request.

### Middleware vs transaction (implementation placement)

| Phase | Component |
|-------|-----------|
| Pre-transaction | JWT authentication, route/body tenant match (step 2), request logging |
| Inside `IUnitOfWork` | Membership/entity status, role load, `IPermissionEvaluator`, RLS-backed queries (steps 3–8) |

---

## 7. Users, memberships, and RBAC model

### Identity and tenants (unchanged from approved model)

- **User** — global **`ApplicationUser` : `IdentityUser<Guid>`** (§3).  
- **GovernmentEntity** — tenant root; `Active` / `Suspended`.  
- **EntityMembership** — `UserId` + `GovernmentEntityId` + status; **denormalized `GovernmentEntityId`** on membership for RLS.  
- **Supplier** — global org.  
- **SupplierMembership** — separate from entity membership (**Confirmed**).

### Permission scopes (PROJECT_PLAN §4.1 — all five preserved)

| # | Scope | Permission prefix | Phase 1 enforcement |
|---|--------|-------------------|------------------------|
| 1 | **Platform** | `platform:*` | Yes (platform APIs) |
| 2 | **Entity** | `entity:*` | Yes (entity admin APIs) |
| 3 | **Tender** | `tender:{tenderId}:*` | Permissions + roles **in catalog**; **`TenderRoleAssignment` deferred** to Phase 2+ |
| 4 | **Committee** | `committee:{committeeId}:*` | Permissions + roles **in catalog**; **`CommitteeMembership` deferred** to Phase 2+ |
| 5 | **Supplier organization** | `supplier:*` | Model + evaluator; **assignment** via `SupplierMembershipRole` only (registration APIs deferred per Q-S4) |

Backend remains authoritative for all five scopes; Phase 1 does not collapse Tender or Committee into Entity or Supplier.

### Role and permission model — assignment scope vs permission scope

[PROJECT_PLAN.md](./PROJECT_PLAN.md) §4.1 defines **five permission enforcement scopes**; §4.2 **role assignment scope** (where a role is attached, e.g. “Entity / tender” for **TenderCreator**); §4.3 lists **permissions per role** (entity, tender, committee, supplier prefixes). These are **distinct**:

| Concept | Meaning | Stored as |
|---------|---------|-----------|
| **Permission scope** | Context required to **enforce** a permission (`platform`, `entity`, `tender:{id}`, `committee:{id}`, `supplier`) | Each **`PermissionDefinition`** row: `RequiredScope` + name (e.g. `entity.tenders.create` → Entity; `tender.update` → Tender) |
| **Role assignment scope** | **Where** the role may be attached per PROJECT_PLAN §4.2 | **`RoleDefinition.AllowedAssignmentKinds`**: flags/table list — `PlatformUserRole`, `EntityMembershipRole`, `SupplierMembershipRole`, *(Phase 2+)* `TenderRoleAssignment`, `CommitteeMembership` |
| **Role permission set** | Union of permissions seeded for the role | **`RolePermission`** M2M → `PermissionDefinition` (each permission keeps **its own** `RequiredScope`) |

**Validation rules (seed + admin assignment):**

1. **`RolePermission`** may link any permission listed for that role in PROJECT_PLAN §4.3 — **no** single `PermissionScope` column on `RoleDefinition` limits the permission set.  
2. **`EntityMembershipRole`** (Phase 1) may assign only roles whose `AllowedAssignmentKinds` includes **`EntityMembershipRole`**.  
3. **`PlatformUserRole` / `SupplierMembershipRole`**: same pattern for their kinds.  
4. **`IPermissionEvaluator`**: **scope-safe effective permissions** only (algorithm below)—catalog/seed presence alone never grants Tender or Committee permissions.

**Phase 1 assignment mechanisms (unchanged):** `PlatformUserRole`, `EntityMembershipRole`, `SupplierMembershipRole` only. **`TenderRoleAssignment`** and **`CommitteeMembership`** deferred to Phase 2+.

### Effective permission algorithm (scope-safe — mandatory)

Evaluation is **union of permissions actually granted by assignment path**, filtered by each permission’s **`RequiredScope`**. Seeded `RolePermission` links define what a role *may* confer; assignment tables define what is *effective*.

| `RequiredScope` | Effective only when |
|-----------------|---------------------|
| **Platform** | User holds **`PlatformUserRole`** → role → permissions where `RequiredScope = Platform`. |
| **Entity** | Active **`EntityMembership`** + **`EntityMembershipRole`** → role → permissions where `RequiredScope = Entity`. **`EntityMembershipRole` never materializes Tender or Committee permissions.** |
| **Tender** | Active entity membership **and** a **`TenderRoleAssignment`** row for the **specific `tenderId`** → role → permissions where `RequiredScope = Tender`. *(Table Phase 2+; Phase 1: always absent → deny.)* |
| **Committee** | **`CommitteeMembership`** for the **specific `committeeId`** → role → permissions where `RequiredScope = Committee`. *(Table Phase 2+; Phase 1: always absent → deny.)* |
| **SupplierOrganization** | Active **`SupplierMembership`** + **`SupplierMembershipRole`** in the active supplier context → permissions where `RequiredScope = SupplierOrganization`. |

**Phase 1 consequence — TenderCreator on `EntityMembershipRole`:**

- **Granted:** entity-level permissions from the role seed, e.g. **`entity.tenders.create`** (`RequiredScope = Entity`).  
- **Not granted:** **`tender.update`**, **`tender.view_internal`**, **`tender.documents.manage`** — remain in catalog/seed for Phase 2 but **denied** until a **`TenderRoleAssignment`** exists for that tender.  
- **CommitteeMember** / **CommitteeChair** in catalog: **no effective committee permissions** without **`CommitteeMembership`**.  
- **Supplier** permissions: ineffective without matching **`SupplierMembershipRole`** on the active supplier membership.

**Negative tests (mandatory — Unit + Integration):**

| Scenario | Expected |
|----------|----------|
| User with **TenderCreator** via **`EntityMembershipRole` only** | Has `entity.tenders.create`; **denied** `tender.update` for any tender id |
| User with **CommitteeMember** role in seed but **no `CommitteeMembership`** | **Denied** all `committee.*` |
| User with **SupplierUser** role catalog entry but **no `SupplierMembershipRole`** on active org | **Denied** all `supplier.*` |
| **Catalog-only** tender permission without assignment | **Denied** (evaluator never infers tender scope from entity role alone) |

### Examples (aligned with PROJECT_PLAN §4.2–4.3 — matrix unchanged)

| Role | PROJECT_PLAN §4.2 assignment | `AllowedAssignmentKinds` (Phase 1 assignable) | Example seeded permissions (`RequiredScope`) |
|------|------------------------------|-----------------------------------------------|-----------------------------------------------|
| **TenderCreator** | Entity / tender | `EntityMembershipRole` (+ `TenderRoleAssignment` in Phase 2+) | `entity.tenders.create` (**Entity**); `tender.update`, `tender.view_internal`, `tender.documents.manage` (**Tender**) |
| **BidOpeningOfficer** | Entity / tender | `EntityMembershipRole` (+ tender assignment later) | `entity.bids.open` (**Entity**) |
| **ProcurementOfficer** | Entity | `EntityMembershipRole` | `entity.tenders.publish`, `entity.bids.open`, … (**Entity**) |
| **CommitteeMember** | Committee | *(Phase 2+ `CommitteeMembership` only)* | `committee.bids.view_opened`, … (**Committee**) — seed/catalog only in Phase 1 |
| **PlatformAdministrator** | Platform | `PlatformUserRole` | `platform.entities.create`, … (**Platform**) |

Entity administrators may assign **TenderCreator** / **BidOpeningOfficer** to an **`EntityMembership`** in Phase 1 (entity-wide attachment). **Entity-scope** permissions from those roles apply immediately; **tender-scope** permissions require **`TenderRoleAssignment`** in Phase 2+ (see effective permission algorithm).

### Approved role catalog — assignment kind (PROJECT_PLAN §4.2)

| Role | PROJECT_PLAN assignment scope | Phase 1 `AllowedAssignmentKinds` | Notes |
|------|-------------------------------|-------------------------------------|--------|
| PlatformAdministrator | Platform | `PlatformUserRole` | |
| EntityAdministrator | Entity | `EntityMembershipRole` | |
| ProcurementOfficer | Entity | `EntityMembershipRole` | |
| TenderCreator | Entity / tender | `EntityMembershipRole` | Permissions include **Entity + Tender** scopes per matrix |
| BidOpeningOfficer | Entity / tender | `EntityMembershipRole` | `entity.bids.open` (**Entity**) |
| FinancialReviewer | Entity / tender | `EntityMembershipRole` | Entity permissions in Phase 1 |
| AwardApprover | Entity / tender | `EntityMembershipRole` | |
| CommitteeMember | Committee | *(none in Phase 1)* | Catalog + evaluator only |
| CommitteeChair | Committee | *(none in Phase 1)* | Same |
| SupplierOrgAdmin | Supplier org | `SupplierMembershipRole` | |
| SupplierUser | Supplier org | `SupplierMembershipRole` | |
| AuthorizedAuditor | Platform or entity | `PlatformUserRole` and/or `EntityMembershipRole` — **Q-S8** | No extra permissions invented |

**Phase 1 role assignment:** use only the three assignment tables above. Tender/committee **membership** tables are not created in Phase 1; tender/committee permissions remain in **seed data** for tests and evaluator unit coverage.

**Privilege escalation prevention:**

- Entity administrators **cannot** assign `platform.*` permissions or platform roles.  
- Role assignment limited to roles assigner may grant (subset check; platform admin exempt).  
- `entity.scoring.run_official` **not** bundled with ProcurementOfficer/FinancialReviewer by default.

**Evaluation:** `IPermissionEvaluator` uses the **effective permission algorithm** above; request context (`active_entity_id`, `tenderId`, `committeeId`, `supplier_org_id`) selects which scope branch applies.

### Context rules

| Persona | APIs |
|---------|------|
| Government user | Entity-scoped routes require `active_entity_id` + membership |
| Supplier user | Supplier-scoped routes require `supplier_org_id` |
| Platform admin | `/api/platform/*`; no tenant GUC on tenant tables unless audited break-glass (not in Phase 1 API) |

---

## 8. Platform and entity administration (minimum)

| Actor | Phase 1 |
|-------|---------|
| **PlatformAdministrator** | CRUD/suspend `GovernmentEntity`; `CrossEntityGrant` CRUD (audited) |
| **EntityAdministrator** | Entity membership CRUD; role assignment within entity (audited) |
| **SupplierOrgAdmin** | **Deferred APIs** until **Q-S4**; model + seed for tests only |

---

## 9. Audit foundation

### Must exist before sensitive admin/auth endpoints (sub-phase 1.2)

| Property | Design |
|----------|--------|
| Semantics | **Append-only** |
| DB permissions | **`eprocurement_app`**: **INSERT** on `AuditLogs` only; **no UPDATE/DELETE** — grants and RLS applied in **Phase 1.8** (after role provisioned in **1.1**) |
| Coupled mutations | Membership/role/entity/grant changes: audit row in **same transaction** |
| Login failure/success | **Separate transaction** after auth attempt (failed login still recorded) |
| Content | **Never** passwords, refresh tokens, JWT, reset tokens |
| Fields | `OccurredAtUtc`, `ActorUserId` (nullable `uuid`), `Action`, `ResourceType`, `ResourceId`, optional `GovernmentEntityId`, `MetadataJson`, `IpAddress`, `CorrelationId` |

**`ActorUserId` and Identity ordering:** Sub-phase **1.2** creates `AuditLogs` **before** Identity (1.3). Store `ActorUserId` as nullable `uuid` **without FK** in the initial migration. Sub-phase **1.3** adds **`FOREIGN KEY ("ActorUserId") REFERENCES "AspNetUsers"("Id")`** (`uuid` → `uuid`) when Identity tables exist (follow-up migration). Login-failure audit may use `null` `ActorUserId` plus non-sensitive `MetadataJson` identifier hash.

**Acceptance:** No platform/entity admin API ships before `IAuditService` is wired.

---

## 10. Database roles, migrations, and RLS

### Database roles

| Role | Owns tables | BYPASSRLS | Use |
|------|-------------|-----------|-----|
| `eprocurement_migrate` | Yes (migrations) | No for app pattern | EF migrations only |
| `eprocurement_app` | **No** | **No**; must not inherit bypass role | API runtime |

**Role provisioning vs grants (sub-phase order):**

| Sub-phase | `eprocurement_migrate` | `eprocurement_app` |
|-----------|------------------------|---------------------|
| **1.1** | Create role; owns tables via migrations | **Create role**; **no table privileges**; does not own tables; **no BYPASSRLS** |
| **1.2–1.7** | Schema/data migrations | No runtime table grants yet |
| **1.8** | Applies policies as owner | **`GRANT`** per table; `AuditLogs` **INSERT only**; `SELECT/INSERT/UPDATE/DELETE` on tenant tables as designed |

From **1.8** onward: explicit `GRANT SELECT, INSERT, UPDATE, DELETE` to `eprocurement_app` on allowed tables; `AuditLogs` **INSERT only** for runtime.

### Migration order

1. Schema via **`eprocurement_migrate`** (table owner); both DB roles exist from **1.1**.  
2. **Phase 1.8:** enable **FORCE ROW LEVEL SECURITY** + policies + **runtime grants** (migrate role executes SQL).  
3. Seed roles/permissions using migrate role (earlier sub-phases).  
4. Runtime API connection string uses **`eprocurement_app`** only after **1.8** grants.

### `FORCE ROW LEVEL SECURITY` and the migrate role

- **`eprocurement_migrate`** owns tables and is subject to **FORCE RLS** (owners are not exempt).  
- **Schema-only DDL** (create/alter table, policies): run as migrate role in migrations; no tenant GUC required.  
- **Global seed data** (roles, permissions): migrate transactions **without** tenant GUC (global tables) or with **`app.platform_access=true`** where required (e.g. `CrossEntityGrants` seed if any).  
- **Tenant-owned row seed/migration**: **explicit per-tenant transaction**—`BEGIN` → `set_config('app.current_tenant', '<entityId>', true)` → DML → `COMMIT`.  
- **Prohibited:** routine `ALTER TABLE ... DISABLE ROW LEVEL SECURITY`; using **`eprocurement_app`** as table owner; granting **`BYPASSRLS`** to runtime role.

### Platform access context (control plane)

For platform-managed tables (`CrossEntityGrants`), each platform API transaction:

1. `BEGIN`  
2. `set_config('app.platform_access', 'true', true)` (transaction-local)  
3. Execute DML under RLS policies below  
4. `COMMIT`

Application layer still requires **`platform.cross_entity_grant.manage`** (and authentication). Entity users never set `app.platform_access`.

### Trust boundary — `app.platform_access`

| Property | Design |
|----------|--------|
| **What it is** | Transaction-local GUC set by the **trusted server** on the pooled `eprocurement_app` connection — **not** a separate PostgreSQL login identity. |
| **Who may set it** | Only server-side **platform control-plane code paths** (e.g. platform entity/grant services) after application authorization succeeds. |
| **What must never set it** | Request body, query string, headers, JWT claims, or client-supplied values. |
| **Precondition** | Handler verifies **`platform.cross_entity_grant.manage`** (or other documented platform permission) **before** `set_config('app.platform_access', 'true', true)`. |
| **Defense in depth** | RLS denies `CrossEntityGrants` (and related platform INSERT paths) when the flag is absent; prevents accidental queries without platform context. |
| **Limit** | A **compromised runtime app credential** that can execute arbitrary SQL could set the GUC; this is **not** prevented by the GUC alone. |
| **Future hardening (optional)** | Separate privileged DB role or `SECURITY DEFINER` functions — **out of Phase 1 scope** unless threat model mandates. |

### Phase 1 tables — RLS matrix

| Table | Tenant column | RLS FORCE | Policies (per command) |
|-------|---------------|-----------|---------------------------|
| `EntityMemberships` | `GovernmentEntityId` NOT NULL | Yes | `tenant_*` USING/WITH CHECK on tenant GUC; `membership_self_read` (SELECT) with `app.current_user_id` bootstrap—**test interaction** |
| `EntityMembershipRoles` | Denormalized `GovernmentEntityId` recommended | Yes | Same tenant predicate |
| `CrossEntityGrants` | `SourceGovernmentEntityId`, `TargetGovernmentEntityId` (no single tenant column) | Yes | **Platform control plane only** (see below) |
| `AuditLogs` | Optional `GovernmentEntityId` | Yes (recommended) | **INSERT-only** for `eprocurement_app`; explicit `WITH CHECK` (below); SELECT deferred for auditor (**Q-S8**) |
| `BackgroundJobs` | `GovernmentEntityId` NOT NULL | Yes | Full `tenant_*` USING/WITH CHECK on tenant GUC |

### `CrossEntityGrants` — concrete RLS (no alternatives)

**Purpose:** Platform-managed grant registry; **default deny** for ordinary entity users and for requests without platform access context.

| Policy | `USING` / `WITH CHECK` |
|--------|-------------------------|
| `cross_entity_grants_platform_all` (SELECT, INSERT, UPDATE, DELETE) | `current_setting('app.platform_access', true) = 'true'` for **both** `USING` and `WITH CHECK` on all commands |

- **Runtime `eprocurement_app`:** may touch `CrossEntityGrants` **only** inside transactions that set `app.platform_access` and only from handlers authorized with **`platform.cross_entity_grant.manage`**.  
- **Entity tenant requests:** do **not** set platform access; RLS returns **no rows** / denies writes.  
- **Audit:** every create/revoke (DELETE) of a grant writes **`AuditLog` in the same database transaction** as the grant change.  
- **List:** platform list endpoint uses the same platform access context (not entity tenant GUC).

```sql
-- Illustrative (implementation in migration SQL, Phase 1.8)
ALTER TABLE "CrossEntityGrants" ENABLE ROW LEVEL SECURITY;
ALTER TABLE "CrossEntityGrants" FORCE ROW LEVEL SECURITY;
CREATE POLICY cross_entity_grants_platform_all ON "CrossEntityGrants"
  FOR ALL
  USING (current_setting('app.platform_access', true) = 'true')
  WITH CHECK (current_setting('app.platform_access', true) = 'true');
```

### `AuditLogs` — INSERT policy (explicit)

**Runtime grants (Phase 1.8):** `eprocurement_app` → **INSERT only**; no UPDATE/DELETE. Sensitive mutations still write audit rows in the **same transaction** as the business change. RLS **`WITH CHECK`** uses the **`Action`** column (stable action codes; seeded constants in application).

**Allowlists (illustrative — expand in implementation to match `IAuditService` codes):**

| Branch | `GovernmentEntityId` | GUC / context | `Action` must be in |
|--------|----------------------|---------------|---------------------|
| **Global authentication** | `NULL` | No `app.current_tenant`; **`app.platform_access` ≠ `true`** | `auth.login.success`, `auth.login.failure`, `auth.refresh.success`, `auth.refresh.failure`, `auth.logout`, `auth.token_reuse_detected` |
| **Entity-scoped** | `= app.current_tenant` | Validated tenant transaction (§6) | Entity mutation actions, e.g. `entity.membership.created`, `entity.membership.roles_updated`, `entity.user.revoked` — **not** auth or platform actions |
| **Platform-scoped** | `NULL` or non-null entity UUID | `app.platform_access = true` | `platform.entity.created`, `platform.entity.suspended`, `platform.cross_entity_grant.created`, `platform.cross_entity_grant.revoked`, … — **must not** use the authentication branch |

**Rules:** Platform actions **never** satisfy the global-authentication branch (even with `GovernmentEntityId` null). Wrong-tenant `GovernmentEntityId` **fails** entity branch. Unlisted `Action` values **deny**.

```sql
-- Illustrative INSERT policy (Phase 1.8 migration)
CREATE POLICY audit_logs_insert ON "AuditLogs"
  FOR INSERT
  WITH CHECK (
  (
      current_setting('app.platform_access', true) = 'true'
      AND "Action" = ANY (ARRAY[
        'platform.entity.created', 'platform.entity.suspended', 'platform.entity.updated',
        'platform.cross_entity_grant.created', 'platform.cross_entity_grant.revoked'
      ])
    )
    OR (
      NULLIF(trim(current_setting('app.current_tenant', true)), '') IS NOT NULL
      AND "GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid
      AND "Action" = ANY (ARRAY[
        'entity.membership.created', 'entity.membership.deleted',
        'entity.membership.roles_updated', 'entity.settings.updated'
      ])
    )
    OR (
      COALESCE(current_setting('app.platform_access', true), '') <> 'true'
      AND "GovernmentEntityId" IS NULL
      AND "Action" = ANY (ARRAY[
        'auth.login.success', 'auth.login.failure',
        'auth.refresh.success', 'auth.refresh.failure',
        'auth.logout', 'auth.token_reuse_detected'
      ])
    )
  );
```

**Mandatory RLS tests (Testcontainers, `eprocurement_app` — Phase 1.9):** (1) auth action + `GovernmentEntityId` null + no platform flag → **allow**; (2) auth action + platform flag set → **deny**; (3) platform action + platform flag + allowlisted `Action` → **allow**; (4) platform action without platform flag → **deny**; (5) entity mutation + matching tenant GUC + entity action → **allow**; (6) entity audit **wrong tenant** → **deny**; (7) unlisted `Action` → **deny**; (8) runtime role **UPDATE/DELETE** → **deny** (privilege + no policy).

**Global (no tenant RLS in Phase 1):** Identity tables (`AspNetUsers` PK **`uuid`**), `RefreshTokens`, `GovernmentEntities`, `Suppliers`, `SupplierMemberships`, `PermissionDefinitions`, `RoleDefinitions`, `RolePermissions`, platform role assignment tables.

**Tenant GUC helper (SQL):**

```sql
-- valid_guc(): false if unset/empty; error if malformed unless app pre-validates UUID
"GovernmentEntityId" = NULLIF(trim(current_setting('app.current_tenant', true)), '')::uuid
```

### `BackgroundJobs` (minimal — option B)

| Column | Notes |
|--------|--------|
| `Id`, `GovernmentEntityId` NOT NULL | RLS |
| `Status`, `JobType`, `CreatedAtUtc`, `PayloadJson` (nullable stub) | **Table only** — no worker, no queue processing, no enqueue API |
| Tests | Insert/select denied across tenants; allowed with correct tenant GUC (integration tests insert rows directly, not via job API) |

---

## 11. API design (Phase 1)

RFC 7807 ProblemDetails; `Accept-Language` for errors (ADR-002).

### Authentication and discovery

| Method | Route | Auth | Purpose |
|--------|-------|------|---------|
| POST | `/api/auth/login` | Anonymous | Rate-limited login |
| POST | `/api/auth/refresh` | Refresh cookie + CSRF | Rotate tokens |
| POST | `/api/auth/logout` | Refresh cookie + CSRF | Revoke family |
| GET | `/api/auth/me` | Bearer | Profile |
| GET | `/api/auth/me/entity-memberships` | Bearer | **Self only** — bootstrap |
| GET | `/api/auth/me/supplier-memberships` | Bearer | **Self only** |
| POST | `/api/auth/context/entity` | Bearer | Revalidate → new JWT |
| POST | `/api/auth/context/supplier` | Bearer | Revalidate → new JWT |
| GET | `/api/me/capabilities` | Bearer + context | UI capabilities (non-authoritative) |

### Platform

| Method | Route | Permission |
|--------|-------|------------|
| GET/POST/PATCH | `/api/platform/entities` | `platform.entities.*` |
| GET/POST/DELETE | `/api/platform/cross-entity-grants` | `platform.cross_entity_grant.manage` |

### Entity administration

| Method | Route | Permission |
|--------|-------|------------|
| GET/POST/DELETE | `/api/entities/{governmentEntityId}/memberships` | `entity.users.manage` + tenant match |
| PUT | `/api/entities/{governmentEntityId}/memberships/{id}/roles` | `entity.users.manage` |

### Supplier

**No registration workflow in Phase 1.** Do not expose `POST /api/supplier/organizations` until **Q-S4** approved. Supplier memberships may be created via **entity/platform admin seed paths** for development tests only.

### Health

| GET | `/health` | Anonymous | Unchanged |

---

## 12. Frontend scope (Phase 1)

Per ADR-002: all new strings in `en` and `ar`; RTL smoke on new screens.

- Login, refresh via cookie (credentials mode), logout  
- Post-login **government entity** picker (`GET /api/auth/me/entity-memberships`) and **entity context switch**  
- Post-login **supplier** picker (`GET /api/auth/me/supplier-memberships`) and **supplier context switch** for users with **existing** supplier memberships only  
- App shell, forbidden/empty states  
- Platform entity admin; entity membership admin  
- **No** supplier organization **registration or creation** UI/API until **Q-S4**  
- Navigation from `/api/me/capabilities` only—server enforces  

---

## 13. Security and testing strategy

### Test matrix (mandatory)

| Scenario | Unit | Integration | Testcontainers Postgres |
|----------|------|-------------|------------------------|
| Unauthenticated protected API | | 401 | |
| Invalid credentials | | Generic 401 | |
| Login/refresh rotation + reuse revoke | Token hashing | Full flow | |
| CSRF on refresh/logout | | 403 without token | |
| Rate limit login | | 429 | |
| Self membership discovery only | | User A ≠ User B | RLS bootstrap policy |
| Context switch without membership | | 403 | |
| Entity suspended | | Context blocked | |
| Membership revoked mid-session | Freshness | Protected **reads and writes** denied | |
| Role changed mid-session | Freshness | Next protected request reflects new roles | |
| Cross-tenant entity API | | 403/404 | RLS zero rows |
| Missing tenant GUC | | App fail | No rows |
| Wrong tenant GUC | | | No rows |
| Malformed GUC | App rejects before SQL | — | Optional DB error if injected |
| **Pool A→B sequential** | | | Mandatory |
| `BackgroundJobs` tenant isolation | | | Insert/select tests |
| Audit on login fail + membership change | | Rows exist | |
| Audit INSERT — auth allowlist, null entity | | | Allowed (no platform flag) |
| Audit INSERT — platform action via auth branch | | | **Denied** |
| Audit INSERT — platform allowlist + platform_access | | | Allowed |
| Audit INSERT — entity action, matching tenant | | | Allowed |
| Audit INSERT — entity action, wrong tenant | | | Denied |
| Audit INSERT — unlisted Action | | | Denied |
| AuditLogs UPDATE/DELETE as `eprocurement_app` | | | Denied (Phase 1.9) |
| RBAC — TenderCreator entity-only, no tender assignment | Unit | `tender.update` denied | |
| RBAC — Committee role, no CommitteeMembership | Unit | `committee.*` denied | |
| RBAC — Supplier role, no SupplierMembershipRole | Unit | `supplier.*` denied | |
| Entity admin cannot assign platform role | | 403 | |
| Privilege escalation | Domain | 403 | |

**RLS/pooling cannot be validated with in-memory EF.**

---

## 14. Implementation sub-phases

Execute in order. Each includes: **objective**, **dependencies**, **projects**, **DB**, **API**, **frontend**, **tests**, **acceptance**.

---

### Phase 1.1 — Database connectivity and database roles

| | |
|--|--|
| **Objective** | EF Core + Npgsql; `ApplicationDbContext`; design-time factory; provision **`eprocurement_migrate`** and **`eprocurement_app`**; document connection strings (migrate vs app) |
| **Dependencies** | Phase 0 |
| **Projects** | Infrastructure, Api, IntegrationTests |
| **DB** | Migration: create both roles; migrate role can create schema; **app role has no table grants**, does not own tables, **no BYPASSRLS** |
| **API** | Health unchanged |
| **Tests** | Testcontainers: DB up; migrate applies as migrate role; app role connects but cannot read/write tenant tables |
| **Acceptance** | `dotnet ef database update` against Docker Postgres |

---

### Phase 1.2 — Audit foundation (early)

| | |
|--|--|
| **Objective** | `AuditLogs` table; `IAuditService`; stable **`Action`** codes aligned with RLS allowlists (§10) — **no runtime table grants yet** |
| **Dependencies** | 1.1 |
| **Projects** | Domain, Application, Infrastructure |
| **DB** | `AuditLogs` migration via **migrate role** (`ActorUserId` uuid, **no FK yet**) |
| **API** | None public |
| **Tests** | Unit: `IAuditService` maps events to allowlisted actions; integration may use **migrate role** only |
| **Acceptance** | Audit service injectable; table exists; **INSERT grants deferred to 1.8** |

---

### Phase 1.3 — Identity and refresh token storage

| | |
|--|--|
| **Objective** | `ApplicationUser : IdentityUser<Guid>`, `IdentityRole<Guid>`, `IdentityDbContext<..., Guid>`, Identity tables, `RefreshToken` (`UserId` **uuid**), lockout config |
| **Dependencies** | 1.2 |
| **DB** | Identity + refresh tables; **add FK** `AuditLogs.ActorUserId` → `AspNetUsers` |
| **API** | Dev seed only (env-gated) |
| **Tests** | User created; hash not reversible |
| **Acceptance** | No admin APIs yet |

---

### Phase 1.4 — Global aggregates and role catalog seed

| | |
|--|--|
| **Objective** | `GovernmentEntity`, `Supplier`, `PermissionDefinition` (+ `RequiredScope`), `RoleDefinition` (+ `AllowedAssignmentKinds`), `RolePermission` seed per PROJECT_PLAN §4.3 (incl. TenderCreator entity+tender permissions) |
| **Dependencies** | 1.3 |
| **DB** | Global tables + seed |
| **Tests** | TenderCreator seed includes `entity.tenders.create` + `tender.update`; assignment-kind validation rejects CommitteeMember on `EntityMembershipRole` |
| **Acceptance** | Unique entity `Code` |

---

### Phase 1.5 — Memberships and role assignments

| | |
|--|--|
| **Objective** | `EntityMembership`, `SupplierMembership`, `*MembershipRole`, `PlatformUserRole` |
| **Dependencies** | 1.4 |
| **DB** | Tenant column on entity membership tables |
| **Tests** | Dual entity memberships for one user |
| **Acceptance** | No duplicate active membership |

---

### Phase 1.6 — RBAC evaluator and policies

| | |
|--|--|
| **Objective** | `IPermissionEvaluator` — **effective permission algorithm** (§7); assignment-kind validation; escalation rules |
| **Dependencies** | 1.5 |
| **Projects** | Application, Api |
| **Tests** | Unit: entity admin cannot pass platform policy; **negative tests** (TenderCreator entity-only, committee without membership, supplier without membership role) |
| **Acceptance** | Policies registered; no public admin routes yet |

---

### Phase 1.7 — EF global filters and `IUnitOfWork`

| | |
|--|--|
| **Objective** | `ITenantEntity`, `ITenantContext`, global filters; **mandatory transaction** wrapper |
| **Dependencies** | 1.6 |
| **DB** | None new |
| **Tests** | App rejects tenant operation without transaction |
| **Acceptance** | Filters active when tenant context set in scope |

---

### Phase 1.8 — PostgreSQL RLS, runtime grants, policies

| | |
|--|--|
| **Objective** | Apply **`GRANT`s to existing `eprocurement_app`**; FORCE RLS; tenant, bootstrap, `CrossEntityGrants`, **`audit_logs_insert`** (action allowlists); `platform_access` trust boundary in app |
| **Dependencies** | 1.7 |
| **DB** | SQL migration executed as **migrate role** (grants + policies) |
| **Tests** | Testcontainers: missing GUC → deny; wrong tenant → deny; smoke audit INSERT per §10 (full matrix in **1.9**) |
| **Acceptance** | API may use app connection string; non-owner, no BYPASSRLS, `AuditLogs` INSERT-only |

---

### Phase 1.9 — Transaction, pool, and runtime-role audit tests

| | |
|--|--|
| **Objective** | Prove `set_config(..., true)` + pooling; **`eprocurement_app`** audit RLS + privileges |
| **Dependencies** | 1.8 |
| **Tests** | **Mandatory** pool leakage A→B; audit INSERT allowlist matrix (§10) as **`eprocurement_app`**; **UPDATE/DELETE on `AuditLogs` denied** |
| **Acceptance** | PROJECT_PLAN §7.2.1 pool scenarios pass; audit INSERT/UPDATE/DELETE behavior confirmed on runtime role |

---

### Phase 1.10 — JWT auth API (login, refresh, logout)

| | |
|--|--|
| **Objective** | Auth endpoints; cookie security; CSRF; rate limits; audit auth events |
| **Dependencies** | 1.3, 1.2, **1.8** (runtime audit INSERT) |
| **API** | `/api/auth/login`, `refresh`, `logout` |
| **Tests** | Rotation, reuse revoke, rate limit |
| **Acceptance** | Generic failure messages; audit rows |

---

### Phase 1.11 — Membership discovery and context switch

| | |
|--|--|
| **Objective** | Self-membership endpoints (bootstrap §5); context switch; protected-request sequence wired for entity/supplier APIs |
| **Dependencies** | 1.10, 1.8, 1.6 |
| **API** | `/api/auth/me/entity-memberships`, `context/entity`, supplier parallels |
| **Tests** | Cannot pick arbitrary entity; suspended entity blocked |
| **Acceptance** | User logs in and selects entity (PROJECT_PLAN criterion) |

---

### Phase 1.12 — Platform APIs and CrossEntityGrant

| | |
|--|--|
| **Objective** | Entity CRUD/suspend; grants via **`app.platform_access`** transaction + **`platform.cross_entity_grant.manage`**; audit create/revoke **same transaction** |
| **Dependencies** | 1.11, 1.2 |
| **API** | `/api/platform/*` |
| **Tests** | Non-platform denied; entity user sees zero grant rows; audit on create and revoke |
| **Acceptance** | Platform create entity works |

---

### Phase 1.13 — Entity administration APIs

| | |
|--|--|
| **Objective** | Membership CRUD; role assignment (audited, same transaction) |
| **Dependencies** | 1.12 |
| **API** | `/api/entities/{id}/memberships/*` |
| **Tests** | Cross-entity admin denied; RLS + app layer |
| **Acceptance** | Isolation criterion partial |

---

### Phase 1.14 — BackgroundJobs table (database only)

| | |
|--|--|
| **Objective** | **Table only** + RLS + tenant isolation tests; **no worker, no queue processing, no enqueue API** |
| **Dependencies** | 1.8 |
| **DB** | `BackgroundJobs` |
| **Tests** | Tenant isolation on table |
| **Acceptance** | Aligns with PROJECT_PLAN job **table**; processing deferred |

---

### Phase 1.15 — Frontend (bilingual)

| | |
|--|--|
| **Objective** | Login, entity + supplier pickers/context switch, shell, platform/entity admin |
| **Dependencies** | 1.13 |
| **Frontend** | features/auth, context, platform, entity-admin |
| **Tests** | Vitest; login + picker strings en/ar |
| **Acceptance** | ADR-002 Phase 1 AC |

---

### Phase 1.16 — Sign-off and CI hardening

| | |
|--|--|
| **Objective** | Full test matrix; Testcontainers in CI (recommended); README connection strings |
| **Dependencies** | 1.15 |
| **Tests** | All §13 rows |
| **Acceptance** | PROJECT_PLAN Phase 1 completion criteria |

---

## 15. Anticipated packages (implementation time only)

`Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.AspNetCore.Authentication.JwtBearer`, FluentValidation, `Testcontainers.PostgreSql`, rate limiting (built-in or middleware).

---

## 16. Consistency with approved documents

| Source | Alignment |
|--------|-----------|
| **PROJECT_PLAN §4** | All **five** permission scopes explicit in catalog; Tender/Committee assignment tables deferred; roles not reclassified |
| **PROJECT_PLAN §7** | Shared schema, RLS, non-bypass role, transaction tenant context, pool tests |
| **PROJECT_PLAN Phase 1** | Job **table** included; **worker** deferred with documented narrowing |
| **ADR-001** | Layered isolation; fail-closed; no default API bypass |
| **ADR-002** | Phase 1 UI bilingual; profile `PreferredLanguage` may sync later |

### Conflicts / resolutions

| Topic | Resolution |
|-------|------------|
| PROJECT_PLAN “tenant-aware job runner” in Phase 1 | **Narrowed:** table + RLS + tests only; runner deferred—documented in §0 |
| PROJECT_PLAN supplier APIs in scope | **Narrowed:** data model yes; registration APIs blocked until Q-S4 |

---

## 17. Supervisor and team decisions

### Supervisor (do not invent rules)

| ID | Question |
|----|----------|
| Q-S1 | Government user registration: invite-only vs self-register? |
| Q-S2 | Platform admin bootstrap for university demo? |
| Q-S3 | Password complexity / lockout policy? |
| Q-S4 | Supplier org creation: self-service vs admin-only? (**blocks supplier APIs/UI**) |
| Q-S5 | Same user as government + supplier member? (Plan: yes, separate contexts—confirm) |
| Q-S6 | Suspended entity: full lockout vs read-only? |
| Q-S7 | Confirm deployment profile: localhost different ports (same site) vs true cross-site SPA/API; drives CORS + SameSite choice |
| Q-S8 | **AuthorizedAuditor:** one platform role + one entity role in catalog, or single role with grant pattern? (Implementation-neutral until decided) |

### Team (safe defaults)

- Access 15m / refresh 7d (configurable)  
- Controllers for Phase 1 APIs  
- Testcontainers on CI for main branch  

---

## 18. Phase 1 completion checklist (PROJECT_PLAN)

| Criterion | Sub-phases |
|-----------|------------|
| User logs in, switches entity | 1.10, 1.11, 1.15 |
| API rejects cross-tenant ID | 1.7–1.9, 1.11, 1.13 |
| RLS without tenant setting | 1.8, 1.9 |
| Platform create entity | 1.12 |
| Isolation + pool tests | 1.9, 1.16 |
| Bilingual login/picker | 1.15 |

---

## 19. Confirmation

This document is **planning only**. No application code, migrations, SQL files, packages, Docker changes, commits, or Phase 1.1 work were performed to produce this revision.

**Await explicit approval before starting sub-phase 1.1.**
