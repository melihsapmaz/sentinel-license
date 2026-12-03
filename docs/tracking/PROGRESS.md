# SentinelLicense — 30-Day Engineering Progress Tracker

> **Project**: SentinelLicense — Enterprise Multi-Tenant Real-Time Licensing, Concurrent Seat Quota & Device Telemetry Platform (`.NET 10 LTS`)  
> **Master Roadmap**: [MASTER_PLAN.md](./MASTER_PLAN.md) | **Interview Bank**: [INTERVIEW_BANK.md](./INTERVIEW_BANK.md) | **Report Template**: [DAILY_REPORT_TEMPLATE.md](./DAILY_REPORT_TEMPLATE.md)

---

## Overall Completion

`[████░░░░░░░░░░░░░░░░░░░░░░░░░░] 4/30 Days (13.3%)`

- **Current Phase**: Day 04 Completed — Ready for Day 05 (First Vertical Slice: Tenant & License Management + W1 Review)
- **Active Release Target**: `v0.1.0` (Week 1)
- **Last Updated**: 2026-12-03

---

## Weekly Milestones (Weeks 1–6)

- [ ] **Week 1 (`v0.1.0`)** — Architectural Foundation, Clean Architecture Skeleton, Docker Infra, EF Core 10 Schema & First Vertical Slice (Days 1–5)
- [ ] **Week 2 (`v0.2.0`)** — JWT + Refresh Rotation, Multi-Tenant Isolation, Device API Key Auth, Atomic Seat Concurrency & Dapper Reporting (Days 6–10)
- [ ] **Week 3 (`v0.3.0`)** — Distributed Systems: Redis Cache-Aside, Rate Limiting, RabbitMQ + MassTransit Transactional Outbox, DLQ & Stale Session Sweeper (Days 11–15)
- [ ] **Week 4 (`v0.4.0`)** — Real-Time SignalR + Redis Backplane, 100-Device C# Simulator & Live Admin Dashboard Integration (Days 16–20)
- [ ] **Week 5 (`v0.5.0`)** — Enterprise Quality: Unit Tests, Testcontainers Integration Suite, OpenTelemetry, k6 Load Benchmarks & OWASP Audit (Days 21–25)
- [ ] **Week 6 (`v1.0.0`)** — Production Dockerization, GitHub Actions CI/CD, Live Cloud Deployment, Flagship README/Demo & Portfolio Launch (Days 26–30)

---

## Daily Execution Matrix (30 Working Days)

**Status Legend**: `⬜` Pending | `🔄` In Progress | `✅` Completed

