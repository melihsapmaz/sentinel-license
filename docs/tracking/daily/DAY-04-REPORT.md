# Day 04 Engineering Report — API Pipeline, Custom CQRS Dispatcher, Validation & Logging

| Field | Value |
| :--- | :--- |
| **Date** | `2026-12-03` |
| **Day Number** | `Day 04 / 30` (`Week 1`) |
| **Hours Spent** | `5.0 hrs` |
| **Milestone / Tag** | `—` *(Target: `v0.1.0` on Day 05)* |
| **Commit** | *Pending commit* — `feat(api): add custom CQRS pipeline, RFC 7807 ProblemDetails, Serilog/Seq, and Scalar` |

---

## 1. What Was Built

### Files Created / Modified
- `Directory.Packages.props`, `Sentinel.Application.csproj`, `Sentinel.Api.csproj` — Pinned OSI-approved open-source packages: `FluentValidation` (`12.2.0`), `FluentValidation.DependencyInjectionExtensions` (`12.2.0`), `Microsoft.Extensions.DependencyInjection.Abstractions` (`10.0.15`), `Microsoft.Extensions.Logging.Abstractions` (`10.0.15`), `Serilog.AspNetCore` (`10.0.0`), `Serilog.Sinks.Seq` (`9.2.0`), and `Scalar.AspNetCore` (`3.4.1`).
- `src/Sentinel.Domain/Common/Error.cs` & `Result.cs` — Added `ValidationErrors` dictionary support and C# `static abstract` `IResultFactory<out TSelf>` interface for zero-reflection generic failure instantiation.
- `src/Sentinel.Application/Common/Messaging/` — `CqrsContracts.cs` (`IRequest<TResponse>`, `ICommand`, `ICommand<TResponse>`, `IQuery<TResponse>`, `IRequestHandler<TRequest, TResponse>`, `IPipelineBehavior<TRequest, TResponse>`, `IRequestDispatcher`) and `RequestDispatcher.cs` (`ConcurrentDictionary`-cached wrapper pipeline).
- `src/Sentinel.Application/Common/Behaviors/` — `LoggingPipelineBehavior.cs` (`Stopwatch.GetTimestamp()` + `[LoggerMessage]` source generator) and `ValidationPipelineBehavior.cs` (`FluentValidation` parallel execution & short-circuiting).
- `src/Sentinel.Application/DependencyInjection.cs` & `Features/Diagnostics/EchoDiagnosticsCommand.cs` — Automatic assembly handler/validator registration (`AddApplication`) and diagnostic vertical probe.
- `src/Sentinel.Api/Middleware/CorrelationIdMiddleware.cs` — `X-Correlation-Id` resolution (bounded to `<= 64` chars), response header echo, and Serilog `LogContext` enrichment (`CorrelationId` + `TraceId`).
- `src/Sentinel.Api/Infrastructure/GlobalExceptionHandler.cs` & `Extensions/ResultProblemDetailsExtensions.cs` — Unified RFC 7807 `ProblemDetails` mapping (`application/problem+json`) across both `Result<T>` outcomes and unhandled exceptions (`ValidationException`, `BadHttpRequestException`, `DbUpdateConcurrencyException -> 409`, unexpected `Exception -> 500` with zero stack-trace leakage).
- `src/Sentinel.Api/Endpoints/DiagnosticsEndpoints.cs`, `Program.cs`, `appsettings*.json` — Wired Serilog (`Console` + `Seq` at `http://localhost:5341`), OpenAPI + `Scalar` (`/scalar/v1`), and `Development`-only diagnostic endpoints.
- `tests/Sentinel.UnitTests/Application/CustomCqrsPipelineTests.cs` & `tests/Sentinel.IntegrationTests/Pipeline/ApiPipelineAndProblemDetailsTests.cs` — Unit and integration verification suites.

### Technical Summary
Built the complete cross-cutting HTTP & CQRS execution pipeline for **SentinelLicense** without commercial dependencies. Every incoming request now automatically acquires a `CorrelationId`/`TraceId`, logs structured execution telemetry to **Seq**, executes `FluentValidation` rules prior to entering business handlers, and emits deterministic **RFC 7807 `ProblemDetails`** responses on both expected domain/validation rejections and unexpected server exceptions.

---

## 2. Architectural Decisions & Trade-offs Learned Today

