# SentinelLicense — v1 System Design & Architecture Specification

| Metadata | Value |
| :--- | :--- |
| **System** | SentinelLicense — Enterprise Multi-Tenant Real-Time Licensing, Concurrent Seat Quota & Device Telemetry Platform |
| **Runtime & Stack** | `.NET 10 LTS`, ASP.NET Core Web API, PostgreSQL 17, EF Core 10 + Dapper, Redis 7, RabbitMQ + MassTransit v8.x (Apache-2.0), SignalR, Serilog + Seq + OpenTelemetry |
| **Architecture Style** | Clean Architecture — Modular Monolith with Transactional Outbox & Hybrid CQRS Persistence |
| **Status** | Approved Baseline (`v0.1` Architecture Contract — Day 01) |
| **Related ADRs** | [ADR-0001: Architecture & Technology Stack](./decisions/ADR-0001-architecture-and-stack.md) |

---

## 1. System Overview & Non-Negotiable Invariants

**SentinelLicense** governs commercial software/hardware entitlements, strict floating concurrent seat quotas (`MaxConcurrentSeats`), and high-frequency operational telemetry across isolated B2B customer tenants (`Tenants`) and field-deployed edge/desktop agents (`Devices`).

### Core Production Invariants
1. **Strict Seat Quota Safety (`0 <= ActiveSeatsCount <= MaxConcurrentSeats`)**: Under arbitrary millisecond-level parallel bursts, the system must never over-allocate seats beyond `MaxConcurrentSeats` nor drift below `0` during concurrent releases/expirations.
2. **Defense-in-Depth Multi-Tenant Isolation**: Every tenant-owned record carries a non-nullable `TenantId`. Cross-tenant reads and writes are blocked across EF Core Global Query Filters, `SaveChangesAsync` write guards, parameterized Dapper SQL predicates (`WHERE "TenantId" = @TenantId`), Redis key namespaces (`tenant:{TenantId}:*`), and SignalR group boundaries (`tenant:{TenantId}`).
3. **Dual-Plane Authentication Isolation**:
   - **Control Plane (`Authorization: Bearer <JWT>`)**: Human operators, tenant admins, system admins, and live SignalR dashboard clients.
   - **Device Data Plane (`X-Device-Api-Key: <raw-key>`)**: Field devices acquiring/heartbeating/releasing floating seats and streaming telemetry. Credentials from one plane are cryptographically and scheme-level rejected on the other.
4. **Reliable Eventing & Idempotent Mutation**: State mutations and domain integration events commit atomically via the **EF Core Transactional Outbox** before asynchronous dispatch to RabbitMQ. Retried client requests (`Idempotency-Key`) and redelivered broker messages (`ClientEventId`) produce deterministic single-effect outcomes.
5. **Bounded Zombie-Seat Recovery**: Field devices that lose power or network connectivity without calling `/release` automatically forfeit their seat within a deterministic upper bound of `LeaseTtl (90s) + SweeperInterval (15s) = 105s`.

---

## 2. High-Level System Architecture