| Day | Week | Title | Status | Date | Key Deliverable | Report Link |
| :---: | :---: | :--- | :---: | :---: | :--- | :---: |
| 01 | W1 | System Design, Domain Model & Environment Verification | ✅ | 2026-12-02 | `docs/SYSTEM_DESIGN.md` & `ADR-0001` | [DAY-01-REPORT.md](./daily/DAY-01-REPORT.md) |
| 02 | W1 | Clean Architecture Skeleton & Docker Infrastructure | ✅ | 2026-12-02 | `SentinelLicense.sln`, CPM props & healthy `docker-compose.yml` | [DAY-02-REPORT.md](./daily/DAY-02-REPORT.md) |
| 03 | W1 | Domain Entities, EF Core 10 & Migration Strategy | ✅ | 2026-12-02 | 6 UUIDv7 entities, `xmin` concurrency, composite indexes & `InitialCreate` | [DAY-03-REPORT.md](./daily/DAY-03-REPORT.md) |
| 04 | W1 | API Pipeline, Custom CQRS Dispatcher, Validation & Logging | ✅ | 2026-12-03 | License-free CQRS pipeline, RFC 7807 `ProblemDetails`, Serilog + Seq + Scalar | [DAY-04-REPORT.md](./daily/DAY-04-REPORT.md) |
| 05 | W1 | First Vertical Slice (Tenant & License Management) & W1 Review | ⬜ | — | `/api/v1/tenants` & `/api/v1/licenses`, crypto keygen, `v0.1.0` tag | — |
| 06 | W2 | JWT Authentication, Refresh Token Rotation & RBAC | ⬜ | — | `/api/v1/auth/*`, 15m JWT, refresh reuse detection & RBAC policies | — |
| 07 | W2 | Multi-Tenancy Isolation (Global Query Filters) | ⬜ | — | `ITenantContext`, EF Global Query Filters, write guards & `ADR-0002` | — |
| 08 | W2 | Device Authentication (Custom API Key Auth) & Lifecycle | ⬜ | — | `X-Device-Api-Key` auth handler, SHA-256 hashed keys, register/revoke/rotate | — |
| 09 | W2 | License Lease, Heartbeat & Concurrent Seat Lock | ⬜ | — | `/api/v1/sessions/*`, atomic SQL seat guard + `xmin` & `ADR-0003` | — |
| 10 | W2 | Hybrid Data Access: High-Performance Reporting with Dapper | ⬜ | — | `/api/v1/reports/*` via Dapper + `jsonb` SQL aggregations, `v0.2.0` tag | — |
| 11 | W3 | Redis Cache-Aside & Per-Tenant / Per-Device Rate Limiting | ⬜ | — | `ICacheService` with explicit invalidation + Token Bucket / Fixed Window limiters | — |
| 12 | W3 | RabbitMQ + MassTransit & Transactional Outbox Pattern | ⬜ | — | EF Core Outbox migration, integration events, audit consumers & `ADR-0004` | — |
| 13 | W3 | Async Telemetry Ingestion, Idempotency & Dead-Letter Queue | ⬜ | — | `202 Accepted` `/api/v1/telemetry`, `ClientEventId` dedup, retry + `_error` DLQ | — |
| 14 | W3 | Background Services: Stale Session Sweeper | ⬜ | — | `StaleSessionSweeperService` (`PeriodicTimer` + `FOR UPDATE SKIP LOCKED`) | — |
| 15 | W3 | Resilience, Graceful Degradation & Week 3 Chaos Testing | ⬜ | — | Redis fallback to PostgreSQL, graceful shutdown & chaos verification, `v0.3.0` tag | — |
| 16 | W4 | SignalR Hub & Redis Backplane | ⬜ | — | `TelemetryHub` (`/hubs/telemetry`), `tenant:{TenantId}` isolation & Redis backplane | — |
| 17 | W4 | C# Device Simulator (`Sentinel.Simulator`) | ⬜ | — | Configurable 50–100 virtual device worker (lease, heartbeat, telemetry, crash sim) | — |
| 18 | W4 | Live Admin Dashboard (Core Skeleton & Auth) | ⬜ | — | `src/web` React/Next.js + TS + Tailwind, JWT refresh interceptor & summary KPIs | — |
| 19 | W4 | Dashboard Live Telemetry Stream & Admin Actions | ⬜ | — | SignalR auto-reconnect feed, live device state table & instant revoke/suspend actions | — |
| 20 | W4 | End-to-End Live System Integration & Week 4 Review | ⬜ | — | `docker compose --profile demo up` full-stack run & 15m resource stability check, `v0.4.0` | — |
| 21 | W5 | Unit Tests (Domain & Application Layers) | ⬜ | — | `Sentinel.UnitTests` (`xUnit` + `NSubstitute` + `Shouldly`) < 2s execution | — |
| 22 | W5 | Integration Tests with Real Infrastructure (Testcontainers) | ⬜ | — | `Sentinel.IntegrationTests` (Postgres/Redis/RabbitMQ containers) & `ADR-0005` | — |
| 23 | W5 | Observability (OpenTelemetry) & Health Checks | ⬜ | — | Distributed tracing, custom lease metrics, OTLP viewer & `/health/live` + `/health/ready` | — |
| 24 | W5 | k6 Load Testing & PostgreSQL `EXPLAIN ANALYZE` Optimization | ⬜ | — | `tests/load/k6-benchmark.js` & `docs/BENCHMARKS.md` (before/after p95 & RPS) | — |
| 25 | W5 | Security Audit (OWASP API Top 10) & Code Quality Sweep | ⬜ | — | OWASP verification checklist, `TreatWarningsAsErrors`, vulnerability scan, `v0.5.0` tag | — |
| 26 | W6 | Production Dockerization & Reverse Proxy | ⬜ | — | Chiseled/non-root multi-stage Dockerfiles & `docker-compose.prod.yml` with HTTPS proxy | — |
| 27 | W6 | GitHub Actions CI/CD Pipeline | ⬜ | — | `.github/workflows/ci.yml` (Testcontainers gate) & `cd.yml` (`ghcr.io` + deploy) | — |
| 28 | W6 | Live Cloud Deployment (Production Release) | ⬜ | — | Public HTTPS deployment, live demo simulator & automated data retention job | — |
| 29 | W6 | Flagship README, Architecture Diagrams & 2-Min English Demo Video | ⬜ | — | Root `README.md` with benchmarks/ADRs/diagrams & recorded English walkthrough | — |
| 30 | W6 | CV & LinkedIn Repositioning & Final System Design Mock Defense | ⬜ | — | Updated CV/portfolio, 90-Q review, `FINAL-RETROSPECTIVE.md`, `v1.0.0` release tag | — |

---

## Commit & Release Ledger

| Day | Date | Commit Hash | Commit Summary / Tag |
| :---: | :---: | :---: | :--- |
| 01 | 2026-12-02 | `a6e9f5d` | `docs: initial system design and ADR-0001` |
| 02 | 2026-12-02 | `3d086f7` | `chore: scaffold clean architecture solution and docker infrastructure` |
| 03 | 2026-12-02 | `270f882` | `feat(persistence): implement domain entities, EF Core 10 schema, and InitialCreate migration` |
| 04 | 2026-12-03 | *Pending commit* | `feat(api): add custom CQRS pipeline, RFC 7807 ProblemDetails, Serilog/Seq, and Scalar` |