| Decision / Pattern | Chosen Approach | Alternative Rejected | Key Trade-off / Rationale |
| :--- | :--- | :--- | :--- |
| **CQRS Mediation** | Custom ~85-LOC `RequestDispatcher` + `ConcurrentDictionary` wrapper cache | Commercial `MediatR` (`v12.5+/v13+`) or manual handler injection per endpoint | Zero commercial licensing liability, transparent F11 step-through debugging, and centralized `Logging -> Validation -> Handler` pipeline enforcement. |
| **Generic Validation Failure** | C# `static abstract` `IResultFactory<TSelf>.CreateFailure(Error)` | Runtime `MethodInfo.MakeGenericMethod` reflection or throwing `ValidationException` | Zero reflection, zero exception stack-unwinding cost on routine `400 Bad Request` client input errors. |
| **Dual RFC 7807 Boundary** | `ResultProblemDetailsExtensions` (expected errors) + `GlobalExceptionHandler` (exceptions) | Exceptions for all control flow | Keeps expected business errors fast (`Result<T>`) while guaranteeing malformed JSON, `xmin` `DbUpdateConcurrencyException`, and crashes still return identical RFC 7807 JSON. |
| **Middleware Ordering** | `CorrelationIdMiddleware` → `UseSerilogRequestLogging` → `UseExceptionHandler` | `UseExceptionHandler` outside `CorrelationId` / `SerilogRequestLogging` | Ensures even `500` crashes carry `X-Correlation-Id` in the response header and emit correlated `StatusCode=500` request summaries in Seq. |

---

## 3. Verification & Break-Test Results ("Kırma Testi")

### Positive Verification (Build / Functional / Infra)
```powershell
dotnet restore SentinelLicense.sln
dotnet build SentinelLicense.sln --no-restore
dotnet test SentinelLicense.sln --no-build --verbosity normal
```
- **Observed Result**:
  - `dotnet build` succeeded across all 6 projects with **`0 Warnings, 0 Errors`**.
  - `dotnet test` passed **`16/16` tests** (`8/8` `Sentinel.UnitTests` + `8/8` `Sentinel.IntegrationTests`), verifying outer-to-inner pipeline order (`Outer:Before -> Inner:Before -> Handler -> Inner:After -> Outer:After`), `X-Correlation-Id` echo, and `200 OK` on `/openapi/v1.json` and `/scalar/v1`.

### Negative / Break-Test Execution ("Kırma Testi")
- **Failure Hypothesis Tested**:
  1. **Invalid Payload Short-Circuit (`400 Bad Request`)**: Send `POST /api/v1/diagnostics/echo` with `Message = ""` and `RepeatCount = 0`.
  2. **Unhandled Catastrophic Exception (`500 Internal Server Error` + Seq Ingestion)**: Send `POST /api/v1/diagnostics/throw` with `X-Correlation-Id: day04-kirma-500-seq-probe` and verify zero internal stack-trace leakage to HTTP caller while confirming full structured error ingestion in live **Seq (`http://localhost:5341`)**.
```powershell
dotnet test tests\Sentinel.IntegrationTests\Sentinel.IntegrationTests.csproj --filter ApiPipelineAndProblemDetailsTests
Invoke-RestMethod -Uri "http://localhost:5341/api/events?count=12"
```
- **Observed System Behavior**:
  - Invalid payload was short-circuited in `ValidationPipelineBehavior` before reaching the handler, returning `400 application/problem+json` with `errorCode: "validation.failed"`, `traceId`, and `errors.Message` + `errors.RepeatCount`.
  - Unhandled `InvalidOperationException` returned `500 application/problem+json` (`errorCode: "server.unexpected_error"`, `correlationId: "day04-kirma-500-seq-probe"`) with **zero** mention of `InvalidOperationException` or internal messages in the HTTP body; querying live Seq (`http://localhost:5341/api/events`) confirmed `[Error] CorrelationId=day04-kirma-500-seq-probe | StatusCode=500 | TraceId=3de97aa1c01cbc6dcde01b879492c43e` with full exception details stored in Seq.
