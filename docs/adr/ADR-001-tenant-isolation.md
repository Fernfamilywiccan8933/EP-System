# ADR-001: Tenant isolation (multi-entity)

**Status:** Accepted (documented Phase 0; implementation begins Phase 1)  
**Date:** 2026-11-09  
**Context:** [PROJECT_PLAN.md](../../PROJECT_PLAN.md) — multi-entity government platform with strict data isolation.

## Decision

Adopt **shared PostgreSQL database, shared schema**, with **`GovernmentEntityId`** on all tenant-owned records and **layered enforcement**:

| Layer | Mechanism |
|-------|-----------|
| API | Tenant resolution middleware; JWT `active_entity_id` must match resource tenant |
| Application | Every mutating use case validates `ITenantContext` against resource `GovernmentEntityId` |
| EF Core | Global query filters on `ITenantEntity` (Phase 1) |
| PostgreSQL | Row-Level Security (RLS) aligned with `app.current_tenant` (Phase 1) |
| Jobs | `GovernmentEntityId` on job payload; tenant context set per transaction |
| Storage | Tenant-prefixed paths; API-mediated access (Phase 1+) |
| Cross-entity | Government entities operate within their own tenant context. Retired grants are retained as historical audit data. |

### RLS and database roles

- The **normal application database role must not** have `BYPASSRLS`.
- Set tenant context **per transaction** using `SET LOCAL app.current_tenant` (see PROJECT_PLAN §7.2.1).
- On connection pool reuse, **reset session state** (`DISCARD ALL` or equivalent) so a prior tenant context cannot leak.
- Optional separate break-glass DB role with `BYPASSRLS` only for audited platform maintenance—not the default API connection string.

### Fail-closed behavior

- Missing or invalid tenant context must **deny** access to tenant-scoped data (API + RLS).
- Platform operations without an entity context use explicit audited code paths only.

## Alternatives considered

| Option | Rejected because |
|--------|------------------|
| Database per tenant | High operational cost; unnecessary for university MVP |
| Schema per tenant | Migration and ops duplication across entities |
| Application-only filters (no RLS) | Insufficient defense-in-depth for procurement data |

## Consequences

- **Positive:** Single migration path; strong isolation when filters + RLS + tests are combined.
- **Negative:** Developers must always mark tenant entities and set tenant context; integration tests for isolation are mandatory from Phase 1.
- **Phase 0:** ADR only—no EF Core, migrations, middleware, or RLS policies in this phase.

## References

- PROJECT_PLAN §7 Multi-entity architecture and tenant isolation  
- PROJECT_PLAN §7.2.1 PostgreSQL RLS and connection pooling
