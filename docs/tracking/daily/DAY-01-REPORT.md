# Day 01 Engineering Report — System Design, Domain Model & Environment Verification

| Field | Value |
| :--- | :--- |
| **Date** | `2026-12-02` |
| **Day Number** | `Day 01 / 30` (`Week 1`) |
| **Hours Spent** | `5.0 hrs` |
| **Milestone / Tag** | `—` *(Target: `v0.1.0` on Day 05)* |
| **Commit** | *Pending commit* — `docs: initial system design and ADR-0001` |

---

## 1. What Was Built

### Files Created / Modified
- `.agent/rules/project-coach.md` — Always-on Principal .NET Architect & Coach operating rules, technical guardrails, `"Onaylıyorum"` design gate, `"Kırma Testi"` verification gate, and automated `"Gün X'i kapat"` disk protocol.
- `.gitignore` — Enterprise `.NET 10`, `Node/Next.js`, Docker volume, secret, and k6 artifact exclusions; initialized `git` on `main` and bound `origin` (`https://github.com/melihsapmaz/sentinel-license.git`).
- `docs/SYSTEM_DESIGN.md` — Canonical v1 architecture & contract specification: dual-plane Mermaid topology (`Bearer JWT` vs `X-Device-Api-Key`), 6-table `UUIDv7` `erDiagram`, Bootstrap System Tenant contract, composite/partial index & `CHECK` plan, 22-endpoint REST/SignalR catalog (`Idempotency-Key` + `ClientEventId` + RFC 7807 `ProblemDetails`), concurrency race proofs, and 8-scenario Failure Modes Matrix.
- `docs/decisions/ADR-0001-architecture-and-stack.md` — Foundational ADR covering Modular Monolith vs Microservices, Shared DB + non-nullable `TenantId` vs DB-per-Tenant, Hybrid EF Core 10 + Dapper, `UUIDv7` PostgreSQL B-Tree mechanics, and Zero-Commercial-License NuGet governance.
- `docs/tracking/PROGRESS.md`, `docs/tracking/DAILY_REPORT_TEMPLATE.md`, `docs/tracking/INTERVIEW_BANK.md` — Automated 30-day progress tracker, daily report blueprint, and 90-question interview bank.

### Technical Summary
Established the complete written architectural contract for **SentinelLicense** prior to writing C# code. Locked down security planes, multi-tenant schema invariants (`0 <= ActiveSeatsCount <= MaxConcurrentSeats` and non-nullable `TenantId` across all 5 tenant-owned tables via a deterministic Bootstrap System Tenant), idempotent retry semantics across synchronous HTTP mutations and asynchronous RabbitMQ telemetry consumers, and verified workstation readiness (`.NET 10.0.404 SDK`, `Docker Engine 29.10.1` Linux backend, `Docker Compose v5.8.1`, `Git 2.56.0`).

---

## 2. Architectural Decisions & Trade-offs Learned Today

| Decision / Pattern | Chosen Approach | Alternative Rejected | Key Trade-off / Rationale |
| :--- | :--- | :--- | :--- |
| **System Topology** | Clean Architecture Modular Monolith | Distributed Microservices | Keeps `Licenses` + `LicenseSessions` + `OutboxMessage` inside a single `< 3ms` PostgreSQL ACID transaction instead of distributed Sagas/locks, while preserving consumer extraction seams. |
| **Multi-Tenancy Schema** | Shared PostgreSQL 17 DB + `NOT NULL TenantId` + Bootstrap System Tenant | DB-per-Tenant or Nullable `Users.TenantId` | Preserves `O(1)` Npgsql connection pooling and avoids `NULL != NULL` unique-index edge cases on `("TenantId", "Email")`; requires strict EF Global Query Filters + Dapper `@TenantId` discipline. |
| **CQRS Data Access** | Hybrid EF Core 10 (Writes/Migrations/Outbox) + Dapper (Analytical Reads) | Pure EF Core or Pure Dapper | Combines declarative migrations and Outbox safety on writes with zero-tracking single-round-trip SQL & `jsonb` rollups on `/api/v1/reports/*`. |
| **Primary Keys** | Application-generated `UUIDv7` (`Guid.CreateVersion7()`) | `UUIDv4` (`Guid.NewGuid()`) / `BIGINT IDENTITY` | 48-bit Unix ms prefix prevents random PostgreSQL B-Tree page splits and `full_page_writes` WAL amplification while remaining unguessable (anti-IDOR) and available pre-commit. |
| **OSS Package Policy** | Custom CQRS Dispatcher + `Shouldly` + MassTransit `v8.x` (`Apache-2.0`) | MediatR v12.5+/v13+, FluentAssertions v8+, MassTransit v9 | Eliminates commercial seat-licensing liabilities in production/CI while removing reflection overhead on the hot CQRS path. |

