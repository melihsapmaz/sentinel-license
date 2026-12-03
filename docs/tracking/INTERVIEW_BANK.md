# SentinelLicense — Enterprise .NET & Distributed Systems Interview Bank (90 Q&As)

> **Purpose**: Accumulate 3 production-grounded Senior/Staff .NET & Distributed Systems interview questions per working day (`30 Days × 3 = 90 Q&As`), anchored directly to architectural trade-offs built and verified in **SentinelLicense**.  
> **Completion**: `12 / 90 Questions Logged` | `12 / 90 Answered`

---

## Coverage Index by Week

| Week | Focus Domain | Target Questions | Logged | Answered |
| :---: | :--- | :---: | :---: | :---: |
| **Week 1** | Clean Architecture, Modular Monolith, UUIDv7, EF Core 10 Internals, CQRS Pipelines & RFC 7807 | Q01 – Q15 (Days 01–05) | `12 / 15` | `12 / 15` |
| **Week 2** | JWT & Refresh Rotation, Multi-Tenant Isolation, Custom Auth Handlers, SQL Concurrency & Dapper | Q16 – Q30 (Days 06–10) | `0 / 15` | `0 / 15` |
| **Week 3** | Redis Cache-Aside, Rate Limiting, RabbitMQ/MassTransit, Transactional Outbox, Idempotency & Background Workers | Q31 – Q45 (Days 11–15) | `0 / 15` | `0 / 15` |
| **Week 4** | SignalR Scale-Out (Redis Backplane), High-Concurrency `Task` Simulation, Real-Time Web UX & E2E Stability | Q46 – Q60 (Days 16–20) | `0 / 15` | `0 / 15` |
| **Week 5** | Unit Testing Boundaries, Testcontainers, OpenTelemetry Distributed Tracing, `k6` + `EXPLAIN ANALYZE` & OWASP API | Q61 – Q75 (Days 21–25) | `0 / 15` | `0 / 15` |
| **Week 6** | Chiseled Containers, Reverse Proxies, CI/CD Pipelines, Zero-Downtime Ops & System Design Defense | Q76 – Q90 (Days 26–30) | `0 / 15` | `0 / 15` |

---

## Week 1 — Architectural Foundation, Docker Infrastructure & Data Layer (Q01–Q15)

### Day 01 — System Design, Domain Model & Environment Verification (Q01–Q03)

- **Q01 (PostgreSQL Storage Internals & `UUIDv7` Primary Keys)**: In SentinelLicense, `TelemetryEvents` and `LicenseSessions` sustain continuous high-frequency `INSERT` traffic across tenants. Explain at the PostgreSQL storage-engine level (`shared_buffers`, B-Tree leaf page splits, fill factor, and `full_page_writes` WAL amplification) why `Guid.NewGuid()` (`UUIDv4`) degrades write throughput once indexes outgrow RAM, how `.NET 10` `Guid.CreateVersion7()` (`UUIDv7`) solves this without the IDOR/enumeration and pre-commit round-trip drawbacks of `BIGINT IDENTITY`, and what minor timestamp-leakage trade-off `UUIDv7` introduces.
  - **My Answer**: `UUIDv4` rastgele üretildiği için yeni kayıtlar B-Tree indeksinin ortalarına düşer, sayfa bölünmelerine (page split) ve alan israfına yol açar. `BIGINT` sıralıdır ama saldırganın sonraki kaydı tahmin etmesine (IDOR) izin verir. `UUIDv7` ilk bitlerinde zaman damgası tuttuğu için kayıtlar indeksin en sonuna sıralı eklenir; kalan rastgele bitler güvenliği sağlar ve dışarıya yalnızca kritik olmayan oluşturulma zamanı sızar.