```mermaid
flowchart TB
    subgraph Clients["External Clients & Edge Fleet"]
        AdminUI["React / Next.js Admin Dashboard"]
        SimFleet["Field Devices & C# Device Simulator (50-100 Nodes)"]
    end

    subgraph ApiHost["Sentinel.Api (.NET 10 Modular Monolith Host)"]
        RateLim["ASP.NET Core Rate Limiter (Token Bucket / Fixed Window)"]
        AuthGate["Dual Auth Gate (JWT Bearer vs X-Device-Api-Key)"]
        TenantCtx["TenantResolutionMiddleware (Scoped ITenantContext)"]
        CqrsPipe["Custom CQRS Pipeline (Logging + FluentValidation + Handler)"]
        ErrHandler["Global IExceptionHandler (RFC 7807 ProblemDetails)"]
        Hub["TelemetryHub (/hubs/telemetry - Group tenant:TenantId)"]
        Sweeper["StaleSessionSweeperService (15s PeriodicTimer)"]
        Consumers["MassTransit Consumers (Telemetry Ingestion, Audit, Hub Push)"]
    end

    subgraph DataInfra["Stateful Infrastructure & Messaging"]
        PG[("PostgreSQL 17 (UUIDv7, EF Core 10 Writes/Outbox, Dapper Reads)")]
        Redis[("Redis 7 (Cache-Aside, Rate Limit State, SignalR Backplane)")]
        RMQ[["RabbitMQ + MassTransit v8 (Exchanges, Queues, _error DLQ)"]]
        Obs["Serilog + Seq + OpenTelemetry OTLP Collector"]
    end

    AdminUI -->|"HTTPS REST (Bearer JWT)"| RateLim
    AdminUI <-->|"WSS SignalR (access_token JWT)"| Hub
    SimFleet -->|"HTTPS REST (X-Device-Api-Key + Idempotency-Key)"| RateLim

    RateLim --> AuthGate --> TenantCtx --> CqrsPipe
    CqrsPipe -.->|"Unhandled / Domain Errors"| ErrHandler
    CqrsPipe -->|"Transactional Writes + Outbox"| PG
    CqrsPipe -->|"Analytical SQL & jsonb Rollups (Dapper)"| PG
    CqrsPipe <-->|"Cache-Aside & Explicit Invalidation"| Redis
    RateLim <-->|"Counters / Buckets"| Redis

    PG -->|"Outbox Delivery Service"| RMQ
    CqrsPipe -->|"202 Accepted Publish"| RMQ
    RMQ -->|"Retry Policy (3x Exp Backoff) / DLQ"| Consumers
    Consumers -->|"Idempotent Insert (ClientEventId)"| PG
    Consumers -->|"IHubContext Push"| Hub
    Hub <-->|"Pub/Sub Scale-Out"| Redis

    Sweeper -->|"FOR UPDATE SKIP LOCKED"| PG
    ApiHost -.->|"Structured Logs, Traces & Metrics"| Obs
```

### Clean Architecture Dependency Rule
- **`Sentinel.Domain`**: Zero external NuGet packages. Entities, value objects, strongly-typed enums, `ITenantScoped`, domain invariants, and `Result<T>` / `Error` primitives.
- **`Sentinel.Application`**: References `Sentinel.Domain` only. Custom CQRS contracts (`ICommand<T>`, `IQuery<T>`, `IRequestHandler<TReq, TRes>`, `IRequestDispatcher`), pipeline decorators, `FluentValidation` validators, and infrastructure port interfaces (`IAppDbContext`, `IDbConnectionFactory`, `ICacheService`, `ITenantContext`).
- **`Sentinel.Infrastructure`**: Implements `Sentinel.Application` ports using EF Core 10 (`Npgsql`), Dapper, `StackExchange.Redis`, `MassTransit` v8.x (`RabbitMQ` + EF Outbox), JWT/Password hashing, and `DeviceApiKeyAuthenticationHandler`.
- **`Sentinel.Api`**: Composition Root, Minimal APIs / thin endpoint groups, middleware pipeline, `TelemetryHub`, `StaleSessionSweeperService`, OpenAPI + Scalar, and `/health/*` endpoints.

---

## 3. Domain Data Model & 6-Table Schema Contract

### Bootstrap System Tenant Decision
To keep `TenantId` strictly `NOT NULL` across **every** tenant-scoped table without nullable foreign-key exceptions or fractured unique indexes, database seeding provisions a deterministic, immutable **Bootstrap System Tenant**:
- `Id`: `00000000-0000-7000-8000-000000000001`
- `Slug`: `system`
- `Status`: `Active`
- `SystemAdmin` users belong to this bootstrap tenant and are granted controlled cross-tenant query capability exclusively on explicit system-administration endpoints via `.IgnoreQueryFilters()`.

### Entity-Relationship Diagram (6 Core Domain Tables)

