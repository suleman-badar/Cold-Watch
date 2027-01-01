# ColdWatch Architectural Decision Records (ADRs)

This log records every meaningful technical, schema, security and infrastructure decision approved by the project owner, along with its tradeoffs in ColdWatch and why alternatives were dropped.

## ADR 01: Use a `staging` Integration Branch Before Final Merge to `main`

* **Status:** Accepted
* **Decision:** Create a `staging` branch from `main`, retarget all feature pull requests to `staging` and merge `staging` into `main` only after end to end integration testing.
* **Why in this app:** Five team members are building interdependent modules (database schema, master data, rule engine, auth/weather and frontend) in parallel. Integrating into `staging` keeps `main` stable and demo ready while modules are still landing piecemeal.
* **Tradeoffs of `staging` in this app:**
  * Every teammate must branch from and target `staging` instead of `main`, which adds one extra branch to keep straight.
  * Delays merging into `main` until final integration, so `staging` must be kept continuously green.
* **Alternatives Considered and Why Dropped:**
  * **Trunk Based Development (merge directly to `main`):** Simpler for beginners, dropped because incomplete modules landing separately could leave `main` half integrated before the final demo.

## ADR 02: Dual Identifier Pattern on `app_user` (`INT id` + `UUID public_id`)

* **Status:** Accepted
* **Decision:** Keep `id INT GENERATED ALWAYS AS IDENTITY` as the internal primary key and foreign key target on `app_user`, and add `public_id UUID NOT NULL DEFAULT gen_random_uuid() UNIQUE` for external API exposure.
* **Why in this app:** Existing C# seam interfaces (`ICurrentUserService.UserId`, `IAlertLifecycleService`) and internal foreign keys already use `int`, while exposing sequential integer user IDs externally leaks user count and invites enumeration.
* **Tradeoffs of Dual IDs in this app:**
  * Adds one extra 16 byte column and unique index on `app_user`, and requires mapping between `public_id` at API edges and `id` internally.
* **Alternatives Considered and Why Dropped:**
  * **Sequential `INT` everywhere:** Leaks user count and allows guessing user IDs in API URLs.
  * **Replace `app_user.id` with `UUID` primary key:** Would break existing merged C# seam interfaces (`ICurrentUserService`, `IAlertLifecycleService`) and require cascading schema changes across all referencing tables.

## ADR 03: Disable DbUp Variable Substitution Globally

* **Status:** Accepted
* **Decision:** Add `.WithVariablesDisabled()` in `DatabaseMigrator.cs`.
* **Why in this app:** DbUp enables `$variable$` preprocessing by default, which crashed startup on `002_SeedData.sql` (`Variable 2b has no value defined`) when reading BCrypt password hashes starting with `$2b$11$...`, and conflicts with PostgreSQL dollar quoted functions (`$$`).
* **Tradeoffs of Disabling DbUp Variables in this app:**
  * SQL migration scripts cannot use DbUp `$token$` string substitution if we ever wanted dynamic SQL templating.
* **Alternatives Considered and Why Dropped:**
  * **Escape `$` inside seed SQL scripts:** Fragile and easy for teammates to forget whenever adding new seeded users or PL/pgSQL triggers.

## ADR 04: Single Unified `.github/workflows/ci.yml` With Native `git diff` Path Detection and Mandatory `CI Gate`

* **Status:** Accepted
* **Decision:** Consolidate backend, database migration and frontend checks into one `.github/workflows/ci.yml` that detects changed folders with native `git diff`, runs only affected jobs and finishes with an always run `CI Gate` job.
* **Why in this app:** Allows marking one single check (`CI Gate`) as mandatory in GitHub Branch Protection across all PR types (backend, SQL, frontend or docs) without skipped path filtered jobs hanging in "Waiting", while using zero third party actions and Node 24 native official actions (`checkout@v7`, `setup-dotnet@v6`, `setup-node@v7`).
* **Tradeoffs of Unified `ci.yml` + `CI Gate` in this app:**
  * One larger YAML file (~200 lines) instead of three smaller workflow files, and `changes` adds ~10 seconds of `git diff` overhead before jobs start.
