# ADR-0001: Foundational Architecture, Multi-Tenant Storage, Hybrid Data Access, UUIDv7 Keys & OSS Licensing Policy

| Field | Value |
| :--- | :--- |
| **Status** | Accepted |
| **Date** | 2026-12-01 |
| **Deciders** | Melih Sapmaz (Tech Lead / System Architect) |
| **Technical Scope** | System topology, PostgreSQL 17 tenancy & key design, EF Core 10 + Dapper split, OSS package governance |

---

## 1. Context & Problem Statement

**SentinelLicense** must enforce strict floating concurrent seat quotas (`MaxConcurrentSeats`) across hundreds of B2B tenants and thousands of field devices sending periodic heartbeats (`15–30s`) and continuous `jsonb` telemetry streams, while pushing sub-second operational state changes to live web dashboards.

Before writing production C# code, five irreversible or high-friction architectural choices must be settled with explicit operational trade-offs:
1. **Deployment & Code Topology**: Modular Monolith vs Distributed Microservices.
2. **Multi-Tenant Data Partitioning**: Shared Database + `TenantId` vs Database-per-Tenant / Schema-per-Tenant.
3. **Data Access Strategy**: Pure EF Core vs Pure Micro-ORM vs Hybrid EF Core 10 + Dapper.
4. **Primary Key Format**: Application-generated `UUIDv7` vs `UUIDv4` vs `BIGINT IDENTITY`.
5. **Third-Party Dependency Governance**: Handling recent .NET ecosystem license shifts (MediatR, FluentAssertions v8, MassTransit v9).

---

## 2. Decisions & Trade-Off Analysis

### Decision 1: Clean Architecture Modular Monolith (Over Microservices)
- **Chosen**: A single deployable `.NET 10` host (`Sentinel.Api`) structured with compile-time Clean Architecture layers (`Domain` → `Application` → `Infrastructure` → `Api`) and decoupled asynchronous internal/integration consumers via MassTransit + RabbitMQ.
- **Rejected**: Splitting `AuthService`, `LicenseLeaseService`, `DeviceService`, and `TelemetryService` into separate network-isolated microservices from Day 1.
- **Engineering Rationale**:
  - **ACID Seat Enforcement**: Acquiring a seat requires validating device/tenant state, atomically incrementing `Licenses.ActiveSeatsCount`, inserting `LicenseSessions`, and recording an `OutboxMessage`. Inside a modular monolith, this executes in **one single-node PostgreSQL transaction (< 3ms)** instead of a brittle cross-service Saga or distributed lock.
  - **Operational Density**: Zero service-mesh, gRPC contract versioning, or multi-repo CI/CD tax while keeping domain boundaries decoupled enough that `TelemetryIngestionConsumer` can be extracted into a dedicated worker container later by changing hosting registration alone.
- **Risk & Mitigation**: Accidental cross-module spaghetti is prevented by strict project-reference rules (`Domain` has zero NuGet dependencies; `Application` cannot reference `Infrastructure`) and architecture tests.

---

### Decision 2: Shared PostgreSQL 17 Database + Non-Nullable `TenantId` + Bootstrap System Tenant
- **Chosen**: Shared tables in a single PostgreSQL 17 database where every tenant-scoped entity implements `ITenantScoped` (`Guid TenantId NOT NULL`), backed by a deterministic **Bootstrap System Tenant** (`00000000-0000-7000-8000-000000000001`) for `SystemAdmin` accounts.
- **Rejected**:
  - *Database-per-Tenant*: Breaks Npgsql connection pooling beyond ~100 tenants (`100 tenants × 20 pool size = 2,000 PostgreSQL backends`), complicates fleet-wide `StaleSessionSweeperService` scheduling, and multiplies schema migration blast radius.
  - *Nullable `TenantId` on `Users`*: In SQL, `NULL != NULL` inside standard `UNIQUE ("TenantId", "Email")` constraints (unless `NULLS NOT DISTINCT` is manually maintained everywhere) and introduces null-branch edge cases in Global Query Filters.
- **Risks & Mitigations**:
  1. **Cross-Tenant Data Leak (IDOR/BOLA)**: Mitigated via **4-layer defense in depth** (ADR-0002 on Day 7): EF Core Global Query Filters, `SaveChangesAsync` tenant write-guard, mandatory `WHERE "TenantId" = @TenantId` code-review gate on all Dapper SQL, and `tenant:{TenantId}` namespacing on Redis & SignalR.
  2. **Noisy Neighbor Contention**: Mitigated by tenant-leading composite B-Tree indexes (`("TenantId", ...)`), per-tenant/per-device ASP.NET Core Rate Limiting, and asynchronous RabbitMQ decoupling for bursty telemetry writes.

---