```mermaid
erDiagram
    TENANTS ||--o{ USERS : "employs"
    TENANTS ||--o{ LICENSES : "owns"
    TENANTS ||--o{ DEVICES : "registers"
    TENANTS ||--o{ LICENSE_SESSIONS : "scopes"
    TENANTS ||--o{ TELEMETRY_EVENTS : "scopes"
    LICENSES ||--o{ LICENSE_SESSIONS : "allocates_seats"
    DEVICES ||--o{ LICENSE_SESSIONS : "acquires"
    DEVICES ||--o{ TELEMETRY_EVENTS : "emits"

    TENANTS {
        uuid Id PK "UUIDv7"
        varchar Name "NOT NULL (max 150)"
        varchar Slug UK "NOT NULL lowercase unique (max 64)"
        varchar Tier "Standard | Enterprise | System"
        varchar Status "Active | Suspended"
        timestamptz CreatedAtUtc "NOT NULL"
        timestamptz UpdatedAtUtc "NULL"
    }

    USERS {
        uuid Id PK "UUIDv7"
        uuid TenantId FK "NOT NULL -> Tenants.Id"
        varchar Email "NOT NULL (max 256)"
        varchar PasswordHash "NOT NULL (PBKDF2/Argon2)"
        varchar Role "SystemAdmin | TenantAdmin | Operator"
        varchar Status "Active | Disabled"
        char RefreshTokenHash "NULL SHA-256 (64)"
        timestamptz RefreshTokenExpiresAtUtc "NULL"
        char PreviousRefreshTokenHash "NULL reuse detection (64)"
        timestamptz RefreshTokenRotatedAtUtc "NULL"
        int SessionVersion "NOT NULL DEFAULT 1"
        timestamptz CreatedAtUtc "NOT NULL"
    }

    LICENSES {
        uuid Id PK "UUIDv7"
        uuid TenantId FK "NOT NULL -> Tenants.Id"
        varchar ProductCode "NOT NULL (max 64)"
        varchar LicenseKey UK "NOT NULL SNTL-XXXX-XXXX-XXXX"
        int MaxConcurrentSeats "NOT NULL CHECK > 0"
        int ActiveSeatsCount "NOT NULL CHECK 0..MaxConcurrentSeats"
        varchar Status "Active | Suspended | Expired | Revoked"
        timestamptz ExpiresAtUtc "NOT NULL"
        xid xmin "PostgreSQL optimistic concurrency token"
        timestamptz CreatedAtUtc "NOT NULL"
    }

    DEVICES {
        uuid Id PK "UUIDv7"
        uuid TenantId FK "NOT NULL -> Tenants.Id"
        varchar Name "NOT NULL (max 128)"
        varchar HardwareFingerprint "NOT NULL (max 128)"
        varchar ApiKeyPrefix "NOT NULL display/lookup prefix (16)"
        char ApiKeyHash UK "NOT NULL SHA-256 hex (64)"
        varchar Status "Online | Offline | Revoked"
        timestamptz LastSeenAtUtc "NULL"
        timestamptz CreatedAtUtc "NOT NULL"
    }

    LICENSE_SESSIONS {
        uuid Id PK "UUIDv7"
        uuid TenantId FK "NOT NULL -> Tenants.Id"
        uuid LicenseId FK "NOT NULL -> Licenses.Id"
        uuid DeviceId FK "NOT NULL -> Devices.Id"
        varchar Status "Active | Released | Expired | ForceRevoked"
        timestamptz AcquiredAtUtc "NOT NULL"
        timestamptz LastHeartbeatAtUtc "NOT NULL"
        timestamptz LeaseExpiresAtUtc "NOT NULL (Now + 90s)"
        timestamptz ReleasedAtUtc "NULL"
    }

    TELEMETRY_EVENTS {
        uuid Id PK "UUIDv7"
        uuid TenantId FK "NOT NULL -> Tenants.Id"
        uuid DeviceId FK "NOT NULL -> Devices.Id"
        varchar ClientEventId "NOT NULL idempotency key (max 64)"
        varchar EventType "HeartbeatMetrics | ThermalAlert | CrashDump | Custom"
        jsonb Payload "NOT NULL structured metrics document"
        timestamptz RecordedAtUtc "NOT NULL device timestamp"
        timestamptz IngestedAtUtc "NOT NULL server timestamp"
    }
```

> **Infrastructure Note (Day 12)**: On Day 12, MassTransit EF Core Outbox adds its internal infrastructure tables (`InboxState`, `OutboxMessage`, `OutboxState`) inside the same `AppDbContext` schema to provide transactional messaging without polluting `Sentinel.Domain`.

### Physical Constraints & Composite Index Plan