* **Alternatives Considered and Why Dropped:**
  * **Three separate path filtered workflow files:** Simpler per file, dropped because GitHub Branch Protection permanently blocks PRs whenever a required path filtered workflow is skipped.
  * **Third party `dorny/paths-filter` action:** Adds external supply chain dependency and Node runtime deprecation risk when 20 lines of native `git diff` do the same job.


## ADR 05: Pure PostgreSQL 16 With Dapper and DbUp Instead of Entity Framework Core

* **Status:** Accepted
* **Decision:** Use `Npgsql` + **Dapper** with parameterized SQL and **DbUp** embedded `.sql` migrations (`000_InitCheck.sql`, `001_InitialSchema.sql`, `002_SeedData.sql`) instead of EF Core.
* **Why in this app:** ColdWatch relies heavily on PostgreSQL specific features: partial unique indexes (`ux_alert_active`), `pg_advisory_xact_lock`, append only triggers on `stock_movement`, window function balance checks and explicit `INSERT ... ON CONFLICT DO UPDATE` anti storm upserts.
* **Tradeoffs of Dapper + DbUp in this app:**
  * SQL strings are not validated at compile time, so typos in column names only fail at runtime unless covered by integration tests against PostgreSQL (addressed by ADR 19).
  * Mapping between `snake_case` columns and `PascalCase` properties must be configured explicitly (`MatchNamesWithUnderscores = true` and `DateOnly`/`DateTimeOffset` type handlers).
* **Alternatives Considered and Why Dropped:**
  * **Entity Framework Core:** Abstracts away SQL nicely for simple CRUD, dropped because partial indexes, advisory locks, window functions and `ON CONFLICT` upserts require raw SQL anyway and hide query behavior during viva explanation.

## ADR 06: Outdoor Weather Proxy Instead of Indoor Sensors

* **Status:** Accepted
* **Decision:** Monitor outdoor weather from **Open-Meteo** per active city (`Location`) and evaluate it against each room's versioned outdoor plant ratings (`ambient_min_c`, `ambient_max_c`), with no indoor sensor hardware or site API keys.
* **Why in this app:** Keeps project scope realistic for a 5 member course build while still delivering predictive weather risk alerting and cutting external calls from ~200 rooms to ~25 city lookups per poll.
* **Tradeoffs of Outdoor Proxy in this app:**
  * Outdoor temperature does not equal indoor chamber temperature; alerts represent environmental risk proxies, not confirmed indoor spoilage.
  * UI and API notices must communicate staleness and outages without claiming zero risk.
* **Alternatives Considered and Why Dropped:**
  * **Simulated indoor IoT sensors:** Out of scope for the specification and would require separate sensor ingestion keys, device provisioning and calibration logic.

## ADR 07: Append Only Stock Movement Ledger With `pg_advisory_xact_lock`

* **Status:** Accepted
* **Decision:** Never `UPDATE` or `DELETE` `stock_movement` rows (enforced by database trigger `stock_movement_no_update`). Derive live and historical (`?asOf=`) balances purely via `SUM(...)` and serialize `Out` movements per `(room_id, product_id)` using `pg_advisory_xact_lock(@roomId, @productId)` inside `IUnitOfWork`.
* **Why in this app:** Guarantees full auditability for historical stock queries and prevents two concurrent `Out` requests from both passing a balance check and overdrawing stock (verified in `concurrency_test.sh`: `-60` without lock vs `20` with lock).
* **Tradeoffs of Append Only Ledger in this app:**
  * Mistakes must be corrected with compensating movements rather than editing rows.
  * Balance queries aggregate over historical movements rather than reading a precomputed counter column.
* **Alternatives Considered and Why Dropped:**
  * **Mutable `current_stock` balance column:** Faster simple reads, dropped because it loses historical `@asOf` point in time queries and creates drift risk between balance and movements.