- **Deep-Dive Notes**:
  - **Closing the Late-Heartbeat vs Stale-Sweeper Race**: Mutually exclusive `WHERE` predicates (`Status = 'Active' AND LeaseExpiresAtUtc > @UtcNow` for heartbeat vs `Status = 'Active' AND LeaseExpiresAtUtc <= @UtcNow FOR UPDATE SKIP LOCKED` for sweeper) plus decrementing `ActiveSeatsCount` strictly by transitioned row count prevents both zombie seats and negative counter drift.
  - **BOLA Existence Masking**: Cross-tenant lookups return `404 Not Found` rather than `403 Forbidden` because tenant predicates filter rows at the SQL layer, preventing cross-tenant UUID enumeration.

---

## 3. Verification & Break-Test Results ("Kırma Testi")

### Positive Verification (Build / Functional / Infra)
```powershell
dotnet --list-sdks
docker info --format "{{.OSType}}/{{.ServerVersion}}"
docker compose version
git --version
git remote -v
powershell -NoProfile -ExecutionPolicy Bypass -File verify_day01_contracts.ps1
```
- **Observed Result**:
  - Pre-flight check initially caught missing `.NET 10 SDK` (only `10.0.11` runtime was present) and missing `Docker Desktop`. Both were installed and verified: `.NET SDK 10.0.404`, `Docker linux/29.10.1`, `Docker Compose v5.8.1`, `git 2.56.0.windows.4`, `origin -> https://github.com/melihsapmaz/sentinel-license.git`.
  - Mermaid AST/Lexer validator passed on both `flowchart TB` (3 balanced subgraphs, quoted special labels, zero HTML tags) and `erDiagram` (all 6 `UUIDv7` entities, strict attribute grammar, `5/5` tenant-owned tables enforcing `NOT NULL TenantId`).