| Table | Index / Constraint Name | Definition | Operational Purpose |
| :--- | :--- | :--- | :--- |
| `Tenants` | `ux_tenants_slug` | `UNIQUE ("Slug")` | Instant slug resolution & duplicate prevention. |
| `Users` | `ux_users_tenant_email` | `UNIQUE ("TenantId", "Email")` | Per-tenant unique user identity with tenant-leading B-Tree locality. |
| `Users` | `ix_users_refresh_hash` | `INDEX ("RefreshTokenHash") WHERE "RefreshTokenHash" IS NOT NULL` | Sub-millisecond `/auth/refresh` lookup; `PreviousRefreshTokenHash` detects stolen token replay and increments `SessionVersion` + wipes active tokens. |
| `Licenses` | `ux_licenses_key` | `UNIQUE ("LicenseKey")` | Globally unique `SNTL-XXXX-XXXX-XXXX` entitlement lookup. |
| `Licenses` | `ix_licenses_tenant_status` | `INDEX ("TenantId", "Status", "ExpiresAtUtc")` | Tenant dashboard filtering & active license verification. |
| `Licenses` | `ck_licenses_seats_bounds` | `CHECK ("MaxConcurrentSeats" > 0 AND "ActiveSeatsCount" >= 0 AND "ActiveSeatsCount" <= "MaxConcurrentSeats")` | Hard storage-engine safety net; makes negative or over-subscribed seat counts impossible even under application bugs. |
| `Devices` | `ux_devices_api_key_hash` | `UNIQUE ("ApiKeyHash")` | O(log N) authentication lookup for `X-Device-Api-Key` SHA-256 hash. |
| `Devices` | `ux_devices_tenant_hw` | `UNIQUE ("TenantId", "HardwareFingerprint")` | Prevents duplicate registration of the same physical/virtual machine inside a tenant. |
| `Devices` | `ix_devices_tenant_status` | `INDEX ("TenantId", "Status", "LastSeenAtUtc" DESC)` | Supports Dapper online/offline fleet rollups and live device table sorting. |
| `LicenseSessions` | `ux_sessions_active_device_license` | `UNIQUE ("TenantId", "LicenseId", "DeviceId") WHERE "Status" = 'Active'` | **Partial Unique Index**: Guarantees a single device can hold at most **1** active seat per license regardless of concurrent network retries. |
| `LicenseSessions` | `ix_sessions_sweeper_active_exp` | `INDEX ("Status", "LeaseExpiresAtUtc") WHERE "Status" = 'Active'` | Minimal-footprint index scanned every 15s by `StaleSessionSweeperService`. |
| `LicenseSessions` | `ix_sessions_tenant_license_time` | `INDEX ("TenantId", "LicenseId", "AcquiredAtUtc" DESC)` | Supports Dapper `/reports/license-utilization` historical window queries. |
| `TelemetryEvents` | `ux_telemetry_dedup` | `UNIQUE ("TenantId", "DeviceId", "ClientEventId")` | Enforces idempotent ingestion (`ON CONFLICT DO NOTHING`) when RabbitMQ redelivers messages. |
| `TelemetryEvents` | `ix_telemetry_tenant_device_time` | `INDEX ("TenantId", "DeviceId", "RecordedAtUtc" DESC)` | Powers live console history & time-bounded Dapper telemetry aggregations. |

---

## 4. Security Boundaries & v1 API Contract

### Dual Authentication Scheme Matrix

| Plane | Header / Transport | ASP.NET Core Scheme | Principal Claims Populated | Cross-Plane Rejection Rule |
| :--- | :--- | :--- | :--- | :--- |
| **Control Plane** | `Authorization: Bearer <JWT>` (15m TTL) or `?access_token=<JWT>` on `/hubs/telemetry` | `Bearer` (`JwtBearerHandler`) | `sub` (`UserId`), `tenant_id` (`TenantId`), `role` (`SystemAdmin` \| `TenantAdmin` \| `Operator`), `ver` (`SessionVersion`) | Endpoints decorated exclusively with `Bearer` ignore `X-Device-Api-Key` and return `401 Unauthorized`. |
| **Device Data Plane** | `X-Device-Api-Key: sntl_dev_<32-byte-base62>` | `DeviceApiKey` (`DeviceApiKeyAuthenticationHandler`) | `device_id` (`DeviceId`), `tenant_id` (`TenantId`), `principal_type = "device"` | Endpoints decorated exclusively with `DeviceApiKey` reject `Bearer` tokens with `401 Unauthorized` (or `403 Forbidden` if authenticated under wrong policy). |