- **Q02 (Modular Monolith ACID Seat Locking & Sweeper/Heartbeat Race)**: Walk through why keeping `Licenses` and `LicenseSessions` inside a Modular Monolith with a single PostgreSQL ACID boundary beats a Microservice Saga for concurrent seat enforcement (`MaxConcurrentSeats`), and explain the exact failure mode that occurs if a late `Heartbeat` (`t ≈ 90s`), `StaleSessionSweeperService`, and a delayed `/release` collide concurrently—how do our SQL predicates, partial unique index, and `CHECK` constraints make double-decrement or seat over-allocation impossible?
  - **My Answer**: Race condition anında fazladan koltuk tahsisini (oversubscription) önlemek için Modüler Monolit'te tek PostgreSQL satır kilidi ve atomik güncelleme kullanılır; kilitsiz ayrık servislerde iki istek aynı anda boş koltuk görüp kotayı aşardı. Sweeper ve geciken `Release`/`Heartbeat` yarışında ise `WHERE "Status" = 'Active'` kontrolü sayesinde işlem yalnızca oturum aktifse uygulanır, böylece koltuk sayacı asla iki kez düşürülmez.
- **Q03 (Shared-DB Multi-Tenancy, Bootstrap System Tenant & BOLA Masking)**: Why did we choose a Shared Database + non-nullable `TenantId` (backed by a Bootstrap System Tenant) over Database-per-Tenant for SentinelLicense's Npgsql + EF Core 10 + Dapper hybrid stack? Specifically, what breaks in connection pooling and SQL `UNIQUE` constraints if `TenantId` were nullable or split across per-tenant DBs, and why must cross-tenant resource lookups return `404 Not Found` instead of `403 Forbidden`?
  - **My Answer**: Nullable `TenantId` SQL'deki `NULL` davranışı yüzünden `UNIQUE` kısıtlarını deler; Bootstrap System Tenant ile tüm satırlar `NOT NULL TenantId` taşır ve tüm müşteriler tek bir Npgsql bağlantı havuzunu paylaşır. Başka tenant'a ait kayıtlarda `403` dönmek kaydın varlığını ifşa edeceği (existence oracle) için `404 Not Found` dönülür.

### Day 02 — Clean Architecture Skeleton & Docker Infrastructure (Q04–Q06)

- **Q04 (Clean Architecture Assembly DAG & Reflection Boundary Tests)**: Why did we split SentinelLicense into 4 separate compiled `.csproj` assemblies (`Domain`, `Application`, `Infrastructure`, `Api`) instead of folders inside a single project, why does `Application` define `interface` ports implemented by `Infrastructure` (Dependency Inversion), and why did we still need a Reflection unit test (`CleanArchitectureDependencyTests`) on top of MSBuild project references?
  - **My Answer**: Katmanları ayırıp bağımlılıkları azaltmak için 4 ayrı derlenen projeye böldük; iç katman üst katmanı bilmediği için proje büyüdükçe spagettiye dönmez. MSBuild döngüsel proje referanslarını engellese de `Domain` katmanına yanlışlıkla dış NuGet paketi eklenmesini durduramaz; Reflection testi bunu otomatik yakalar.
- **Q05 (Central Package Management & `tr-TR` Globalization Analyzers)**: In enterprise .NET repositories with 6+ projects, what real production bugs do `Directory.Packages.props` (`CentralPackageTransitivePinningEnabled`) and `Directory.Build.props` (`TreatWarningsAsErrors` + `CA1304/CA1311` globalization rules) prevent—especially when developing on a `tr-TR` locale machine and deploying to Linux (`en-US` / invariant) containers?
  - **My Answer**: Paket versiyonlarını ve derleyici kurallarını her projede tekrarlamak yerine en tepede tek merkezden yöneterek versiyon uyumsuzluklarını engeller. Sıfır uyarı ve kültür kuralları (`CA1304`) ise Türkçe Windows ile Linux konteynerler arasındaki büyük/küçük harf (`I/ı`) farklarından doğacak hataları derleme anında yakalayarak her ortamda sorunsuz çalışmayı sağlar.
