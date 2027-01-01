# ColdWatch Contribution Statement

**Course:** DI 322 Web Technologies, Project 2 (Storage Management with Weather Alerts)
**Repository:** https://github.com/suleman-badar/Cold-Watch

This statement records the actual components built and delivered by each member of the five person team across the Git commit history and merged pull requests.

| Member (GitHub) | Primary Area | Delivered Work & Key Artifacts |
|---|---|---|
| **Suleman Badar** (`suleman-badar`) | Architecture & DB Infrastructure, CI/CD, Docker, Integration & Release** | Built the 4 layer .NET 8 solution (`ColdWatch.sln`), `NpgsqlConnectionFactory`, `DapperUnitOfWork`, `DapperConfiguration` + `DapperTypeHandlers`, `DatabaseMigrator` (DbUp), `SystemClock`, `GlobalExceptionMiddleware` (`ProblemDetails`), `HealthController`, modular DI extensions and `Program.cs`. Authored `.github/workflows/ci.yml` (`CI Gate`), `ColdWatch.IntegrationTests`, full stack Docker Compose + Dockerfiles, `AlertRulesController`, `003_SeedMoreData.sql`, Fixed and integrated team PRs into `staging` and `main`. |
| **Aleeza Anwar** (`aleeza44`) | Scope, PostgreSQL Schema, Master Data & Stock Ledger** | PostgreSQL DDL migration (`001_InitialSchema.sql` with partial unique indexes and immutability trigger) and initial seed script (`002_SeedData.sql`). Built Master Data and Stock domain entities, DTOs, Dapper repositories, REST controllers , SQL test suite  and unit tests (PRs #18, #19). |
| **Syeda Rabbia Noor** (`Syeda-Rabbia-Noor`) | ** Rule Evaluation Engine & Anti Storm Alert Lifecycle** | Built  entities and alert engine interfaces, Dapper repositories, sustained danger detection, forecast expiry/invalidation, stale data alerts, anti storm dedup and comprehensive unit tests. PR #26 |
| **Yahya Kabir** (`YahyaKabir`) | ** Weather Ingestion Worker, Resilience, JWT Auth & Alert Delivery API** |. Built JWT authentication, role and location/region scope enforcement, typed `OpenMeteoClient` with `Microsoft.Extensions.Http.Resilience` (timeout, exponential retry, circuit breaker), polling, audit detail, ack/resolve and unit tests (PRs #17, #23, #25). |
| **Mah Rukh Iftikhar** (`Mah-Rukh-Iftikhar`) | **Frontend Web Application (`/frontend`)** | Built the complete React 18 + Vite + Tailwind CSS single page application (`frontend/src/`), Axios JWT client and error interceptor, `AuthContext` and role guarded routes, in memory demo adapter (`mock.js`), reusable UI primitives (`ui.jsx`, `Crud.jsx`) and all 6 screens: Login, Dashboard & Weather Overview, Rooms & Versioned Requirements, Products & Stock Ledger, Live Alerts Center (30s `updatedSince` polling, filters, audit drawer, ack/resolve) and Admin Rules & Users management with role based scope dropdowns (PRs #12, #13, #14, #15, #34, #35). |
