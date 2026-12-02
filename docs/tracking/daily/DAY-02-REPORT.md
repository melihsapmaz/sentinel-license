# Day 02 Engineering Report — Clean Architecture Skeleton & Docker Infrastructure

| Field | Value |
| :--- | :--- |
| **Date** | `2026-12-02` |
| **Day Number** | `Day 02 / 30` (`Week 1`) |
| **Hours Spent** | `5.0 hrs` |
| **Milestone / Tag** | `—` *(Target: `v0.1.0` on Day 05)* |
| **Commit** | *Pending commit* — `chore: scaffold clean architecture solution and docker infrastructure` |

---

## 1. What Was Built

### Files Created / Modified
- `global.json` — Locked `.NET 10 SDK` (`10.0.100` baseline, `rollForward: latestFeature`).
- `Directory.Build.props` — Enforced `net10.0`, `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest-recommended`, and `AnalysisModeGlobalization=All`.
- `.editorconfig` — Enforced UTF-8, file-scoped namespaces, and elevated `CA1304`, `CA1307`, `CA1309`, `CA1310`, `CA1311`, and `CA2016` (`CancellationToken`) to build-breaking errors.
- `Directory.Packages.props` — Configured Central Package Management (`ManagePackageVersionsCentrally=true` + transitive pinning) with 100% OSI-approved open-source packages (`Microsoft.AspNetCore.OpenApi` `10.0.15`, `Microsoft.AspNetCore.Mvc.Testing` `10.0.15`, `xunit` `2.9.3`, `Shouldly` `4.3.0`, `NSubstitute` `5.3.0`).
- `SentinelLicense.sln` + 6 Clean Architecture & Test projects:
  - `src/Sentinel.Domain/Sentinel.Domain.csproj` & `DomainAssemblyMarker.cs` (zero external/project dependencies).
  - `src/Sentinel.Application/Sentinel.Application.csproj` & `ApplicationAssemblyMarker.cs` (references `Sentinel.Domain` only).
  - `src/Sentinel.Infrastructure/Sentinel.Infrastructure.csproj` & `InfrastructureAssemblyMarker.cs` (references `Sentinel.Application` only).
  - `src/Sentinel.Api/Sentinel.Api.csproj`, `Program.cs`, `Contracts/LiveHealthResponse.cs`, `appsettings*.json`, `Properties/launchSettings.json` (Composition Root + `/health/live`).
  - `tests/Sentinel.UnitTests/Architecture/CleanArchitectureDependencyTests.cs` (3 reflection-based inward dependency tests).
  - `tests/Sentinel.IntegrationTests/Smoke/ApiHostSmokeTests.cs` (in-memory `WebApplicationFactory<Program>` host smoke test).
- `docker-compose.yml` & `.env.example` — Provisioned `postgres:17-alpine` (`5432`), `redis:7-alpine` (`6379`, `--appendonly yes`), `rabbitmq:4.0-management-alpine` (`5672` & `15672`), and `datalust/seq:2024.3` (`5341:80`) with named volumes and deterministic healthchecks.

### Technical Summary
Constructed the compile-time Clean Architecture Modular Monolith skeleton on `.NET 10 LTS` with centralized MSBuild/NuGet governance, automated reflection boundary tests, and a single-command Docker infrastructure stack where all 4 stateful backing services reach `(healthy)` with verified browser UI access (`15672` RabbitMQ Management & `5341` Seq) and persistent named volumes.

---

## 2. Architectural Decisions & Trade-offs Learned Today

