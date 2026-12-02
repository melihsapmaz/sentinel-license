# Day 03 Engineering Report — Domain Entities, EF Core 10 & Migration Strategy

| Field | Value |
| :--- | :--- |
| **Date** | `2026-12-02` |
| **Day Number** | `Day 03 / 30` (`Week 1`) |
| **Hours Spent** | `5.5 hrs` |
| **Milestone / Tag** | `—` *(Target: `v0.1.0` on Day 05)* |
| **Commit** | *Pending commit* — `feat(persistence): implement domain entities, EF Core 10 schema, and InitialCreate migration` |

---

## 1. What Was Built

### Files Created / Modified
- `Directory.Packages.props`, `.config/dotnet-tools.json`, `.editorconfig` — Pinned `Microsoft.EntityFrameworkCore` (`10.0.15`), `Microsoft.EntityFrameworkCore.Design` (`10.0.15`), `Npgsql.EntityFrameworkCore.PostgreSQL` (`10.0.4`), and repo-local CLI `dotnet-ef` (`10.0.15`); marked scaffolded EF migrations as `generated_code = true`.
- `src/Sentinel.Domain/Common/` — `BaseEntity.cs` (`Guid.CreateVersion7()` + `CreatedAtUtc`), `ITenantScoped.cs`, `SystemConstants.cs` (Bootstrap System Tenant & `90s` default lease TTL), `Error.cs`, and `Result.cs` (`Result` / `Result<TValue>`).
- `src/Sentinel.Domain/Enums/DomainEnums.cs` — 8 strongly-typed enums (`TenantTier`, `TenantStatus`, `UserRole`, `UserStatus`, `LicenseStatus`, `DeviceStatus`, `SessionStatus`, `TelemetryEventType`).
- `src/Sentinel.Domain/Entities/` — 6 encapsulated rich domain entities (`Tenant.cs`, `User.cs`, `License.cs`, `Device.cs`, `LicenseSession.cs`, `TelemetryEvent.cs`) with `private` constructors, `private set` properties, invariant-enforcing `Create`/`Acquire` factory methods, and domain behavior methods (seat quota checks, refresh-token reuse detection, lease extension/expiration/force-revocation).
- `src/Sentinel.Infrastructure/Persistence/` — `AppDbContext.cs`, 6 `IEntityTypeConfiguration<T>` classes (`TenantConfiguration`, `UserConfiguration`, `LicenseConfiguration`, `DeviceConfiguration`, `LicenseSessionConfiguration`, `TelemetryEventConfiguration`), `Migrations/20261202182630_InitialCreate.cs`, idempotent `Seeding/DatabaseSeeder.cs`, and `DependencyInjection.cs`.
- `src/Sentinel.Api/Program.cs`, `appsettings*.json`, `Properties/launchSettings.json` — Wired `AddInfrastructure` and `--seed` / `Database:SeedOnStartup` execution.
- `tests/Sentinel.UnitTests/Domain/LicenseDomainTests.cs` & `tests/Sentinel.IntegrationTests/Persistence/PostgresSchemaAndConcurrencyTests.cs` — Unit invariant tests + live PostgreSQL 17 constraint & `xmin` concurrency break-tests.

### Technical Summary
Implemented the pure zero-dependency `Sentinel.Domain` model and the complete EF Core 10 + PostgreSQL 17 persistence layer (`Sentinel.Infrastructure`). Generated and applied the `InitialCreate` migration enforcing `UUIDv7` application-side keys (`ValueGeneratedNever`), native `jsonb` telemetry payloads, string-converted enums, `DeleteBehavior.Restrict` foreign keys, PostgreSQL `xmin` optimistic concurrency on `Licenses`, hard `CHECK` bounds (`0 <= ActiveSeatsCount <= MaxConcurrentSeats`), partial unique active-session indexing (`WHERE "Status" = 'Active'`), and an idempotent development `DatabaseSeeder`.

---

## 2. Architectural Decisions & Trade-offs Learned Today