### Negative / Break-Test Execution ("Kırma Testi")
- **Failure Hypothesis Tested**:
  1. **Auth Plane Bleed & Missing Idempotency Audit** across all 22 v1 endpoints.
  2. **Discrete-Event Concurrency & Race Simulator**: (a) 10 simultaneous `acquire` requests against a 2-seat license; (b) duplicate `acquire` retry storm from an already-active device; (c) millisecond collision between `StaleSessionSweeperService` (`t = 90s`), a late `heartbeat` (`t = 90.001s`), and a delayed `/release` (`t = 91s`); (d) replaying an `Idempotency-Key` with a tampered `MaxConcurrentSeats` payload hash.
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File verify_day01_contracts.ps1
```
- **Observed System Behavior**:
  - `22/22` endpoints passed strict scheme isolation (`0` dual-scheme endpoints; `100%` `Idempotency-Key` / `ClientEventId` coverage on retriable writes).
  - Burst test: `2× 200 OK`, `8× 409 Conflict`, `ActiveSeatsCount = 2`.
  - Sweeper vs Late-Heartbeat vs Delayed-Release race: session swept once, late heartbeat rejected (`409 session.lease_expired`), delayed `/release` affected `0` rows (`ActiveSeatsCount = 1`, zero negative drift).
  - Tampered `Idempotency-Key` replay rejected with `422 Unprocessable Entity` (`idempotency.payload_mismatch`).
- **Bugs Caught & Fixed During Verification**:
  - **Caught Live `.NET` `tr-TR` Culture Case-Folding Trap ("Turkish-I Problem")**: On this `tr-TR` Windows environment, `.NET` culture-sensitive case-insensitive regex matching (`-notmatch` / `RegexOptions.IgnoreCase`) folded uppercase `'I'` in `Id` to dotless `'ı'` (`U+0131`), failing ASCII `[a-z]` validation. Fixed in verifier via ordinal case-sensitive matching (`-cmatch` / `-cnotmatch`) and queued mandatory `.NET` globalization analyzers (`CA1304`, `CA1307`, `CA1309`, `CA1310`) for Day 02 `Directory.Build.props`.

---

## 4. Gaps / Carry-overs to Next Day

- [ ] Enforce `.NET` globalization analyzers (`CA1304`, `CA1307`, `CA1309`, `CA1310`) inside Day 02's `Directory.Build.props` to permanently guard slugs, headers (`Idempotency-Key`, `X-Device-Api-Key`), and SQL identifiers against `tr-TR` culture bugs.
- [ ] Otherwise clean handoff to **Day 02 — Clean Architecture Skeleton & Docker Infrastructure**.

---

## 5. Enterprise Interview Questions & My Summarized Answers

### Q1: In SentinelLicense, `TelemetryEvents` and `LicenseSessions` sustain continuous high-frequency `INSERT` traffic across tenants. Explain at the PostgreSQL storage-engine level (`shared_buffers`, B-Tree leaf page splits, fill factor, and `full_page_writes` WAL amplification) why `Guid.NewGuid()` (`UUIDv4`) degrades write throughput once indexes outgrow RAM, how `.NET 10` `Guid.CreateVersion7()` (`UUIDv7`) solves this without the IDOR/enumeration and pre-commit round-trip drawbacks of `BIGINT IDENTITY`, and what minor timestamp-leakage trade-off `UUIDv7` introduces.
- **My Summarized Answer**: `UUIDv4` tamamen rastgele üretildiği için yeni kayıtlar B-Tree indeksinin sonuna değil ortalardaki sayfalara düşer; bu da page split'lere (sayfanın ikiye bölünmesine) ve ekstra disk/indeks alanı israfına yol açar. `BIGINT` sıralıdır ancak dışarıdan saldırganın bir sonraki kaydı tahmin etmesine (IDOR/enumeration) kapı açar. `UUIDv7` ise ilk bitlerinde zaman damgası tuttuğu için yeni kayıtlar hep indeksin en sonuna eklenir; kalan bitler rastgele olduğundan güvenlidir ve dışarıya yalnızca oluşturulma zamanını sızdırır ki bu da kritik bir gizlilik sorunu oluşturmaz.
- **Principal Coach Notes / Key Keywords**: `RFC 9562`, `48-bit Unix ms prefix + 74-bit CSPRNG`, `right-leaning B-Tree append locality`, `page split & ~50% fill factor under UUIDv4`, `PostgreSQL full_page_writes WAL bloat after checkpoint`, `pre-commit aggregate ID generation`, `millisecond creation-time metadata exposure`.

### Q2: Walk through why keeping `Licenses` and `LicenseSessions` inside a Modular Monolith with a single PostgreSQL ACID boundary beats a Microservice Saga for concurrent seat enforcement (`MaxConcurrentSeats`), and explain the exact failure mode that occurs if a late `Heartbeat` (`t ≈ 90s`), `StaleSessionSweeperService`, and a delayed `/release` collide concurrently—how do our SQL predicates, partial unique index, and `CHECK` constraints make double-decrement or seat over-allocation impossible?
- **My Summarized Answer**: Eşzamanlı isteklerde (race condition) fazladan koltuk tahsisini (oversubscription) engellemek için Modüler Monolit ve tek PostgreSQL atomik güncellemesi (`ActiveSeatsCount < MaxConcurrentSeats`) kullandık; DB satırı ilk gelen istek için kilitler, aksi halde ayrık servislerde birden fazla istek aynı anda boş koltuk görüp kotayı aşardı. Sweeper ile geciken `Release`/`Heartbeat` çarpışmasında ise `WHERE "Status" = 'Active'` şartı sayesinde yalnızca hâlâ aktif olan oturum kapatılıp sayacı düşürülür; böylece aynı koltuk iki kez düşürülemez.
- **Principal Coach Notes / Key Keywords**: `Single-node READ COMMITTED row lock (FOR NO KEY UPDATE) vs Saga eventual consistency`, `atomic conditional UPDATE`, `FOR UPDATE SKIP LOCKED`, `mutually exclusive Status = 'Active' state transition`, `decrement strictly by transitioned row count`, `partial unique index WHERE Status = 'Active'`, `CHECK (0 <= ActiveSeatsCount <= MaxConcurrentSeats)`.

### Q3: Why did we choose a Shared Database + non-nullable `TenantId` (backed by a Bootstrap System Tenant) over Database-per-Tenant for SentinelLicense's Npgsql + EF Core 10 + Dapper hybrid stack? Specifically, what breaks in connection pooling and SQL `UNIQUE` constraints if `TenantId` were nullable or split across per-tenant DBs, and why must cross-tenant resource lookups return `404 Not Found` instead of `403 Forbidden`?
- **My Summarized Answer**: SQL'de `NULL` karşılaştırmaları eşitlik sağlamadığı için nullable `TenantId` kullanmak `UNIQUE` indekslerin delinmesine yol açar; Bootstrap System Tenant ile tüm tablolarda `NOT NULL TenantId` korunur ve tüm müşteriler tek bir Npgsql bağlantı havuzunu paylaşır. Ayrıca başka bir müşterinin kaynağı sorgulandığında `403` dönmek "bu kayıt veritabanında var ama yetkin yok" bilgisini (existence oracle) sızdıracağı için gizlilik gereği `404 Not Found` dönülmelidir.
- **Principal Coach Notes / Key Keywords**: `Npgsql pool multiplication vs PostgreSQL max_connections`, `SQL NULL != NULL behavior in composite UNIQUE indexes`, `EF Core Global Query Filters vs raw Dapper @TenantId discipline`, `OWASP API1:2023 BOLA / anti-enumeration oracle (404 vs 403)`.