### Decision 3: Hybrid CQRS Persistence — EF Core 10 (Writes) + Dapper (Analytical Reads)
- **Chosen**:
  - **Command / Transactional Path (`EF Core 10`)**: Schema migrations, entity lifecycle management, Global Query Filters, PostgreSQL `xmin` concurrency tokens, atomic conditional SQL updates, and MassTransit EF Core Transactional Outbox.
  - **Analytical / Reporting Path (`Dapper` over `IDbConnectionFactory`)**: Dashboard KPI rollups (`/reports/dashboard-summary`), historical concurrency windowing (`/reports/license-utilization`), and PostgreSQL `jsonb` aggregations (`/reports/telemetry-stats`).
- **Rejected**:
  - *EF Core Everywhere*: Expressing multi-CTE single-round-trip KPI summaries, `FILTER (WHERE ...)`, and `PERCENTILE_CONT` over `jsonb` fields in LINQ either forces client-side evaluation traps, suboptimal generated SQL, or raw `SqlQueryRaw` anyway—while paying change-tracker / materialization overhead.
  - *Dapper Everywhere*: Loses declarative schema migrations, automatic Global Query Filters on CRUD endpoints, and turnkey MassTransit EF Core Outbox integration.
- **Risk & Mitigation**: Raw SQL in Dapper bypasses EF Core Global Query Filters; therefore, every Dapper handler **must** accept `TenantId` from `ITenantContext` and pass `@TenantId` in `CommandDefinition` with `CancellationToken`.

---

### Decision 4: Application-Generated `UUIDv7` (`Guid.CreateVersion7()`) Primary Keys
- **Chosen**: Native `.NET 9/10` `Guid.CreateVersion7()` assigned inside `BaseEntity` upon instantiation, mapped to PostgreSQL native `uuid` (`16 bytes`).
- **Rejected**:
  - *Random `UUIDv4` (`Guid.NewGuid()`)*: Uniformly random 122-bit distribution scatters `INSERT`s across every leaf page of PostgreSQL B-Tree indexes (`PK` + composite indexes). Once `TelemetryEvents` and `LicenseSessions` exceed `shared_buffers`, UUIDv4 causes ~50% page fragmentation, constant page splits, buffer cache thrashing, and severe `full_page_writes` WAL write amplification.
  - *Sequential `BIGINT IDENTITY`*: Leaks business growth/volume velocity if exposed externally, simplifies IDOR enumeration attacks, and requires database round-trips (or `HiLo` sequences) before domain events can reference aggregate IDs prior to `SaveChangesAsync`.
- **Engineering Rationale**: `UUIDv7` (RFC 9562) places a **48-bit Unix epoch millisecond timestamp** in the most significant bits followed by **74 bits of CSPRNG randomness**. New rows append monotonically to the right-most B-Tree leaf pages in PostgreSQL (near-`BIGINT` insert throughput and cache locality) while remaining globally unique, non-enumerable, and immediately available in memory in `Sentinel.Domain`.

---

### Decision 5: Strict Zero License-Encumbered Open-Source Stack
- **Chosen**: Only OSI-approved (`MIT`, `Apache-2.0`, `BSD`) package versions are permitted in `Directory.Packages.props`:
  1. **Custom CQRS Dispatcher** (`ICommand<T>`, `IQuery<T>`, `IRequestHandler<TReq, TRes>`, `IRequestDispatcher` + DI pipeline behaviors for Logging & `FluentValidation`) instead of commercial **MediatR (v12.5+/v13+)**.
  2. **`Shouldly` (`BSD-2-Clause`) + native `xUnit`** instead of commercial **FluentAssertions (v8+ Xceed license)**.
  3. **`MassTransit` pinned strictly to `v8.x` (`Apache-2.0`)** rather than commercial **MassTransit `v9.x`**.
- **Engineering Rationale**: Eliminates per-developer commercial seat compliance liabilities in enterprise deployments, removes black-box reflection overhead from the hot request pipeline, and keeps CI/CD builds reproducible without proprietary license keys.

---

## 3. Consequences Summary

### Positive
- Sub-10ms transactional seat locking with mathematical immunity against oversubscription (`CHECK` constraint + conditional `UPDATE` + partial unique active-session index).
- High-throughput time-series `TelemetryEvents` ingestion without PostgreSQL B-Tree index bloat thanks to `UUIDv7`.
- Zero commercial NuGet licensing friction across local dev, CI Testcontainers, and public production hosting.

### Negative / Trade-Offs Accepted
- Developers must maintain explicit SQL discipline (`WHERE "TenantId" = @TenantId`) in Dapper read handlers (enforced via Day 10 & Day 22 integration tests).
- Pinning MassTransit to `v8.x` requires monitoring upstream security patches on the `8.x` line or evaluating an internal `RabbitMQ.Client` + custom Outbox abstraction if long-term `8.x` maintenance ever sunsets.