| Decision / Pattern | Chosen Approach | Alternative Rejected | Key Trade-off / Rationale |
| :--- | :--- | :--- | :--- |
| **Rich Domain Model vs Anemic DTOs** | `private` constructors + `private set` + factory methods returning `Result<T>` | Public setters + throwing `Exception`s on validation | Prevents invalid in-memory state (`ActiveSeatsCount = -5`) and avoids expensive stack-unwinding exceptions for expected business rule rejections. |
| **Optimistic Concurrency** | PostgreSQL hidden system column `xmin` (`uint Version` + `.IsRowVersion()`) | Dedicated `byte[] RowVersion` column + manual triggers | Zero extra physical storage overhead; PostgreSQL updates `xmin` on every row write and EF Core automatically appends `WHERE xmin = @p` (`RETURNING xmin`). |
| **Active Lease Uniqueness** | Partial Unique Index `ux_sessions_active_device_license` (`WHERE "Status" = 'Active'`) | Full table `UNIQUE ("TenantId", "LicenseId", "DeviceId")` | Allows a device to open thousands of historical sessions over its lifetime while strictly forbidding >1 simultaneous `Active` session. |
| **Telemetry Timestamps** | Dual timestamps (`RecordedAtUtc` vs `IngestedAtUtc`) with `BaseEntity` bound to `IngestedAtUtc` | Trusting device clock alone | Field devices suffer clock skew and offline buffering; separating measurement time from server ingestion time protects audit/storage ordering. |
| **Enum Persistence** | `HasConversion<string>()` (`varchar(32)`) | Integer ordinal mapping (`0, 1, 2`) | Slightly wider column footprint in exchange for self-documenting SQL/Dapper queries, readable partial-index predicates (`'Active'`), and immunity to enum reordering bugs. |

---

## 3. Verification & Break-Test Results ("Kırma Testi")

### Positive Verification (Build / Functional / Infra)
```powershell
dotnet build SentinelLicense.sln --no-restore
dotnet ef migrations add InitialCreate --project src\Sentinel.Infrastructure --startup-project src\Sentinel.Api --output-dir Persistence\Migrations
dotnet ef database update --project src\Sentinel.Infrastructure --startup-project src\Sentinel.Api
dotnet run --project src\Sentinel.Api --no-build -- --seed
dotnet run --project src\Sentinel.Api --no-build -- --seed
docker exec -i sentinel-postgres psql -U sentinel -d sentinel_license
dotnet test SentinelLicense.sln
```
- **Observed Result**:
  - `dotnet build` succeeded with **`0 Warnings, 0 Errors`** across all 6 projects; `CleanArchitectureDependencyTests` verified `Sentinel.Domain` still has **0** external NuGet packages.
  - `DatabaseSeeder` Run #1 inserted Bootstrap System Tenant (`00000000-0000-7000-8000-000000000001`), Demo Tenant (`acme-robotics`), and Demo License (`SNTL-DEMO-2026-0001` with `RETURNING xmin`); Run #2 logged `Database seed is already up to date (idempotent no-op)`.
  - `psql \d+ "Licenses"` and `\d+ "LicenseSessions"` confirmed `ck_licenses_seats_bounds`, `ux_licenses_key`, `ix_licenses_tenant_status`, `ux_sessions_active_device_license WHERE "Status"::text = 'Active'::text`, `ix_sessions_sweeper_active_exp`, and live `xmin = 766`.

### Negative / Break-Test Execution ("Kırma Testi")
- **Failure Hypothesis Tested**:
  1. **Duplicate Unique Key (`23505`)**: Insert duplicate `Tenants.Slug` and duplicate `Licenses.LicenseKey`.
  2. **Raw SQL Quota Bypass (`23514`)**: Bypass C# domain guards with raw `UPDATE "Licenses" SET "ActiveSeatsCount" = 3` on a `MaxConcurrentSeats = 2` row.
  3. **Concurrent Admin Edit Lost-Update (`xmin`)**: Load identical `License` snapshot in two parallel `AppDbContext` instances (`Suspend()` vs `Revoke()`) and save sequentially.
```powershell
dotnet test tests\Sentinel.IntegrationTests\Sentinel.IntegrationTests.csproj --verbosity normal
```
- **Observed System Behavior**:
  - All 3 adversarial integration tests in `PostgresSchemaAndConcurrencyTests` passed green:
    - Duplicate `Slug` & `LicenseKey` rejected by PostgreSQL with `PostgresErrorCodes.UniqueViolation` (`23505` on `ux_tenants_slug` & `ux_licenses_key`).
    - Raw SQL seat overflow rejected by PostgreSQL with `PostgresErrorCodes.CheckViolation` (`23514` on `ck_licenses_seats_bounds`).
    - Stale second `SaveChangesAsync()` rejected with `DbUpdateConcurrencyException` via `xmin` mismatch.
- **Bugs Caught & Fixed During Verification**:
  - EF Core's scaffolded `20261202182630_InitialCreate.cs` triggered `IDE0161` and `CA1861` under `TreatWarningsAsErrors=true`; resolved cleanly without hand-editing generated code by scoping `generated_code = true` to `[src/Sentinel.Infrastructure/Persistence/Migrations/*.cs]` in `.editorconfig`.