### Idempotency Strategy (`Idempotency-Key` vs `ClientEventId`)
1. **Synchronous Mutating REST Endpoints (`Idempotency-Key` HTTP Header)**:
   - Required/supported on `POST /api/v1/sessions/acquire`, `POST /api/v1/licenses`, and `POST /api/v1/devices` (`UUID` or up to 64 ASCII chars).
   - Scoped composite cache/store key: `idemp:tenant:{TenantId}:{Endpoint}:{IdempotencyKey}`.
   - Stores `{ RequestPayloadSha256, StatusCode, SerializedResponse }` for **24 hours** (with short in-flight lock for concurrent duplicate requests):
     - **Same key + identical payload hash**: Replays the original HTTP status and body without re-executing business state transitions.
     - **Same key + different payload hash**: Rejects immediately with `422 Unprocessable Entity` / `409 Conflict` (`idempotency.payload_mismatch`).
2. **Asynchronous Telemetry Ingestion (`ClientEventId` Payload Field)**:
   - `POST /api/v1/telemetry` accepts single or batched telemetry envelopes where every item carries a mandatory device-generated `ClientEventId`.
   - `TelemetryIngestionConsumer` executes deduplicated persistence backed by `ux_telemetry_dedup ("TenantId", "DeviceId", "ClientEventId")`, guaranteeing exactly-once row persistence under at-least-once RabbitMQ delivery.

### v1 HTTP & Real-Time Endpoint Catalog