## ADR 08: Room Level Advisory Lock `(roomId, 0)` on Stock `In`

* **Status:** Accepted
* **Decision:** Acquire `pg_advisory_xact_lock(@roomId, 0)` on stock `In` movements in addition to `(roomId, productId)` before summing `RoomTotalAsync(roomId, Far)`.
* **Why in this app:** Two simultaneous `In` deliveries for **different** products in the same room take different `(roomId, productId)` locks. Without a shared room level lock, both can read the same room total and commit past `storage_room.capacity`.
* **Tradeoffs of Room Level Lock on `In` in this app:**
  * Concurrent `In` requests for different products in the same room wait on each other briefly (single room contention only; different rooms remain parallel).
  * Relies on real `product.id` identity values starting at `1` so `(roomId, 0)` never collides with a product lock.
* **Alternatives Considered and Why Dropped:**
  * **Product level lock only:** Leaves a real race condition allowing multi product capacity overflow.
  * **`SERIALIZABLE` isolation globally:** Higher retry complexity and unnecessary abort rates for unrelated writes.

## ADR 09: Strict 422 Unit Mismatch Check on Stock `In`

* **Status:** Accepted
* **Decision:** Reject stock `In` movements with HTTP `422 Unprocessable Entity` (`DomainRuleViolationException`) when `product.Unit` does not match `storage_room.CapacityUnit` (case insensitive).
* **Why in this app:** `RoomTotalAsync` sums raw quantities across all products in a room. Allowing mixed units (for example `boxes` into a `kg` room) produces nonsensical capacity checks and false rejections or silent overflows.
* **Tradeoffs of Strict Unit Matching in this app:**
  * A single room can only hold products sharing the same measurement unit unless automatic unit conversion is added later.
* **Alternatives Considered and Why Dropped:**
  * **Ignore units and sum raw quantities (initial simplification):** Dropped because `1 tonne` counted as `1 kg` or `500 boxes` added to `600 kg` breaks capacity correctness.
  * **Full unit conversion engine:** Overkill for current scope; can be added later if mixed unit rooms become a requirement.

## ADR 10: Append Only Versioned `room_requirement` Resolved by Room IANA Timezone

* **Status:** Accepted
* **Decision:** Store every change to room limits as a new `room_requirement` row with `effective_from` (`DATE`, never overwritten via `PUT`/`DELETE`) and resolve the active version using the local date in the room location's IANA timezone (`Asia/Karachi`, etc.).
* **Why in this app:** Preserves historical room limits for 3 month audits and prevents midnight UTC vs local date mismatches when deciding which requirement version applies to stock in checks and alert evaluations.
* **Tradeoffs of Local Date Versioning in this app:**
  * Queries must join `storage_room` and `location` to convert UTC timestamps via `AT TIME ZONE l.iana_timezone`.
  * Past `EffectiveFrom` dates are rejected with 400 so history stays append only.
* **Alternatives Considered and Why Dropped:**
  * **Overwrite thresholds in place:** Breaks historical audit trails because older alerts would point to modified limits.
  * **Use UTC date for `effective_from`:** Shifts the effective day for facilities outside UTC.

## ADR 11: Warn Rather Than Block When a New Requirement Version Puts Stored Stock Out of Band

* **Status:** Accepted
* **Decision:** When `POST /api/v1/rooms/{id}/requirements` inserts a new version, return `Warnings` listing currently stored products whose band no longer contains the new room band instead of rejecting the change. Insert the new version first so duplicate `effective_from` immediately fails with `409 Conflict` before running the warning query.
* **Why in this app:** Lets regional managers reflect urgent operational derating or maintenance limits immediately while surfacing affected inventory for follow up relocation.
* **Tradeoffs of Warn Not Block in this app:**
  * Operators must act on returned warnings manually; incompatible stock already inside the room is not automatically blocked or moved.