---

## 4. Gaps / Carry-overs to Next Day

- [ ] None — clean handoff to **Day 04 — API Pipeline, Custom CQRS Dispatcher, Validation & Logging**.

---

## 5. Enterprise Interview Questions & My Summarized Answers

### Q1 (Q07): Why did we mark all constructors `private` and all properties `private set` across our 6 entities (using factory methods like `License.Create` / `LicenseSession.Acquire` returning `Result<T>` instead of `public set` + throwing `Exception`s), and why did `TelemetryEvent` pass `ingestedAtUtc` rather than `recordedAtUtc` to `BaseEntity`?
- **My Summarized Answer**: Nesnelerin dışarıdan kuralsız kurulmasını ve alanlarının rastgele değiştirilmesini engellemek için `private` kurucu ve `private set` kullandık; `Result<T>` ile de pahalı `Exception` fırlatmak yerine proje genelinde standart bir başarı/hata sonucu döndürüyoruz. `TelemetryEvent` içinde `ingestedAtUtc` kullanmamızın sebebi ise sahadaki cihazın saatinin yanlış olabilmesi veya internet kesintisiyle veriyi gecikmeli gönderebilmesidir; veritabanı kayıt zamanı olarak güvenilir sunucu saati esas alınır.
- **Principal Coach Notes / Key Keywords**: `Rich Domain Model encapsulation vs Anemic Domain Model`, `invariant protection at construction & state transitions`, `Result<T> railway control flow vs expensive Exception stack traces`, `untrusted/offline edge clock skew (recordedAtUtc) vs authoritative server time (ingestedAtUtc)`.

### Q2 (Q08): Explain how mapping `License.Version` (`uint`) with `.IsRowVersion()` uses PostgreSQL's hidden `xmin` system column to prevent the 'Lost Update' problem when two admins modify the same license concurrently (`DbUpdateConcurrencyException`), and why we ALSO added `ck_licenses_seats_bounds` (`CHECK`) in PostgreSQL even though `License.TryAcquireSeat()` already checks seat limits in C#.
- **My Summarized Answer**: `xmin` iyimser eşzamanlılık (versiyon kontrolü) sağlar: iki istek aynı satırı okuduğunda aynı `xmin` versiyonunu görür; ilk kayıt güncellendiğinde `xmin` değişir ve ikinci kayıt eski `xmin` ile güncelleme yapmaya çalıştığında `DbUpdateConcurrencyException` fırlatılarak ilk değişikliğin ezilmesi önlenir. PostgreSQL tarafındaki `CHECK` kısıtı ise C# kodunda eşzamanlı yarış veya ham SQL hatası olsa bile veritabanı seviyesinde koltuk sınırının fiziksel olarak aşılmasını engelleyen son güvenlik katmanıdır.
- **Principal Coach Notes / Key Keywords**: `Optimistic Concurrency Control (WHERE Id = @id AND xmin = @oldXmin) — version check rather than pessimistic lock`, `0 rows affected -> DbUpdateConcurrencyException`, `Defense-in-Depth: PostgreSQL CHECK constraint guarantees physical storage integrity`.

### Q3 (Q09): In `LicenseSessionConfiguration`, why would a standard `UNIQUE ("TenantId", "LicenseId", "DeviceId")` index break real-world device usage the second time a device reconnects, how does adding `.HasFilter("\"Status\" = 'Active'")` solve both correctness and sweeper index size, and why did we store enums via `HasConversion<string>()` instead of default integers?
- **My Summarized Answer**: Kapanmış (`Released`/`Expired`) eski oturumlar tabloda geçmiş verisi olarak kalmaya devam ettiği için, filtresiz bir `UNIQUE` indeks koyulsaydı aynı cihaz ertesi gün tekrar bağlanmak istediğinde eski kapalı kayıt yüzünden çakışma hatası alırdı. `WHERE "Status" = 'Active'` parsiyel indeksi yalnızca aktif satırları indeksleyerek hem cihazın yeniden bağlanmasına izin verir, hem aynı anda tek aktif oturumu zorlar, hem de indeks boyutunu küçültür. Enum'ları metin olarak saklamak ise tabloda okunabilirliği artırır ve sıra kayması hatalarını önler.
- **Principal Coach Notes / Key Keywords**: `Historical Released/Expired rows kept in table but excluded from Partial Unique Index`, `PostgreSQL Partial Index (smaller B-Tree RAM footprint + active-only constraint)`, `HasConversion<string>() prevents silent data corruption when enum members are reordered`.