- **Q06 (Container `Up` vs `Healthy` Readiness & Redis Persistence)**: In `docker-compose.yml`, why is container status `Up` (Running) NOT the same as `Healthy` for PostgreSQL, Redis, RabbitMQ, and Seq (what happens if an API runs migrations the millisecond a Postgres container starts before `pg_isready` passes?), and why did Redis require both `--appendonly yes` AND a Docker named volume to survive our container-restart break-test?
  - **My Answer**: `Up` yalnızca işletim sisteminin konteyner sürecini başlattığını gösterir; DB'nin veri kabul etmeye hazır olduğunu doğrulamaz. DB veri kabul edebilir duruma geçince `Healthy` olur; öncesinde bağlanmaya çalışan API bağlantı hatası alır. Redis veriyi RAM'de tuttuğu için `--appendonly yes` (AOF) ile her saniye diske yazdırılır ve `Named Volume` ile ana bilgisayardaki kalıcı disk alanına bağlandığından konteyner silinse bile veri korunur.

### Day 03 — Domain Entities, EF Core 10 & Migration Strategy (Q07–Q09)

- **Q07 (Rich Domain Encapsulation, `Result<T>` & Edge Clock Skew)**: Why did we mark all constructors `private` and all properties `private set` across our 6 entities (using factory methods like `License.Create` / `LicenseSession.Acquire` returning `Result<T>` instead of `public set` + throwing `Exception`s), and why did `TelemetryEvent` pass `ingestedAtUtc` rather than `recordedAtUtc` to `BaseEntity`?
  - **My Answer**: Dışarıdan kuralsız nesne kurulmasını ve alanların rastgele değiştirilmesini önlemek için `private` kurucu ve `private set` kullandık; `Result<T>` ise proje genelinde standart ve anlaşılır başarı/hata dönüşü sağlar. `ingestedAtUtc` seçilmesinin sebebi sahadaki cihazın saatinin kaymış olabilmesi veya çevrimdışı kalıp veriyi sonradan göndermesidir; kayıt zamanı olarak güvenilir sunucu saati kullanılır.
- **Q08 (PostgreSQL `xmin` Optimistic Concurrency & DB `CHECK` Safety Nets)**: Explain how mapping `License.Version` (`uint`) with `.IsRowVersion()` uses PostgreSQL's hidden `xmin` system column to prevent the 'Lost Update' problem when two admins modify the same license concurrently (`DbUpdateConcurrencyException`), and why we ALSO added `ck_licenses_seats_bounds` (`CHECK`) in PostgreSQL even though `License.TryAcquireSeat()` already checks seat limits in C#.
  - **My Answer**: `xmin` satır versiyonunu kontrol eder; ilk işlem kaydı güncellediğinde `xmin` değiştiği için aynı kaydı eski `xmin` ile güncellemeye çalışan ikinci işlem `DbUpdateConcurrencyException` alır ve veri ezilmez. PostgreSQL'deki `CHECK` kısıtı ise C# kodunda eşzamanlı istek yarışı veya ham SQL hatası yaşansa bile kota sınırının DB seviyesinde aşılmasını kesin olarak önler.
- **Q09 (Partial Unique Index `WHERE "Status" = 'Active'` & String Enums)**: In `LicenseSessionConfiguration`, why would a standard `UNIQUE ("TenantId", "LicenseId", "DeviceId")` index break real-world device usage the second time a device reconnects, how does adding `.HasFilter("\"Status\" = 'Active'")` solve both correctness and sweeper index size, and why did we store enums via `HasConversion<string>()` instead of default integers?
  - **My Answer**: Kapanmış eski oturumlar tabloda geçmiş kaydı olarak kaldığı için filtresiz `UNIQUE` indeks cihazın daha sonra tekrar oturum açmasını engellerdi. `Status = 'Active'` parsiyel indeksi yalnızca aktif satırları kapsayarak hem yeniden bağlanmaya izin verir hem de indeks boyutunu küçültür. Enum'ları metin olarak tutmak ise veritabanında okunabilirliği artırır.

### Day 04 — API Pipeline, Custom CQRS Dispatcher, Validation & Logging (Q10–Q12)