* **Alternatives Considered and Why Dropped:**
  * **Hard block with 422:** Could prevent managers from updating a room's true rated limits during an equipment downgrade.

## ADR 12: Alert Anti Storm Deduplication via Partial Unique Index

* **Status:** Accepted
* **Decision:** Enforce one live alert per `(room_id, rule_id, source_type)` where `state IN ('Open', 'Acknowledged')` using PostgreSQL partial unique index `ux_alert_active` paired with `INSERT ... ON CONFLICT DO UPDATE`. Keep `Forecast` and `Observation` distinct and never resolve alerts solely because weather data is missing or stale.
* **Why in this app:** Prevents duplicate alert spam across repeated hourly weather polls while allowing a new alert after a previous one is `Resolved` and preserving `Acknowledged` state on repeat ticks.
* **Tradeoffs of Partial Unique Index in this app:**
  * Rule evaluation must handle upsert semantics cleanly and snapshot trigger thresholds/readings on the alert row for audit accuracy.
* **Alternatives Considered and Why Dropped:**
  * **Application level check then insert without DB constraint:** Vulnerable to duplicate alerts under concurrent worker runs.

## ADR 13: Standard REST + RFC 7807 `ProblemDetails` + `PagedResult<T>` Instead of Global Envelope

* **Status:** Accepted
* **Decision:** Keep returning raw DTOs, lists or `PagedResult<T>` (`items`, `page`, `pageSize`, `totalCount`) directly with standard HTTP status codes on success, and return RFC 7807 `ProblemDetails` (`status`, `title`, `detail`, `instance`, `traceId`, optional `errors`) for all errors via `GlobalExceptionMiddleware`.
* **Why in this app:** Matches ASP.NET Core conventions, Swagger/OpenAPI schemas and the frontend Axios interceptor (`client.js`) without changing already merged controllers or adding redundant wrapper objects.
* **Tradeoffs of REST + `ProblemDetails` in this app:**
  * Success payloads do not share a single `{ success, data, error }` wrapper shape; clients inspect HTTP status codes for success vs error.
* **Alternatives Considered and Why Dropped:**
  * **Global `ApiResponse<T>` envelope wrapper:** Duplicates HTTP status codes in the JSON body and would require refactoring all merged controllers, tests and frontend callers (`client.js` and `mock.js`).

## ADR 14: JWT Bearer Role and `user_scope` Authorization

* **Status:** Accepted
* **Decision:** Authenticate with JWT Bearer tokens containing `sub`, `ClaimTypes.Role` (`Operator`, `RegionalManager`, `Admin`), `locationId` and `roomId` claims. Enforce both role and location/room scope across all location, room, stock and weather endpoints (returning `401` on missing/invalid user id and `403` via `ForbiddenScopeException` on out of scope access).
* **Why in this app:** Prevents horizontal privilege escalation where an authenticated operator or manager at Location A could read or mutate data belonging to Location B.
* **Tradeoffs of Claims Based Scope Checks in this app:**
  * Scope changes assigned in `user_scope` only take effect in JWT claims after token refresh or re-login (bounded by the 30 minute JWT expiry).
* **Alternatives Considered and Why Dropped:**
  * **Role only checks:** Violates ColdWatch multi site isolation requirements.

## ADR 15: `AbortController` in Frontend `useLoad` Hook

* **Status:** Accepted
* **Decision:** Use the browser built in `AbortController` and `signal` inside `useLoad` (and forward `signal` to Axios requests in `Dashboard.jsx` and `Alerts.jsx`) to abort previous in flight HTTP requests on unmount, dependency change or reload.
* **Why in this app:** Prevents stale responses from overwriting current screen state when users switch rooms, filters or pages quickly, and actually cancels the network request rather than merely ignoring late results.
* **Tradeoffs of `AbortController` in `useLoad` in this app:**
  * Requires callers to pass `signal` through to `api.get` and ignore `CanceledError`/`ERR_CANCELED` in `catch` blocks.
