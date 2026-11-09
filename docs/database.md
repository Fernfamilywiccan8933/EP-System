# Database setup (Phase 1.1)

PostgreSQL runs locally via Docker Compose. The API uses **two application database roles** plus the Docker bootstrap user (development only).

## Roles

| Role | Purpose | Phase 1.1 privileges |
|------|---------|----------------------|
| `POSTGRES_USER` (default `eprocurement`) | Bootstrap owner for Docker; provisions roles; **not** used by the API at runtime | Superuser in local Docker image only |
| `eprocurement_migrate` | EF Core migrations (`dotnet ef database update`) | `CONNECT` on database; `USAGE`, `CREATE` on `public`; no `BYPASSRLS` |
| `eprocurement_app` | ASP.NET Core runtime (`ConnectionStrings:App`) | `CONNECT` on database; `USAGE` on `public` only; **no table grants** (Phase 1.8) |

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

Phase 1.1 includes an empty schema shell migration (`__EFMigrationsHistory` only).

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

Expect **no rows** in Phase 1.1.

Integration tests (Testcontainers) assert role behavior automatically when Docker is available.
