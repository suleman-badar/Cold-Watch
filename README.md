# ColdWatch

**DI 322 Web Technologies, Project 2: Storage Management with Weather Alerts**

ColdWatch is a cold storage monitoring and environmental risk alerting platform built with **.NET 8 (C#)**, **Dapper**, **PostgreSQL 16** and **React + Vite**.

## Run the Complete App (Single Command with Docker)

### Prerequisites
* **Git**
* **Docker Desktop** (no local .NET or Node installation required)

### Start Everything
```bash
git clone https://github.com/suleman-badar/Cold-Watch.git && cd Cold-Watch && docker compose up --build
```

On Windows PowerShell:
```powershell
git clone https://github.com/suleman-badar/Cold-Watch.git; cd Cold-Watch; docker compose up --build
```

This single command builds and starts all three services in live API mode (`VITE_MOCK=false`):
* **Frontend UI:** http://localhost:5173
* **Backend API & Swagger:** http://localhost:5057/swagger
* **Health check:** http://localhost:5057/api/v1/health
* **PostgreSQL 16:** `localhost:5432` (database `coldwatch_db`, user `coldwatch`, password `coldwatch_dev_pw`)

DbUp applies SQL migrations and seed data (`000_InitCheck.sql` through `003_SeedMoreData.sql`) automatically when the backend starts.

### Seeded Demo Accounts
Password for all three accounts: `ChangeMe123!` (change before any real deployment).

| Username | Role | Scope |
|---|---|---|
| `admin` | `Admin` | All locations |
| `manager` | `RegionalManager` | Punjab region |
| `operator` | `Operator` | Lahore |

### Optional Frontend Demo Mode
To run the UI with in memory mock data instead of the live API:
```bash
VITE_MOCK=true docker compose up --build
```
On Windows PowerShell:
```powershell
$env:VITE_MOCK='true'; docker compose up --build
```

To stop all services:
```bash
docker compose down
```

## Run Locally Without Full Docker (Development Mode)

### Prerequisites
* **Git**
* **.NET 8 SDK** (`dotnet --version` should show `8.0.x`)
* **Node.js LTS** (`node --version` should show `20.x` or `22.x`)
* **Docker Desktop** (for PostgreSQL) or a local PostgreSQL 16 installation

### 1. Start PostgreSQL only
```bash
docker compose up -d postgres
```
Using a local PostgreSQL installation instead? Create a database named `coldwatch_db` and override `ConnectionStrings:DefaultConnection` in `backend/src/ColdWatch.Api/appsettings.Development.Local.json` (git ignored).

### 2. Restore, build, test and run the backend
```bash
dotnet restore backend/ColdWatch.sln
dotnet build backend/ColdWatch.sln --no-restore
dotnet test backend/ColdWatch.sln --no-build
dotnet run --project backend/src/ColdWatch.Api
```
Note: `ColdWatch.IntegrationTests` runs directly against PostgreSQL 16 (and executes in CI on pull requests touching database code). To run only unit tests without PostgreSQL:
```bash
dotnet test backend/tests/ColdWatch.UnitTests --no-build
```
Swagger opens at http://localhost:5057/swagger.

### 3. Install and run the frontend
In a second terminal:
```bash
cd frontend
cp .env.example .env.local
npm install
npm run dev
```
Open http://localhost:5173. `.env.example` defaults to `VITE_MOCK=false` and `VITE_API_URL=http://localhost:5057`.

## Repository Structure

```text
.
├── backend/
│   ├── ColdWatch.sln
│   ├── Dockerfile
│   ├── src/
│   │   ├── ColdWatch.Domain/          # Entities, enums and domain exceptions
│   │   ├── ColdWatch.Application/     # Interfaces, DTOs and business services
│   │   ├── ColdWatch.Infrastructure/  # Dapper repos, DbUp SQL migrations and weather worker
│   │   └── ColdWatch.Api/             # REST controllers, JWT auth, Swagger and ProblemDetails middleware
│   └── tests/
│       ├── ColdWatch.UnitTests/       # Fast unit tests with mocks (FluentAssertions)
│       └── ColdWatch.IntegrationTests/# Repository tests against PostgreSQL 16
├── frontend/                          # React 18, Vite 5 and Tailwind CSS 3 SPA (Nginx Dockerfile)
├── docs/                              # Specs, work division, folder structure and DECISIONS.md
├── .github/workflows/ci.yml           # Unified CI pipeline with mandatory CI Gate
├── docker-compose.yml                 # Full stack: PostgreSQL 16, .NET 8 API and React UI
├── .gitignore
└── README.md
```

* System specification: [docs/SPECIFICATION.md](./docs/SPECIFICATION.md)
* Contribution statement: [docs/CONTRIBUTION_STATEMENT.md](./docs/CONTRIBUTION_STATEMENT.md)
* Architecture diagrams: [Component Diagram](./docs/diagrams/component-diagram.svg), [ER Diagram](./docs/diagrams/er-diagram.svg) and [Application Architecture Diagram](./docs/diagrams/application-architecture-diagram.svg)
* Architectural decisions log: [docs/DECISIONS.md](./docs/DECISIONS.md)
* Folder layout and ownership: [docs/FOLDER_STRUCTURE.md](./docs/FOLDER_STRUCTURE.md)

## Tech Stack
* **Backend:** ASP.NET Core 8 Web API, Dapper, Npgsql, DbUp, Swashbuckle (Swagger), JWT Bearer Auth
* **Database:** PostgreSQL 16 (`TIMESTAMPTZ` UTC timestamps, `NUMERIC` measurements)
* **Weather Provider:** Open-Meteo (typed `HttpClient` + `Microsoft.Extensions.Http.Resilience`)
* **Testing:** xUnit, Moq, FluentAssertions, PostgreSQL 16 integration tests
* **Frontend:** React 18, Vite 5, Tailwind CSS 3, React Router 6, Axios