* **Alternatives Considered and Why Dropped:**
  * **Boolean `cancelled` flag only:** Prevents stale state updates, dropped as the sole mechanism because it lets unnecessary HTTP requests continue to completion.
  * **Add TanStack Query dependency:** Solves caching and cancellation well, dropped for now to keep frontend dependencies minimal.

## ADR 16: Single Command Full Stack Docker Compose Setup

* **Status:** Accepted
* **Decision:** Provide multi stage Dockerfiles for `backend` (.NET 8 SDK → ASP.NET runtime on port `5057`) and `frontend` (Node 22 Vite build → `nginx:alpine` SPA fallback on port `5173`), wired with PostgreSQL 16 (`5432`) in `docker-compose.yml` so `docker compose up --build` starts the entire app with one command.
* **Why in this app:** Eliminates local SDK, Node and PostgreSQL setup friction for teammates and demo evaluators.
* **Tradeoffs of Full Stack Docker Compose in this app:**
  * First build takes ~2 minutes to pull images and restore packages; frontend inside Docker defaults to `VITE_MOCK=true` until all backend endpoints are finished (overridable via `VITE_MOCK=false`).
* **Alternatives Considered and Why Dropped:**
  * **Docker for PostgreSQL only:** Kept as an optional local dev path in `README.md`, dropped as the only path because teammates still had to install matching .NET 8 and Node versions manually.

## ADR 17: Persistent Light and Dark Theme via `data-theme` Attribute

* **Status:** Accepted
* **Decision:** Keep ColdWatch's signature dark ink teal + warm cream palette as the default theme and add a light mode theme switched via `document.documentElement.dataset.theme` and persisted in `localStorage.theme`.
* **Why in this app:** Preserves ColdWatch's brand identity while giving users an airy high contrast light mode option with zero extra CSS/theme libraries.
* **Tradeoffs of CSS Attribute Overrides in this app:**
  * Adding new UI classes requires maintaining matching `[data-theme="light"]` overrides in `style.css` when colors differ between themes.
* **Alternatives Considered and Why Dropped:**
  * **Light mode only or dark mode only:** Rejected based on explicit owner preference for supporting both themes.

## ADR 18: Align `LocationWeatherResponse` With Frontend Contract

* **Status:** Accepted
* **Decision:** Rename `LocationWeatherResponse.LastSuccessfulFetchAt` → `LastFetchedAt` and `Current` → `LatestObservation` to match the already merged `Dashboard.jsx` and `mock.js` contract.
* **Why in this app:** Prevents empty weather cards (`"No data"` / `"never"`) when switching the frontend from `VITE_MOCK=true` to the live API.
* **Tradeoffs of Matching Existing Frontend Field Names in this app:**
  * `LatestObservation` is slightly longer than `Current`, and the frontend also expects `humidity` (currently aliased from PostgreSQL `humidity_pct` in `WeatherRepository.cs`).
* **Alternatives Considered and Why Dropped:**
  * **Rename fields on the frontend instead:** Possible, dropped because `Dashboard.jsx` and `mock.js` were already merged into `staging` using `latestObservation` and `lastFetchedAt`.

## ADR 19: Repository Integration Tests Against PostgreSQL 16 in CI

* **Status:** Accepted
* **Decision:** Add `backend/tests/ColdWatch.IntegrationTests` executing Dapper repositories directly against PostgreSQL 16 and run it inside `.github/workflows/ci.yml`'s `db` job whenever `Repositories/`, `Persistence/`, `tests/sql/`, `tests/ColdWatch.IntegrationTests/` or `Program.cs` change.
* **Why in this app:** Unit tests with mocked repositories do not execute SQL strings, so column mismatches like `succeeded`/`error_message`/`humidity` in PR 23 passed `dotnet build` and `dotnet test`. Running real repository tests in CI catches SQL typos before merge.
* **Tradeoffs of Integration Tests in CI in this app:**
  * Adds ~15 to 25 seconds to PRs touching repositories or migrations, and requires unique tagged rows plus cleanup so tests stay safe on a seeded database.