| Method & Route | Plane / Auth Scheme | Policy / Role | Idempotency | Success | Failure Codes | Responsibility |
| :--- | :--- | :--- | :--- | :---: | :--- | :--- |
| `POST /api/v1/auth/register-tenant` | Public (`Anonymous`) | Rate-limited (`AuthFixed`) | Natural (`Slug` + `Email` unique) | `201` | `400, 409, 429` | Self-service / demo tenant + initial `TenantAdmin` provisioning. |
| `POST /api/v1/auth/login` | Public (`Anonymous`) | Rate-limited (`AuthFixed`) | Safe token issue | `200` | `400, 401, 429` | Validates credentials; issues 15m JWT + opaque Refresh Token. |
| `POST /api/v1/auth/refresh` | Public (`Anonymous`) | Refresh Token body | Single-use rotation | `200` | `400, 401, 429` | Rotates Refresh Token; triggers full session revocation if `PreviousRefreshTokenHash` is replayed. |
| `POST /api/v1/auth/logout` | Control (`Bearer`) | Any Authenticated User | Naturally idempotent | `204` | `401` | Clears stored `RefreshTokenHash` and bumps `SessionVersion`. |
| `POST /api/v1/tenants` | Control (`Bearer`) | `RequireSystemAdmin` | `Idempotency-Key` (opt) / `Slug` UK | `201` | `400, 401, 403, 409` | Administrative tenant creation. |
| `GET /api/v1/tenants/{id:guid}` | Control (`Bearer`) | `RequireTenantAdmin` (own) or `SystemAdmin` | Safe (`GET`) | `200` | `401, 404` | Returns tenant metadata (`404` if cross-tenant). |
| `POST /api/v1/licenses` | Control (`Bearer`) | `RequireTenantAdmin` | **`Idempotency-Key`** | `201` | `400, 401, 403, 409, 422` | Generates `SNTL-XXXX-XXXX-XXXX` license with seat quota & expiry. |
| `GET /api/v1/licenses` | Control (`Bearer`) | `RequireOperator`+ | Safe (`GET`) | `200` | `401` | Lists tenant-scoped licenses. |
| `GET /api/v1/licenses/{id:guid}` | Control (`Bearer`) | `RequireOperator`+ | Safe (`GET`) | `200` | `401, 404` | Fetches single tenant-scoped license (`404` on cross-tenant BOLA probe). |
| `POST /api/v1/licenses/{id:guid}/suspend` | Control (`Bearer`) | `RequireTenantAdmin` | Naturally idempotent | `200` | `401, 403, 404, 409` | Suspends license (`xmin` checked) + invalidates Redis metadata cache immediately. |
| `POST /api/v1/devices` | Control (`Bearer`) | `RequireTenantAdmin` | **`Idempotency-Key`** | `201` | `400, 401, 403, 409` | Registers device; returns plaintext `X-Device-Api-Key` **once**; stores `SHA-256` hash. |
| `POST /api/v1/devices/{id:guid}/revoke` | Control (`Bearer`) | `RequireTenantAdmin` | Naturally idempotent | `200` | `401, 403, 404` | Marks device `Revoked`, force-expires active sessions, frees seats, and deletes Redis auth cache key. |
| `POST /api/v1/devices/{id:guid}/rotate-key` | Control (`Bearer`) | `RequireTenantAdmin` | **`Idempotency-Key`** | `200` | `401, 403, 404, 409` | Atomically swaps `ApiKeyHash`, evicts old Redis key, returns new raw key once. |
| `POST /api/v1/sessions/acquire` | **Device (`DeviceApiKey`)** | `RequireActiveDevice` | **`Idempotency-Key`** + Active Session UK | `200` | `400, 401, 403, 404, 409, 429` | Acquires or reuses active seat (`LeaseExpiresAtUtc = UtcNow + 90s`); returns `409` when seats are full. |
| `POST /api/v1/sessions/{id:guid}/heartbeat` | **Device (`DeviceApiKey`)** | `RequireActiveDevice` | Naturally idempotent TTL extension | `200` | `401, 404, 409, 429` | Extends `LeaseExpiresAtUtc` (`+90s`) and updates `Devices.LastSeenAtUtc`. |
| `POST /api/v1/sessions/{id:guid}/release` | **Device (`DeviceApiKey`)** | `RequireActiveDevice` | Naturally idempotent | `200` / `204` | `401, 404` | Transitions session to `Released` and atomically decrements `ActiveSeatsCount` once. |
| `POST /api/v1/telemetry` | **Device (`DeviceApiKey`)** | `RequireActiveDevice` | **`ClientEventId`** per event | `202` | `400, 401, 413, 429` | Validates batch & publishes to RabbitMQ for non-blocking ingestion. |
| `GET /api/v1/reports/dashboard-summary` | Control (`Bearer`) | `RequireOperator`+ | Safe (`GET` - Dapper) | `200` | `401` | Single-round-trip SQL rollup: seats, utilization %, online/offline devices, recent quota rejections. |
| `GET /api/v1/reports/license-utilization` | Control (`Bearer`) | `RequireOperator`+ | Safe (`GET` - Dapper) | `200` | `400, 401` | Time-bucketed concurrency & quota-rejection analytics (`WHERE "TenantId" = @TenantId`). |
| `GET /api/v1/reports/telemetry-stats` | Control (`Bearer`) | `RequireOperator`+ | Safe (`GET` - Dapper) | `200` | `400, 401` | PostgreSQL `jsonb` metric aggregations (`AVG`, `MAX`, `PERCENTILE_CONT`) scoped by `@TenantId`. |
| `WSS /hubs/telemetry` | Control (`Bearer`) | `RequireOperator`+ | Connection-scoped | `101` | `401` | Pushes `OnSessionChanged`, `OnQuotaAlert`, `OnTelemetryReceived`, `OnDeviceStatusChanged` to `tenant:{TenantId}`. |
| `GET /health/live` & `/health/ready` | Ops (`Anonymous`) | Internal / Public probe | Safe (`GET`) | `200` | `503` | Liveness check vs readiness probe (PostgreSQL + Redis + RabbitMQ connectivity). |

### Standard RFC 7807 `ProblemDetails` Error Envelope
All non-2xx API responses emit `application/problem+json` with deterministic error taxonomy and zero internal stack traces outside `Development`:

```json
{
  "type": "https://docs.sentinellicense.dev/errors/license.quota-exceeded",
  "title": "Concurrent Seat Quota Exceeded",
  "status": 409,
  "detail": "License 'SNTL-9F2A-44C1-88B0' has reached its maximum of 35 concurrent seats.",
  "instance": "/api/v1/sessions/acquire",
  "errorCode": "license.quota_exceeded",
  "traceId": "00-7f9b8c2d1a4e5f60718293a4b5c6d7e8-9a1b2c3d4e5f6071-01"
}
```

> **Security Rule (BOLA / IDOR Masking)**: Because EF Core Global Query Filters and Dapper `@TenantId` predicates exclude rows belonging to other tenants at the SQL query level, attempting to `GET`, `POST`, or `DELETE` another tenant's `LicenseId`, `DeviceId`, or `SessionId` deterministically returns **`404 Not Found`** rather than `403 Forbidden`, leaking zero existence oracle information.

---

## 5. Concurrency Strategy & Race-Condition Proofs

### A. Atomic Seat Acquisition (`POST /api/v1/sessions/acquire`)
Executed inside a single `READ COMMITTED` PostgreSQL transaction:
1. **Idempotent Active Lease Check**: Query `LicenseSessions` for `("TenantId", "LicenseId", "DeviceId") WHERE "Status" = 'Active' AND "LeaseExpiresAtUtc" > @UtcNow`. If present, extend `LeaseExpiresAtUtc = @UtcNow + 90s` and return `200 OK` without incrementing `ActiveSeatsCount`.
2. **Atomic Conditional Quota Increment**:
   ```sql
   UPDATE "Licenses"
   SET "ActiveSeatsCount" = "ActiveSeatsCount" + 1
   WHERE "Id" = @LicenseId
     AND "TenantId" = @TenantId
     AND "Status" = 'Active'
     AND "ExpiresAtUtc" > @UtcNow
     AND "ActiveSeatsCount" < "MaxConcurrentSeats";
   ```
   - PostgreSQL acquires a row-level `FOR NO KEY UPDATE` lock on the target `Licenses` row, re-evaluates the `WHERE` predicate against the latest committed tuple, and serializes concurrent attempts on that single license row for microseconds without locking unrelated licenses or tenants.
   - If `rowsAffected == 0`: Roll back, distinguish missing/inactive/expired license vs full quota, persist `LicenseQuotaExceededEvent` if full, and return `409 Conflict` (`license.quota_exceeded`).
3. **Insert Active Session + Outbox Event**:
   - Insert `LicenseSession` (`Status = 'Active'`, `LeaseExpiresAtUtc = @UtcNow + 90s`).
   - If two parallel requests from the **same** device raced past Step 1 simultaneously, `ux_sessions_active_device_license` throws `23505 unique_violation`, rolling back the second transaction (including its `+1` increment!) cleanly.
   - Enqueue `LicenseSessionAcquiredEvent` into EF Outbox and commit.

### B. Closing the Late-Heartbeat vs `StaleSessionSweeperService` Race
A classic distributed lease bug occurs when a slow heartbeat arrives at `t = 90.001s` at the exact millisecond the background sweeper expires the session, risking either a zombie active session with `0` counted seats or a double-decrement on `ActiveSeatsCount`.

SentinelLicense eliminates this race via **mutually exclusive state transitions**:
- **Heartbeat SQL**:
  ```sql
  UPDATE "LicenseSessions"
  SET "LastHeartbeatAtUtc" = @UtcNow,
      "LeaseExpiresAtUtc" = @UtcNow + INTERVAL '90 seconds'
  WHERE "Id" = @SessionId
    AND "TenantId" = @TenantId
    AND "DeviceId" = @DeviceId
    AND "Status" = 'Active'
    AND "LeaseExpiresAtUtc" > @UtcNow;
  ```
  If `rowsAffected == 0`, the lease has already expired or been revoked; the API returns `409 Conflict` (`session.lease_expired`), forcing the device through a clean `/acquire`.