| Decision / Pattern | Chosen Approach | Alternative Rejected | Key Trade-off / Rationale |
| :--- | :--- | :--- | :--- |
| **Layer Enforcement** | 4 Separate Assemblies (`.csproj` DAG) + Reflection Unit Tests | Single Project with Folders (`Models/`, `Services/`, `Data/`) | Compiler prevents inner layers (`Domain`/`Application`) from referencing outer I/O layers (`Infrastructure`/`Api`); Reflection test additionally blocks external NuGet leaks into `Sentinel.Domain`. |
| **Package Governance** | Central Package Management (`Directory.Packages.props` + Transitive Pinning) | Per-`.csproj` Version Strings | Guarantees zero NuGet version skew across all 6+ projects and gives a single audit point for our zero-commercial-license policy. |
| **Globalization Safety** | `AnalysisModeGlobalization=All` + `CA1304/CA1311 = error` | Default Developer Discipline | Turns `tr-TR` vs `en-US` culture-dependent string bugs (`ToLower()`, `StartsWith()`) into immediate compile-time errors before code ever runs. |
| **Seq Container Port** | Host `5341 -> Container 80` + pure-`bash /dev/tcp` `/api` healthcheck | Host `5341 -> Container 5341` or `curl` healthcheck | Container port `80` serves both Seq Web UI and Serilog HTTP ingestion on `http://localhost:5341`, and `/dev/tcp` avoids missing `curl` binary failures inside minimal container images. |

- **Deep-Dive Notes**:
  - Reviewed how Clean Architecture + Modular Monolith compares to enterprise banking/microservice landscapes, why `Sentinel.Api` acts as the stateless Composition Root (Kestrel HTTP server), and why `RabbitMQ (15672)` and `Seq (5341)` serve as developer observability/debugging consoles rather than customer-facing UIs.

---

## 3. Verification & Break-Test Results ("Kırma Testi")

### Positive Verification (Build / Functional / Infra)
```powershell
dotnet restore SentinelLicense.sln
dotnet build SentinelLicense.sln --no-restore
dotnet test SentinelLicense.sln --no-build
docker compose up -d --wait
docker compose ps
Invoke-WebRequest -UseBasicParsing -Uri http://localhost:15672
Invoke-WebRequest -UseBasicParsing -Uri http://localhost:5341
```
- **Observed Result**:
  - `dotnet build` succeeded across all 6 projects with **`0 Warnings, 0 Errors`**.
  - `dotnet test` passed **`4/4` tests** (`3/3` `Sentinel.UnitTests` in `45 ms`, `1/1` `Sentinel.IntegrationTests` `WebApplicationFactory<Program>` `GET /health/live -> 200 OK` in `358 ms`).
  - `docker compose up -d --wait` brought `sentinel-postgres`, `sentinel-redis`, `sentinel-rabbitmq`, and `sentinel-seq` to **`(healthy)`**; both `http://localhost:15672` and `http://localhost:5341` returned `200 OK`.

### Negative / Break-Test Execution ("Kırma Testi")
- **Failure Hypothesis Tested**:
  1. **Break-Test A1 (`tr-TR` Culture Trap)**: Inject `input.ToLower()` into `Sentinel.Domain` to test whether globalization analyzers block compilation.
  2. **Break-Test A2 (Domain External NuGet Leak)**: Inject `<PackageReference Include="NSubstitute" />` into `Sentinel.Domain.csproj` to test whether `CleanArchitectureDependencyTests` catches third-party dependency pollution.
  3. **Break-Test B (Container Restart & Volume Persistence)**: Write probe records to PostgreSQL 17 and Redis 7, execute `docker compose restart postgres redis`, and verify zero data loss.
```powershell
dotnet build src\Sentinel.Domain\Sentinel.Domain.csproj --no-restore
dotnet test tests\Sentinel.UnitTests\Sentinel.UnitTests.csproj
docker compose restart postgres redis
```
- **Observed System Behavior**:
  - Break-Test A1 failed build as expected with `error CA1304` and `error CA1311`.
  - Break-Test A2 failed `Domain_Should_Have_Zero_Project_Or_External_Package_Dependencies` in `80 ms` (`ShouldAssertException: ["NSubstitute"] do not satisfy BCL-only condition`); reverted cleanly and re-verified `4/4` green.
  - Break-Test B preserved `persisted_ok` across container restarts in both PostgreSQL (`sentinel_postgres_data`) and Redis AOF (`sentinel_redis_data`); temporary probe records were dropped afterward.
- **Bugs Caught & Fixed During Verification**:
  - Caught `error CA1050` (*Declare types in namespaces*) on top-level `LiveHealthResponse` record in `Program.cs` during initial zero-warning build; extracted cleanly to `Sentinel.Api.Contracts.LiveHealthResponse`.

---

## 4. Gaps / Carry-overs to Next Day