* **Alternatives Considered and Why Dropped:**
  * **Unit tests with mocks only:** Fast, dropped because Dapper SQL strings are unchecked at compile time and real bugs already slipped into PR 23.
  * **Manual SQL test script only:** Helps schema checks (`stock_and_schema_tests.sql`), dropped as the sole guard because it does not execute the C# Dapper repository queries.

## ADR 20: Keep `humidity_pct AS humidity` Alias on Weather Reads

* **Status:** Accepted
* **Decision:** Keep PostgreSQL column `weather_reading.humidity_pct` as the schema source of truth and alias it `humidity_pct AS humidity` in `WeatherRepository.cs` to map onto `WeatherReading.Humidity` and match the merged frontend (`Dashboard.jsx` and `mock.js`).
* **Why in this app:** `Dashboard.jsx` and `mock.js` are already merged into `staging` expecting `humidity`. Keeping the SQL alias avoids unnecessary cross layer churn while preserving the exact database column naming.
* **Tradeoffs of Aliasing `humidity_pct AS humidity` in this app:**
  * One minor naming difference exists between the SQL column (`humidity_pct`) and the C#/JSON property (`humidity`), so repository queries must keep the alias (guarded by `ColdWatch.IntegrationTests`).
* **Alternatives Considered and Why Dropped:**
  * **Rename `WeatherReading.Humidity` and frontend to `humidityPct`:** Cleaner 1:1 naming, dropped because it adds multi repo churn with zero functional gain once integration tests verify the alias directly.

## ADR 21: Version `alert_rule` Threshold Changes and Allow `isActive` Toggle Only on `PUT`

* **Status:** Accepted
* **Decision:** When `alert_rule` endpoints are implemented, keep `isActive` toggling on `PUT /api/v1/alert-rules/{id}`, while any change to rule thresholds (`threshold_margin`, `sustained_hours`, `horizon_hours`, `severity` or `operator`) must insert a **new version row** (deactivating the prior version) instead of overwriting historical rows in place.
* **Why in this app:** Preserves the 3 month audit invariant (historical alerts keep accurate references to the exact rule version and thresholds active when they fired) while keeping the Admin enable/disable toggle simple.
* **Tradeoffs of Versioned Rules With `isActive` Toggle in this app:**
  * Rule service logic must wrap deactivation + insert of the new version inside `IUnitOfWork` and respect the `ux_alert_rule_active_code` partial unique index.
* **Alternatives Considered and Why Dropped:**
  * **Overwrite thresholds in place via `UPDATE`:** Simpler endpoint, dropped because it corrupts auditability for historical alerts referencing that `rule_id`.

## ADR 22: Group Domain Enums and Exceptions by Domain Area

* **Status:** Accepted
* **Decision:** Consolidate the 11 single enum files and 5 single exception files in `ColdWatch.Domain` into 4 cohesive files while keeping namespaces (`ColdWatch.Domain.Enums` and `ColdWatch.Domain.Exceptions`) and type definitions unchanged: `AlertEnums.cs`, `RuleEnums.cs`, `OperationsEnums.cs` and `DomainExceptions.cs`.
* **Why in this app:** Removes visual folder clutter from 16 tiny files (3 to 12 lines each) without changing any calling code, tests, SQL mappings or API contracts.
* **Tradeoffs of Grouping by Domain Area in this app:**
  * Departs from strict one type per file .NET style rules (`SA1649`) and makes locating a single type by filename slightly slower in editors that rely on filename matching rather than symbol search.
* **Alternatives Considered and Why Dropped:**
  * **Keep 16 separate files:** Standard .NET convention, dropped by project owner preference to reduce clutter for tiny types.
  * **One single `Enums.cs` file:** Even fewer files, dropped in favor of domain area grouping so unrelated enums (alerts, rules and operations) stay organized.