- **Sweeper Batch SQL (Multi-Instance Safe)**:
  ```sql
  WITH expired AS (
      SELECT "Id", "TenantId", "LicenseId", "DeviceId"
      FROM "LicenseSessions"
      WHERE "Status" = 'Active'
        AND "LeaseExpiresAtUtc" <= @UtcNow
      ORDER BY "LeaseExpiresAtUtc"
      LIMIT 200
      FOR UPDATE SKIP LOCKED
  ),
  transitioned AS (
      UPDATE "LicenseSessions" s
      SET "Status" = 'Expired',
          "ReleasedAtUtc" = @UtcNow
      FROM expired e
      WHERE s."Id" = e."Id"
      RETURNING s."Id", s."TenantId", s."LicenseId", s."DeviceId"
  ) ...
  ```
  `ActiveSeatsCount` on each affected `License` is decremented strictly by `COUNT(*)` of rows returned by `transitioned` (clamped by `ck_licenses_seats_bounds`), and `/release` uses `WHERE "Id" = @SessionId AND "Status" = 'Active'` so releasing an already-swept session affects `0` rows and decrements `0` seats.

---

## 6. Failure Modes, Blast Radius & Mitigation Matrix

| # | Failure Scenario | Blast Radius | Detection Signal | Architectural Mitigation & Recovery Behavior |
| :-: | :--- | :--- | :--- | :--- |
| 1 | **Concurrent Burst on Last Available Seat** (e.g., 50 devices hit 2 remaining seats simultaneously) | Single `License` row contention (< 5ms) | `sentinel.leases.rejected` counter + `LicenseQuotaExceededEvent` | Atomic conditional `UPDATE` + `ck_licenses_seats_bounds` + partial unique active-session index guarantee exact `ActiveSeatsCount == MaxConcurrentSeats`; losers receive deterministic `409 Conflict` + `Retry-After` jitter hint. |
| 2 | **Field Device Power Loss / Network Partition** (no `/release` call) | Held seat stays unavailable temporarily | Missing heartbeats past `LeaseExpiresAtUtc` | `StaleSessionSweeperService` runs every `15s` with `FOR UPDATE SKIP LOCKED`, transitions stale leases (`> 90s`) to `Expired`, frees seats, marks device `Offline`, and emits `OnDeviceStatusChanged` to SignalR. |
| 3 | **RabbitMQ Broker Outage / Restart** | Async telemetry processing & live SignalR push delayed | `/health/ready` `503`, MassTransit broker circuit logs | **Lease Acquire/Release stays 100% available**: EF Core Transactional Outbox persists domain events in PostgreSQL inside the business transaction and automatically drains them to RabbitMQ upon broker recovery. |
| 4 | **Redis Outage / Connection Timeout** | Higher PostgreSQL read QPS; SignalR cross-node fan-out paused | `/health/ready` `503`, Serilog `CacheFallback` warnings | **Graceful Degradation (Day 15)**: `ICacheService` catches `RedisException` with short connect/sync timeouts (`500ms`), logs structured warning, and falls back directly to PostgreSQL so device auth & license checks stay online. |
| 5 | **Duplicate Telemetry / Client Network Timeout Retries** | Extra network/queue traffic | Duplicate key metrics / idempotency cache hits | REST mutations replay cached outcome via `Idempotency-Key`; `TelemetryIngestionConsumer` deduplicates via `ux_telemetry_dedup ("TenantId", "DeviceId", "ClientEventId")` without failing the batch. |
| 6 | **Poison / Malformed Broker Message** | Single message consumer failure | Seq error alert + RabbitMQ `_error` queue depth > 0 | MassTransit retry filter (`3` attempts with exponential backoff) isolates transient DB blips; deterministic poison payloads route to `*_error` Dead-Letter Queue without blocking healthy telemetry flow. |
| 7 | **Revoked Device API Key Used Within Cache TTL** | Potential unauthorized window if cache were stale | `POST /devices/{id}/revoke` audit log | **Explicit Synchronous Cache Eviction**: Revoke/rotate commands immediately `DEL tenant:global:devkey:{ApiKeyHash}` in Redis (plus short `60s` max TTL safety bound) and force-expire active sessions in PostgreSQL. |
| 8 | **Stolen Refresh Token Replay** | Compromised user session attempt | Security alert `auth.refresh_token_reuse_detected` | When a caller presents `PreviousRefreshTokenHash`, the server immediately zeroes `RefreshTokenHash`, increments `Users.SessionVersion`, and revokes the entire token family, forcing full re-authentication. |