- **Q10 (Custom CQRS Pipeline & Validation Short-Circuiting)**: Explain the exact execution order when a command passes through our `RequestDispatcher` (`LoggingPipelineBehavior` → `ValidationPipelineBehavior` → `RequestHandler`). What happens when `FluentValidation` catches an invalid payload, why is short-circuiting before the handler critical for PostgreSQL under load, and why did we build a custom dispatcher instead of installing MediatR v12.5+/v13+?
  - **My Answer**: İstek `LoggingPipelineBehavior -> ValidationPipelineBehavior -> Handler` sırasıyla çalışır. `FluentValidation` geçersiz veriyi veritabanına hiç sokmadan kısa devre yaparak gereksiz DB sorgularını önler. MediatR `v12.5+` ücretli olduğu için eski sürüme bağlı kalmak yerine kendi hafif yönlendiricimizi yazdık.
- **Q11 (Dual Error Strategy — `Result<T>` vs `GlobalExceptionHandler` & RFC 7807 Security)**: Why do we use `Result<T>` (`ResultProblemDetailsExtensions`) for expected business/validation failures AND `GlobalExceptionHandler` (`IExceptionHandler`) for unexpected exceptions, yet map BOTH to RFC 7807 `ProblemDetails`? And when a `500 Internal Server Error` occurs, why must the HTTP JSON hide `exception.Message` / stack traces while logging the full exception with `TraceId` to Seq?
  - **My Answer**: Beklenen iş hatalarında pahalı `Exception` fırlatmak yerine `Result<T>` döneriz; beklenmeyen altyapı çökmeleri içinse `GlobalExceptionHandler` son kalkan olarak devreye girer ve ikisi de istemciye standart RFC 7807 `ProblemDetails` döner. `500` hatalarında iç sistem detaylarının kullanıcıya/saldırgana sızmaması için mesaj gizlenir, tam hata detayı `TraceId` ile Seq'e loglanır.
- **Q12 (Middleware Ordering, `CorrelationId` & Structured Logging in Seq)**: In `Program.cs`, why did we place `CorrelationIdMiddleware` as the outermost middleware before `UseSerilogRequestLogging()` and `UseExceptionHandler()`, and how does `LogContext.PushProperty("CorrelationId", ...)` solve debugging when 100 devices send concurrent HTTP requests compared to traditional plain-text log files?
  - **My Answer**: Tüm loglarda ve `500` hata kalkanında bu kimliğe ihtiyaç duyulduğu için `CorrelationId` en dış katmanda atanır. 100 cihaz aynı anda istek attığında düz metin loglarda satırlar birbirine karışır; Seq ise logları yapısal JSON alanları olarak indekslediği ve görsel filtreleme sunduğu için tek bir isteğin izi `CorrelationId` ile anında bulunur.

### Day 05 — First Vertical Slice & Week 1 Review (Q13–Q15)
*Pending Day 05 completion (`"Gün 5'i kapat"`).*

---

## Week 2 — Security, Multi-Tenancy, Concurrent Seat Lock & Dapper (Q16–Q30)

### Day 06 — JWT Authentication, Refresh Token Rotation & RBAC (Q16–Q18)
*Pending Day 06 completion (`"Gün 6'yı kapat"`).*

### Day 07 — Multi-Tenancy Isolation (Global Query Filters) (Q19–Q21)
*Pending Day 07 completion (`"Gün 7'yi kapat"`).*

### Day 08 — Device Authentication (Custom API Key Auth) & Lifecycle (Q22–Q24)
*Pending Day 08 completion (`"Gün 8'i kapat"`).*

### Day 09 — License Lease, Heartbeat & Concurrent Seat Lock (Q25–Q27)
*Pending Day 09 completion (`"Gün 9'u kapat"`).*

### Day 10 — Hybrid Data Access: High-Performance Reporting with Dapper (Q28–Q30)
*Pending Day 10 completion (`"Gün 10'u kapat"`).*