- [ ] None — clean handoff to **Day 03 — Domain Entities, EF Core 10 & Migration Strategy**.

---

## 5. Enterprise Interview Questions & My Summarized Answers

### Q1 (Q04): Why did we split SentinelLicense into 4 separate compiled `.csproj` assemblies (`Domain`, `Application`, `Infrastructure`, `Api`) instead of folders inside a single project, why does `Application` define `interface` ports implemented by `Infrastructure` (Dependency Inversion), and why did we still need a Reflection unit test (`CleanArchitectureDependencyTests`) on top of MSBuild project references?
- **My Summarized Answer**: Clean Architecture ve Modüler Monolit yapısında katmanları ayırıp bağımlılıkları azaltmak için 4 ayrı projeye böldük; iç katman dış katmanı bilmediği için proje kapsamı büyüdükçe kod spagettiye dönmez. Ayrıca MSBuild döngüsel proje referanslarını engellese de `Domain` katmanına yanlışlıkla dış NuGet paketi eklenmesini engellemez; Reflection birim testi bu ihlali otomatik yakalar.
- **Principal Coach Notes / Key Keywords**: `Compile-time DAG enforcement vs folder convention`, `Dependency Inversion Principle (DIP)`, `Pure BCL Domain isolation`, `MSBuild blocks circular refs but cannot stop someone adding external NuGet packages to Domain without Reflection/Arch tests`.

### Q2 (Q05): In enterprise .NET repositories with 6+ projects, what real production bugs do `Directory.Packages.props` (`CentralPackageTransitivePinningEnabled`) and `Directory.Build.props` (`TreatWarningsAsErrors` + `CA1304/CA1311` globalization rules) prevent—especially when developing on a `tr-TR` locale machine and deploying to Linux (`en-US` / invariant) containers?
- **My Summarized Answer**: Paket versiyonlarını ve derleyici kurallarını her alt projede ayrı ayrı tanımlamak yerine en tepede tek merkezden yöneterek tüm projelerin aynı versiyon ve kuralları kullanmasını sağlar (versiyon çakışmalarını önler). `TreatWarningsAsErrors` ve `CA1304` kültür kuralları ise Türkçe Windows (`I -> ı`) ile Linux sunucular (`I -> i`) arasındaki dil/bölge farklarından doğacak hataları daha derleme aşamasında sıfırlayarak uygulamanın her sistemde tutarlı çalışmasını garanti eder.
- **Principal Coach Notes / Key Keywords**: `Diamond dependency / runtime MissingMethodException skew`, `single OSS license audit file`, `tr-TR dotless-ı ('I'.ToLower() -> 'ı') breaking headers/slugs across dev vs Linux prod`, `shift-left static analysis`.

### Q3 (Q06): In `docker-compose.yml`, why is container status `Up` (Running) NOT the same as `Healthy` for PostgreSQL, Redis, RabbitMQ, and Seq (what happens if an API runs migrations the millisecond a Postgres container starts before `pg_isready` passes?), and why did Redis require both `--appendonly yes` AND a Docker named volume to survive our container-restart break-test?
- **My Summarized Answer**: `Up` yalnızca işletim sisteminde konteyner sürecinin açıldığını gösterir; veritabanının gerçekten ayağa kalkıp sorgu kabul edebildiğini doğrulamaz. Veritabanı hazır olup veri kabul edebilir hale geçtiğinde `Healthy` olur; API sunucusu `Healthy` olmadan bağlanmaya çalışırsa DB hazır olmadığı için bağlantı hatası alır. Redis ise veriyi RAM'de tutar; `--appendonly yes` (AOF) ile varsayılan olarak her saniye (`everysec`) diske yazdırırız ve bu klasörü `Named Volume` ile ana bilgisayardaki kalıcı alana bağladığımız için konteyner yeniden başlasa veya silinse bile veri kaybı yaşanmaz.
- **Principal Coach Notes / Key Keywords**: `OS PID started vs TCP socket/engine ready to accept connections`, `docker compose --wait readiness gate`, `RAM volatility + Redis AOF (appendfsync everysec) disk flush + Docker ephemeral container FS vs persistent named volume mount`.
