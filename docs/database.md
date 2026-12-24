# Database setup (Phase 1)

PostgreSQL runs locally via Docker Compose. The API uses **two application database roles** plus the Docker bootstrap user (development only). Phase 1 migrations include identity, RBAC, tenancy, RLS, memberships, refresh tokens, and the `BackgroundJobs` table (no worker yet). The retired cross-entity grant table is retained to display historical audit entries.

## Roles

| Role | Purpose | Phase 1.1 privileges |
|------|---------|----------------------|
| `POSTGRES_USER` (default `eprocurement`) | Bootstrap owner for Docker; provisions roles; **not** used by the API at runtime | Superuser in local Docker image only |
| `eprocurement_migrate` | EF Core migrations (`dotnet ef database update`) | `CONNECT` on database; `USAGE`, `CREATE` on `public`; no `BYPASSRLS` |
| `eprocurement_app` | ASP.NET Core runtime (`ConnectionStrings:App`) | `CONNECT` on database; `USAGE` on `public`; **runtime table grants** with row-level security (Phase 1.8+) |

`eprocurement_app` and `eprocurement_migrate` are **`NOINHERIT`** and are not members of each other.

## Configuration

### Credentials (local development)

| Credential source | Username | Used for |
|-------------------|----------|----------|
| `POSTGRES_USER` / `POSTGRES_PASSWORD` in `.env` | `eprocurement` (default) | Bootstrap admin: Docker image owner, `provision-roles.ps1`, and `tools/ProvisionDatabaseRoles` only |
| `POSTGRES_MIGRATE_PASSWORD` | `eprocurement_migrate` | `ConnectionStrings:Migrate`, `dotnet ef database update`, design-time factory |
| `POSTGRES_APP_PASSWORD` | `eprocurement_app` | `ConnectionStrings:App`, ASP.NET Core runtime `ApplicationDbContext` |

If **`.env` is missing**, Docker Compose still starts using **placeholder defaults** from [`docker-compose.yml`](../docker-compose.yml) (`change_me_*`)—suitable for first clone only. Copy [`.env.example`](../.env.example) to `.env`, set real local passwords, then re-run provisioning. **Do not use Compose defaults outside local development.**

The API does **not** read `POSTGRES_*` variables directly; set **`ConnectionStrings__App`** / **`ConnectionStrings__Migrate`** (built from the same passwords as above).

1. Copy [`.env.example`](../.env.example) to `.env` (never commit `.env`).
2. Set role passwords:

   - `POSTGRES_MIGRATE_PASSWORD` — migrate role
   - `POSTGRES_APP_PASSWORD` — runtime role

3. Build connection strings (same host/port/database as Docker):

   ```text
   Host=127.0.0.1;Port=5434;Database=eprocurement;Username=eprocurement_app;Password=<POSTGRES_APP_PASSWORD>
   Host=127.0.0.1;Port=5434;Database=eprocurement;Username=eprocurement_migrate;Password=<POSTGRES_MIGRATE_PASSWORD>
   ```

   Map to configuration:

   - `ConnectionStrings__App` — runtime API / EF read-write (future)
   - `ConnectionStrings__Migrate` — EF migrations and design-time factory

## Start PostgreSQL

```powershell
docker compose up -d postgres
docker compose ps
```

The data volume `eprocurement_pgdata` persists across container restarts. Avoid `docker compose down -v` unless you intend to wipe the database.

On a **new** empty volume, `scripts/database/docker-init/010-provision-roles.sh` creates the migrate and app roles automatically.

## Provision or refresh roles

After changing passwords, or if the volume was created before role init was added, run (from repository root):

```powershell
.\scripts\database\provision-roles.ps1
```

This uses the bootstrap credentials from `.env` and does not print passwords.

## EF Core migrations (migrate role)

```powershell
$env:ConnectionStrings__Migrate = "Host=127.0.0.1;Port=5434;Database=eprocurement;Username=eprocurement_migrate;Password=$env:POSTGRES_MIGRATE_PASSWORD"
dotnet ef database update --project src/server/EProcurement.Infrastructure/EProcurement.Infrastructure.csproj --startup-project src/server/EProcurement.Api/EProcurement.Api.csproj
```

Phase 1.1 started with an empty schema shell; later migrations add the full Phase 1 model. List applied migrations:

```powershell
dotnet ef migrations list --project src/server/EProcurement.Infrastructure/EProcurement.Infrastructure.csproj --startup-project src/server/EProcurement.Api/EProcurement.Api.csproj
```

## Verify roles (manual)

```powershell
docker exec -it eprocurement-postgres psql -U eprocurement -d eprocurement -c "\du eprocurement_migrate"
docker exec -it eprocurement-postgres psql -U eprocurement -d eprocurement -c "\du eprocurement_app"
```

Check runtime role has no table ACLs:

```sql
SELECT grantee, table_schema, table_name, privilege_type
FROM information_schema.table_privileges
WHERE grantee = 'eprocurement_app';
```

After RLS and runtime grants migrations, `eprocurement_app` has scoped DML on tenant tables. Integration tests (Testcontainers) assert role behavior automatically when Docker is available.

## API and seed (with database)

The API reads **`ConnectionStrings:App`** (not raw `POSTGRES_*` variables). For local JWT stability set **`Auth:SigningKey`** (at least 32 bytes).

Optional development bootstrap (requires migrations applied and `ConnectionStrings:App` set):

| Setting | Purpose |
|---------|---------|
| `Seed:PlatformAdminEmail` | Email for auto-created platform administrator |
| `Seed:PlatformAdminPassword` | Password for that user |

When both are set, `DevelopmentUserSeeder` creates the user and assigns `PlatformAdministrator` if missing.

## Run stack locally

1. `docker compose up -d postgres` and `.\scripts\database\provision-roles.ps1`
2. Set `ConnectionStrings__App`, `ConnectionStrings__Migrate`, and optionally `Auth__SigningKey` / `Seed:*` (see [README.md](../README.md))
3. `dotnet ef database update` (migrate role)
4. `dotnet run --project src/server/EProcurement.Api/EProcurement.Api.csproj --launch-profile http`
5. `cd src/client && npm ci && npm run dev` (proxies `/api` to port 5263)

## Seed supplier eligibility for the demo

Apply the current migrations first. Use an existing supplier organization with a provisioned member who has the `SupplierUser` or `SupplierOrgAdmin` role. Connect to the local demo database as the Docker bootstrap user, and replace the two codes below with the government entity and supplier codes from that database.

```sql
INSERT INTO "EntitySupplierRegistrations" ("GovernmentEntityId", "SupplierId", "IsActive", "ValidUntilUtc")
SELECT entity."Id", supplier."Id", TRUE, CURRENT_TIMESTAMP + INTERVAL '14 days'
FROM "GovernmentEntities" AS entity CROSS JOIN "Suppliers" AS supplier
WHERE entity."Code" = 'DEMO-ENTITY' AND supplier."Code" = 'DEMO-SUPPLIER'
ON CONFLICT ("GovernmentEntityId", "SupplierId") DO UPDATE
SET "IsActive" = EXCLUDED."IsActive", "ValidUntilUtc" = EXCLUDED."ValidUntilUtc";
```

The command should affect one row. Sign in as the supplier member and select the supplier organization. **Published tenders** shows tenders from active entities where the supplier has an active, unexpired registration. Use `NULL` for `ValidUntilUtc` if the demo registration should have no expiration.
