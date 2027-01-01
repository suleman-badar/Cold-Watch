# ColdWatch System Specification

**Stack:** .NET 8 (C#), Dapper, PostgreSQL 16, DbUp, React 18 + Vite + Tailwind CSS, Docker Compose

**Live API Documentation:** Served directly by the application at `/swagger` (`http://localhost:5057/swagger`)

---

## 1. Purpose and Users

ColdWatch tracks cold storage rooms, versioned temperature and humidity requirements, stored product inventory and outdoor weather conditions across multiple cities. When observed or forecast outdoor weather threatens a room's rated cooling capacity or humidity tolerance, ColdWatch raises risk alerts. 
### User Roles and Access Scopes
* **Operator:** Views assigned site rooms, records stock `In` and `Out` movements, views site alerts, acknowledges alerts with notes and resolves alerts once conditions return to safe range. Cannot override an active out of range resolve check and cannot modify master data or rules.
* **RegionalManager:** Views all facilities in their assigned region (for example `Punjab`), adds new versioned room requirements and may resolve an alert with an explicit `overrideReason` when readings are still out of range.
* **Admin:** Full access across all locations, manages locations, rooms, products, versioned alert rules and user accounts, and can trigger immediate weather polls. 
---

## 2. Scope, Out of Scope and Assumptions

### In Scope
* Master data management for locations (with coordinates and IANA timezone), cold rooms, append only versioned room requirements and products.
* Append only stock movement ledger (`In` / `Out`) with derived live and historical (`?asOf=`) balances, product compatibility checks (`422`), strict unit matching (`422`) and transaction scoped advisory locking against concurrent overdraws or capacity overflows.
* Scheduled per city outdoor weather ingestion from Open-Meteo with timeout, exponential retry, circuit breaker, outage logging and staleness detection.
* Rule evaluation engine supporting `Heat`, `Cold`, `HumidHigh`, `HumidLow` and `StaleData` across `Warning` and `Critical` severities, forecast invalidation/expiry, anti storm deduplication and sustained safe recovery with hysteresis.
* Authenticated REST API (JWT Bearer with role and location/region scopes), live Swagger UI, `updatedSince` polling endpoint and a React web frontend for operators, regional managers and admins.

### Deliberately Out of Scope
* Physical indoor IoT temperature or humidity sensors and device ingestion API keys.
* Billing, invoicing, route planning, multi unit automatic conversion (for example `kg` to `boxes`) and SMS/email push gateways.
* Distributed message brokers (Kafka / RabbitMQ) or multi region active active database replication.

### Key Assumptions
1. **Outdoor proxy assumption (A1):** No indoor sensors exist. Each room stores its cooling plant's outdoor ambient rating plus indoor product band. Alerts express environmental risk, not confirmed indoor spoilage.
2. **Product vs room validation:** At stock `In`, the room's active indoor band must sit within the product's required band and units must match (`422` otherwise). Once stored, weather alerts evaluate against the room's active requirement version.
3. **Workload profile:** Write steady and append only (~49 weather rows per city per hourly tick, small manual stock volume) and read light (indexed alert polls every 30 to 60 seconds). One PostgreSQL 16 instance handles this comfortably without a time series database.

---

## 3. Architecture Diagrams

### 3.1 System Component Diagram
![ColdWatch Component Diagram](./diagrams/component-diagram.svg)

### 3.2 Entity Relationship Diagram (PostgreSQL 16)
![ColdWatch Entity Relationship Diagram](./diagrams/er-diagram.svg)

### 3.3 Application Architecture and Layering Diagram
![ColdWatch Application Architecture Diagram](./diagrams/application-architecture-diagram.svg)

---

## 4. System Risks and Mitigations

| Risk | Impact | Current Mitigation | Next Step With More Time |
|---|---|---|---|
| **Outdoor proxy mismatch** | Indoor compressor failure during mild outdoor weather goes undetected. | Clearly labeled as outdoor weather risk alerts; operators can inspect room status and requirements. | Add an indoor sensor `WeatherReadingKind` and alert rule source. |
| **Single process background worker** | Running 2 API replicas would run 2 weather workers concurrently. | Single replica with `SemaphoreSlim`; DB unique indexes prevent duplicate readings or alerts. | Move worker into a dedicated host or acquire a PostgreSQL session advisory lock before each tick. |
| **JWT claim staleness on scope change** | Revoked location scopes remain valid until JWT expiry. | Short 30 minute token expiry with `ClockSkew = TimeSpan.Zero`. | Add refresh tokens and a token revocation check or short lived access tokens. |
| **Database growth over multi year horizon** | ~10M weather rows/year slows unindexed scans over time. | Indexed on `(location_id, kind, applies_at, fetched_at)` and `(updated_at)`. | Partition `weather_reading` and `alert_event` monthly and archive rows older than retention policy. |
