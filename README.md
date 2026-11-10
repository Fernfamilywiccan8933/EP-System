# E-Procurement System

Government electronic procurement and tender management platform (greenfield). See [PROJECT_PLAN.md](./PROJECT_PLAN.md) for the full architecture and phased roadmap.

**Current status:** **Phase 1 complete** — PostgreSQL with RLS, JWT auth (access + refresh cookies), RBAC, platform and entity administration APIs, bilingual React shell (login, context picker, admin UI). Tenders, bids, supplier self-registration, and AI are not in scope yet.

## Technology stack (approved)

| Layer | Technology |
|-------|------------|
| Frontend | React, TypeScript, Vite, react-router-dom, i18next (en/ar, RTL) |
| Backend | ASP.NET Core Web API (.NET 10), Clean Architecture layers |
| Database | PostgreSQL 17 (Docker for local dev; EF Core + Npgsql) |
| AI (later) | FastAPI advisory service (placeholder folder only) |

## Repository structure

```
PROJECT_PLAN.md
README.md
docker-compose.yml
docs/adr/
docs/database.md
src/client/          # React + TypeScript (Vite)
src/server/          # EProcurement.sln (Domain, Application, Infrastructure, Api)
src/services/ai-advisory/   # Phase 6 placeholder
tests/               # Unit + integration tests
.github/workflows/ci.yml
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) (LTS 22+ recommended for CI parity)
- [Docker Desktop](https://www.docker.com/) (for local PostgreSQL and Testcontainers integration tests)

## Environment configuration

Copy environment defaults:

```powershell
cp .env.example .env
```

### PostgreSQL (`.env`)

| Variable | Purpose |
|----------|---------|
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, `POSTGRES_PORT` | Docker PostgreSQL instance |
| `POSTGRES_MIGRATE_PASSWORD` | `eprocurement_migrate` role (EF migrations) |
| `POSTGRES_APP_PASSWORD` | `eprocurement_app` role (API runtime) |

See **[docs/database.md](docs/database.md)** for roles, connection strings, and migration commands.

### API (user secrets or environment)

Set when running the backend (PowerShell examples):

```powershell
$env:ConnectionStrings__App = "Host=127.0.0.1;Port=5434;Database=eprocurement;Username=eprocurement_app;Password=$env:POSTGRES_APP_PASSWORD"
$env:ConnectionStrings__Migrate = "Host=127.0.0.1;Port=5434;Database=eprocurement;Username=eprocurement_migrate;Password=$env:POSTGRES_MIGRATE_PASSWORD"

# Required in non-development for stable JWT validation (min 32 bytes); optional in Development (ephemeral key if empty)
$env:Auth__SigningKey = "your-local-dev-signing-key-at-least-32-bytes"
# Optional in Development only: if Auth:SigningKey is unset, the API generates an ephemeral key at startup (not for Production/Staging).

# Optional: bootstrap a platform administrator on startup (Development)
$env:Seed__PlatformAdminEmail = "admin@local.test"
$env:Seed__PlatformAdminPassword = "ChangeMe1!"
```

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
$env:ConnectionStrings__Migrate = "Host=127.0.0.1;Port=5434;Database=eprocurement;Username=eprocurement_migrate;Password=$env:POSTGRES_MIGRATE_PASSWORD"
dotnet ef database update --project src/server/EProcurement.Infrastructure/EProcurement.Infrastructure.csproj --startup-project src/server/EProcurement.Api/EProcurement.Api.csproj
```

Do **not** use `docker compose down -v` unless you intend to delete the database volume.

## Backend API

```powershell
dotnet restore src/server/EProcurement.sln
dotnet run --project src/server/EProcurement.Api/EProcurement.Api.csproj --launch-profile http
```

Default HTTP URL: `http://localhost:5263`

Health check: `GET http://localhost:5263/health` → `{ "status": "healthy" }`

### Auth (Phase 1)

| Endpoint | Description |
|----------|-------------|
| `POST /api/auth/login` | Issue access token; set `eprocurement.refresh` (HttpOnly) and `eprocurement.csrf` cookies |
| `POST /api/auth/refresh` | Rotate session; requires `X-CSRF-Token` header matching `eprocurement.csrf` |
| `POST /api/auth/logout` | Revoke refresh family; CSRF required |
| `GET /api/auth/me` | Current user |
| `GET /api/auth/me/entity-memberships` | Entity memberships for context picker |
| `GET /api/auth/me/supplier-memberships` | Supplier memberships for context picker |
| `POST /api/auth/context/entity` | Switch government entity context |
| `POST /api/auth/context/supplier` | Switch supplier context |
| `GET /api/me/capabilities` | Effective permissions for UI |

Platform and entity administration: `/api/platform/*`, `/api/entities/{id}/memberships/*` (see integration tests in `tests/EProcurement.IntegrationTests/Phase1/`).

## Frontend

The Vite dev server proxies `/api` to `http://localhost:5263`.

```powershell
cd src/client
npm ci
npm run dev
```

Open `http://localhost:5173`. Sign in with a seeded or provisioned user, switch entity/supplier context when applicable, and use navigation for platform or entity admin when permitted.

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

Integration tests use Testcontainers when Docker is available.

## CI

GitHub Actions workflow [`.github/workflows/ci.yml`](.github/workflows/ci.yml) builds the .NET solution, runs tests, and runs frontend lint, typecheck, tests, and build on push/PR.

## Architecture decisions

- [ADR-001 — Tenant isolation](docs/adr/ADR-001-tenant-isolation.md)
- [ADR-002 — Bilingual architecture](docs/adr/ADR-002-bilingual-architecture.md)

## Next phase

Phase 2 (procurement domain) starts only after explicit approval of Phase 1 sign-off.