- **Bugs Caught & Fixed During Verification**:
  - `CentralPackageTransitivePinningEnabled` (`NU1109`) caught version mismatch (`10.0.5` vs `10.0.15`) on `Microsoft.Extensions.*.Abstractions` during restore; aligned to `10.0.15`.
  - `.NET` analyzer `CA1711` flagged `RequestHandlerDelegate` naming suffix; renamed cleanly to `RequestHandlerContinuation<TResponse>`.
  - Adjusted middleware order so `UseSerilogRequestLogging()` wraps `UseExceptionHandler()`, ensuring `500` responses also emit HTTP request completion logs in Seq.

---

## 4. Gaps / Carry-overs to Next Day

- [ ] None — clean handoff to **Day 05 — First Vertical Slice (Tenant & License Management) & Week 1 Review (`v0.1.0`)**.

---

## 5. Enterprise Interview Questions & My Summarized Answers

### Q1 (Q10): Explain the exact execution order when a command passes through our `RequestDispatcher` (`LoggingPipelineBehavior` → `ValidationPipelineBehavior` → `RequestHandler`). What happens when `FluentValidation` catches an invalid payload, why is short-circuiting before the handler critical for PostgreSQL under load, and why did we build a custom dispatcher instead of installing MediatR v12.5+/v13+?
- **My Summarized Answer**: İstek sırasıyla `LoggingPipelineBehavior -> ValidationPipelineBehavior -> Handler` zincirinden geçer. `FluentValidation` geçersiz veriyi yakaladığında veritabanına hiç sokmadan kısa devre yapar; böylece gereksiz PostgreSQL sorguları ve bağlantı tüketimi önlenir. MediatR `v12.5+` itibarıyla ücretli lisansa geçtiği için eski sürüme hapsolmak yerine sıfır bağımlılıklı kendi `RequestDispatcher` yapımızı yazdık.
- **Principal Coach Notes / Key Keywords**: `Russian-doll / Decorator pipeline`, `Validation short-circuit prevents wasted DB connections & transactions under bad/malicious traffic`, `Zero commercial license liability + zero black-box overhead vs MediatR v12.5+`.

### Q2 (Q11): Why do we use `Result<T>` (`ResultProblemDetailsExtensions`) for expected business/validation failures AND `GlobalExceptionHandler` (`IExceptionHandler`) for unexpected exceptions, yet map BOTH to RFC 7807 `ProblemDetails`? And when a `500 Internal Server Error` occurs, why must the HTTP JSON hide `exception.Message` / stack traces while logging the full exception with `TraceId` to Seq?
- **My Summarized Answer**: Beklenen iş ve doğrulama kurallarında pahalı `Exception` fırlatmak yerine hızlı `Result<T>` kullanılır; beklenmeyen altyapı çökmelerini veya bağlantı kopmalarını yakalamak için ise `GlobalExceptionHandler` devreye girer ve istemci her iki durumda da tek tip RFC 7807 `ProblemDetails` alır. `500` hatalarında iç sistem bilgilerinin ve kod satırlarının dışarıya sızmaması için detaylar istemciden gizlenir, ancak hata ayıklama için `TraceId` ile Seq'e tam detay yazılır.
- **Principal Coach Notes / Key Keywords**: `Exceptions are expensive (stack trace unwinding) and reserved for truly exceptional faults`, `Uniform client contract (RFC 7807 application/problem+json)`, `OWASP information disclosure prevention + internal observability via TraceId/CorrelationId in Seq`.

### Q3 (Q12): In `Program.cs`, why did we place `CorrelationIdMiddleware` as the outermost middleware before `UseSerilogRequestLogging()` and `UseExceptionHandler()`, and how does `LogContext.PushProperty("CorrelationId", ...)` solve debugging when 100 devices send concurrent HTTP requests compared to traditional plain-text log files?
- **My Summarized Answer**: `CorrelationId` tüm iç katmanlardaki ve hata yakalayıcıdaki (`500` dahil) loglarda kullanıldığı için en dış katmanda üretilip mühürlenir. Aynı anda 100 cihaz istek attığında düz metin loglarda satırlar birbirine karışır ve ayıklamak çok zorlaşır; Seq üzerinde yapısal (JSON key-value) loglama ve görsel filtreleme sayesinde tek bir isteğin tüm adımları `CorrelationId` ile anında süzülür.
- **Principal Coach Notes / Key Keywords**: `Outermost placement guarantees even 500 crashes get stamped & echoed with X-Correlation-Id`, `AsyncLocal ambient context propagation without polluting method signatures`, `Indexed JSON key-value querying in Seq across interleaved concurrent threads`.