---

## Week 3 — Distributed Systems, Redis, RabbitMQ, Outbox & Background Services (Q31–Q45)

### Day 11 — Redis Cache-Aside & Per-Tenant / Per-Device Rate Limiting (Q31–Q33)
*Pending Day 11 completion (`"Gün 11'i kapat"`).*

### Day 12 — RabbitMQ + MassTransit & Transactional Outbox Pattern (Q34–Q36)
*Pending Day 12 completion (`"Gün 12'yi kapat"`).*

### Day 13 — Async Telemetry Ingestion, Idempotency & Dead-Letter Queue (Q37–Q39)
*Pending Day 13 completion (`"Gün 13'ü kapat"`).*

### Day 14 — Background Services: Stale Session Sweeper (Q40–Q42)
*Pending Day 14 completion (`"Gün 14'ü kapat"`).*

### Day 15 — Resilience, Graceful Degradation & Week 3 Chaos Testing (Q43–Q45)
*Pending Day 15 completion (`"Gün 15'i kapat"`).*

---

## Week 4 — Real-Time Streaming (SignalR), Device Simulator & Live Dashboard (Q46–Q60)

### Day 16 — SignalR Hub & Redis Backplane (Q46–Q48)
*Pending Day 16 completion (`"Gün 16'yı kapat"`).*

### Day 17 — C# Device Simulator (`Sentinel.Simulator`) (Q49–Q51)
*Pending Day 17 completion (`"Gün 17'yi kapat"`).*

### Day 18 — Live Admin Dashboard (Core Skeleton & Auth) (Q52–Q54)
*Pending Day 18 completion (`"Gün 18'i kapat"`).*

### Day 19 — Dashboard Live Telemetry Stream & Admin Actions (Q55–Q57)
*Pending Day 19 completion (`"Gün 19'u kapat"`).*

### Day 20 — End-to-End Live System Integration & Week 4 Review (Q58–Q60)
*Pending Day 20 completion (`"Gün 20'yi kapat"`).*

---

## Week 5 — Enterprise Quality: Testcontainers, OpenTelemetry, k6 & SQL Optimization (Q61–Q75)

### Day 21 — Unit Tests (Domain & Application Layers) (Q61–Q63)
*Pending Day 21 completion (`"Gün 21'i kapat"`).*

### Day 22 — Integration Tests with Real Infrastructure (Testcontainers) (Q64–Q66)
*Pending Day 22 completion (`"Gün 22'yi kapat"`).*

### Day 23 — Observability (OpenTelemetry) & Health Checks (Q67–Q69)
*Pending Day 23 completion (`"Gün 23'ü kapat"`).*

### Day 24 — k6 Load Testing & PostgreSQL `EXPLAIN ANALYZE` Optimization (Q70–Q72)
*Pending Day 24 completion (`"Gün 24'ü kapat"`).*

### Day 25 — Security Audit (OWASP API Top 10) & Code Quality Sweep (Q73–Q75)
*Pending Day 25 completion (`"Gün 25'i kapat"`).*

---

## Week 6 — CI/CD, Cloud Production Release, Portfolio Packaging & Career Launch (Q76–Q90)

### Day 26 — Production Dockerization & Reverse Proxy (Q76–Q78)
*Pending Day 26 completion (`"Gün 26'yı kapat"`).*

### Day 27 — GitHub Actions CI/CD Pipeline (Q79–Q81)
*Pending Day 27 completion (`"Gün 27'yi kapat"`).*

### Day 28 — Live Cloud Deployment (Production Release) (Q82–Q84)
*Pending Day 28 completion (`"Gün 28'i kapat"`).*

### Day 29 — Flagship README, Architecture Diagrams & English Demo Video (Q85–Q87)
*Pending Day 29 completion (`"Gün 29'u kapat"`).*

### Day 30 — CV & LinkedIn Repositioning & Final System Design Mock Defense (Q88–Q90)
*Pending Day 30 completion (`"Gün 30'u kapat"`).*
