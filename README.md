# E-Procurement System

Government electronic procurement and tender management platform (greenfield). See [PROJECT_PLAN.md](./PROJECT_PLAN.md) for the full architecture and phased roadmap.

**Current status:** **Phase 0 only** — repository skeleton, health API, bilingual React shell, PostgreSQL via Docker Compose, ADRs, and CI. No authentication, tenancy, database, tenders, bids, scoring, or AI.

## Technology stack (approved)

| Layer | Technology |
|-------|------------|
| Frontend | React, TypeScript, Vite, i18next |
| Backend | ASP.NET Core Web API (.NET 10), Clean Architecture layers |
| Database | PostgreSQL (Docker for local dev; not connected in Phase 0) |
| AI (later) | FastAPI advisory service (placeholder folder only) |

## Repository structure

```
PROJECT_PLAN.md
README.md
docker-compose.yml
docs/adr/
src/client/          # React + TypeScript (Vite)
src/server/          # EProcurement.sln (Domain, Application, Infrastructure, Api)
src/services/ai-advisory/   # Phase 6 placeholder
tests/               # Unit + integration + e2e placeholder
.github/workflows/ci.yml
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) (LTS 22+ recommended for CI parity)
- [Docker Desktop](https://www.docker.com/) (for local PostgreSQL)

## PostgreSQL (Docker)

Copy environment defaults:

```bash
cp .env.example .env
```

Start PostgreSQL (localhost only):

```bash
docker compose up -d postgres
docker compose ps
```

Verify health status is `healthy`. Stop without removing data:

```bash
docker compose stop postgres
```

Do **not** use `docker compose down -v` unless you intend to delete the database volume.

## Backend API

```bash
dotnet restore src/server/EProcurement.sln
dotnet run --project src/server/EProcurement.Api/EProcurement.Api.csproj --launch-profile http
```

Use `--launch-profile https` for HTTPS and HTTP together (see `Properties/launchSettings.json`).

Health check (Development launch profiles):

- HTTP (`http` profile): `GET http://localhost:5263/health`
- HTTPS (`https` profile): `GET https://localhost:7097/health` (HTTP on the same profile: `http://localhost:5263/health`)

Expect `{ "status": "healthy" }`.

## Frontend

```bash
cd src/client
npm ci
npm run dev
```

Open the URL shown by Vite (typically `http://localhost:5173`). Use the language switcher to test English and Arabic (RTL).

## Tests and builds

**Backend** (from repository root):

```bash
dotnet restore src/server/EProcurement.sln
dotnet build src/server/EProcurement.sln
dotnet test src/server/EProcurement.sln
```

**Frontend**:

```bash
cd src/client
npm ci
npm test
npm run typecheck
npm run build
```

## CI

GitHub Actions workflow [`.github/workflows/ci.yml`](.github/workflows/ci.yml) builds the .NET solution, runs tests, and runs frontend typecheck, tests, and build on push/PR.

## Architecture decisions

- [ADR-001 — Tenant isolation](docs/adr/ADR-001-tenant-isolation.md)
- [ADR-002 — Bilingual architecture](docs/adr/ADR-002-bilingual-architecture.md)

## Next phase

Phase 1 (identity, tenancy, RBAC, RLS) starts only after explicit approval of Phase 0.
