Proje Özeti ve Sabit Teknoloji Yığını
Proje: SentinelLicense — Kurumsal Çok Kiracılı (Multi-Tenant) Gerçek Zamanlı Lisans, Eşzamanlı Kota ve Cihaz Telemetri Platformu.

Stack: .NET 10 LTS, ASP.NET Core Web API, PostgreSQL 17, EF Core 10 (yazma & migration), Dapper (raporlama & okuma), Redis 7 (cache, rate limit, SignalR backplane), RabbitMQ + MassTransit (Transactional Outbox & DLQ), SignalR, Serilog + Seq + OpenTelemetry, xUnit + Testcontainers + Shouldly, k6, Docker Compose, GitHub Actions, React/Next.js (Dashboard), C# Worker (100 Cihaz Simülatörü).

Günlük Tempo (5–6 Saat): 45 dk Tasarım → 3 saat Uygulama & İnceleme → 1 saat Doğrulama & Kırma Testi → 30 dk Rapor, Mülakat Pratiği ve Git Commit.

HAFTA 1: Mimari Temel, Docker Altyapısı ve Veri Katmanı (v0.1)
Gün 1 — Sistem Tasarımı, Alan Modeli ve Ortam Doğrulama
Hedef: Tek satır kod yazmadan mimari sınırları, veri modelini ve hata senaryolarını yazılı sözleşmeye bağlamak.

Teknik Çıktılar:

.NET 10 SDK, Docker, Docker Compose, Git sürüm kontrolleri ve GitHub public repo bağlantısı.

docs/SYSTEM_DESIGN.md: Sistem özeti, Mermaid mimari diyagramı, 6 tabloluk ER diyagramı (Tenants, Users, Licenses, Devices, LicenseSessions, TelemetryEvents), v1 API sözleşmesi, eşzamanlılık stratejisi ve arıza senaryoları (Failure Modes) tablosu.

docs/decisions/ADR-0001-architecture-and-stack.md: Modüler Monolit vs Mikroservis, Shared DB + TenantId vs DB-per-Tenant, EF Core + Dapper hibrit yaklaşımı ve UUIDv7 seçimi gerekçeleri.

Doğrulama & Kırma Testi: Mermaid diyagramlarının hatasız render edilmesi; API sözleşmesinde JWT vs X-Device-Api-Key ayrımı ve Idempotency-Key alanının kontrolü.

Çıktı: DAY-01-REPORT.md + docs: initial system design and ADR-0001.

Gün 2 — Clean Architecture İskeleti ve Docker Altyapısı
Hedef: Kurumsal standartta katman bağımlılıklarını kurmak ve tüm altyapı servislerini tek komutla ayağa kaldırmak.

Teknik Çıktılar:

Solution (SentinelLicense.sln) ve projeler: Sentinel.Domain, Sentinel.Application, Sentinel.Infrastructure, Sentinel.Api, Sentinel.UnitTests, Sentinel.IntegrationTests.

Directory.Build.props (Nullable, ImplicitUsings, Analyzers) ve Directory.Packages.props (Central Package Management).

docker-compose.yml: PostgreSQL 17, Redis 7, RabbitMQ (Management UI dahil) ve Seq (yapısal log arayüzü) servisleri; named volumes ve healthcheck tanımları.

Bağımlılık kuralı: Domain sıfır dış bağımlılık, Application yalnızca Domain'e, Infrastructure yalnızca Application'a, Api Composition Root olarak hepsine referans verir.

Doğrulama & Kırma Testi: docker compose up -d ile 4 konteynerin healthy durumuna geçmesi; RabbitMQ (15672) ve Seq (5341) arayüzlerine erişim; dotnet build sıfır uyarı.

Çıktı: DAY-02-REPORT.md.

Gün 3 — Domain Entity'leri, EF Core 10 ve Migration Stratejisi
Hedef: Veritabanı şemasını performans indeksleri ve eşzamanlılık belirteçleriyle (concurrency token) ayağa kaldırmak.

Teknik Çıktılar:

Domain: 6 entity (Tenant, User, License, Device, LicenseSession, TelemetryEvent), güçlü tipli Enum'lar, Guid.CreateVersion7() tabanlı BaseEntity, ITenantScoped arayüzü ve domain kuralları (ör. lisans kota kontrolü metotları).

Infrastructure: AppDbContext, her entity için ayrı IEntityTypeConfiguration<T> sınıfları, jsonb payload mapping, composite indeksler ((TenantId, Status), (Status, LeaseExpiresAtUtc), (TenantId, DeviceId, RecordedAtUtc DESC)), License tablosunda PostgreSQL xmin concurrency token.

İlk EF Core migration (InitialCreate) ve geliştirme ortamı için idempotent DatabaseSeeder.

Doğrulama & Kırma Testi: dotnet ef database update sonrası PostgreSQL'de \d+ "Licenses" ile indeks ve constraint'lerin doğrulanması; aynı Slug veya LicenseKey eklendiğinde unique constraint hatası alındığının teyidi.

Çıktı: DAY-03-REPORT.md.

Gün 4 — API Altyapısı, Özel CQRS Dispatcher, Doğrulama ve Loglama
Hedef: Her endpoint'in otomatik olarak doğrulandığı, loglandığı ve standart hata döndüğü kurumsal API boru hattını kurmak.

Teknik Çıktılar:

Lisanssız, hafif Custom CQRS Dispatcher (ICommand<T>, IQuery<T>, IRequestHandler, IRequestDispatcher) + Logging & Validation pipeline sarmalayıcıları.

FluentValidation entegrasyonu ve standart Result<T> / Error modeli.

Global IExceptionHandler: Domain hatalarını, validation hatalarını ve beklenmeyen istisnaları RFC 7807 ProblemDetails formatına (traceId dahil) çevirme.

Serilog (Console + Seq sink, Request Logging + CorrelationId enricher) ve Microsoft.AspNetCore.OpenApi + Scalar API dokümantasyonu.

Doğrulama & Kırma Testi: Kasıtlı olarak geçersiz payload ve unhandled exception üreten bir test endpoint'ine istek atıp 400/500 ProblemDetails yanıtını ve Seq üzerinde yapısal log kaydını doğrulama.

Çıktı: DAY-04-REPORT.md.

Gün 5 — İlk Dikey Dilim (Tenant & License Yönetimi) ve Hafta 1 Review
Hedef: API'den PostgreSQL'e kadar ilk gerçek iş akışını uçtan uca çalıştırmak.

Teknik Çıktılar:

POST /api/v1/tenants, GET /api/v1/tenants/{id}, POST /api/v1/licenses, GET /api/v1/licenses/{id} endpoint'leri (Minimal API veya Thin Controllers + DTO'lar).

Lisans anahtarı üretim servisi (SNTL-XXXX-XXXX-XXXX formatında kriptografik olarak güvenli).

requests.http dosyası (VS Code/Antigravity içinden tek tıkla API testi için).

Doğrulama & Kırma Testi: Scalar üzerinden uçtan uca Tenant → License oluşturma; negatif MaxConcurrentSeats veya geçmiş ExpiresAtUtc göndererek validation kurallarını kırma testi; haftalık mimari kod taraması.

Çıktı: DAY-05-REPORT.md, git tag v0.1.0.

HAFTA 2: Güvenlik, Multi-Tenancy, Eşzamanlı Kota Kilidi ve Dapper (v0.2)
Gün 6 — JWT Authentication, Refresh Token Rotation ve RBAC
Hedef: Kurumsal güvenlik standartlarında kullanıcı kimlik doğrulama ve rol bazlı yetkilendirme kurmak.

Teknik Çıktılar:

Parola hashleme (ASP.NET Core Identity PasswordHasher veya Argon2).

POST /api/v1/auth/register-tenant, POST /api/v1/auth/login, POST /api/v1/auth/refresh, POST /api/v1/auth/logout.

Kısa ömürlü JWT Access Token (15 dk; sub, tenant_id, role claim'leri) + veritabanında hash'li saklanan Refresh Token Rotation (eski refresh token tekrar kullanılırsa oturum iptali / reuse detection).

Policy tabanlı yetkilendirme (RequireSystemAdmin, RequireTenantAdmin, RequireOperator).

Doğrulama & Kırma Testi: Süresi dolmuş token testi, Operator rolüyle TenantAdmin endpoint'ine erişim denemesi (403 Forbidden), kullanılmış eski Refresh Token'ı tekrar göndererek iptal mekanizmasını kırma testi.

Çıktı: DAY-06-REPORT.md.

Gün 7 — Multi-Tenancy İzolasyonu (Global Query Filters)
Hedef: Bir müşterinin başka bir müşterinin verisini okumasını veya değiştirmesini altyapı seviyesinde imkansız hale getirmek.

Teknik Çıktılar:

ITenantContext (Scoped) ve JWT claim'lerinden TenantId çözen TenantResolutionMiddleware.

AppDbContext içinde tüm ITenantScoped entity'ler için EF Core Global Query Filter (e.TenantId == _tenantContext.TenantId).

SaveChangesAsync override: Yeni eklenen kayıtlara otomatik TenantId atama ve cross-tenant güncelleme/silme denemelerini engelleme.

Sadece SystemAdmin için kontrollü IgnoreQueryFilters() kullanımı.

Doğrulama & Kırma Testi: Tenant A ve Tenant B oluştur. Tenant A'nın JWT'si ile Tenant B'ye ait bir LicenseId sorgula ve güncellemeye çalış — sistem kesinlikle 404 Not Found dönmeli (veri sızıntısı sıfır).

Çıktı: DAY-07-REPORT.md + docs/decisions/ADR-0002-multi-tenancy-isolation.md.

Gün 8 — Cihaz Kimlik Doğrulama (Custom API Key Auth) ve Yaşam Döngüsü
Hedef: Kullanıcı (JWT) ve sahadaki cihaz (X-Device-Api-Key) güvenlik sınırlarını tamamen ayırmak.

Teknik Çıktılar:

POST /api/v1/devices (TenantAdmin cihaz kaydeder; ham API Key sadece yanıt anında bir kez gösterilir, DB'de SHA-256 hash saklanır).

POST /api/v1/devices/{id}/revoke ve API Key yenileme (rotate) endpoint'i.

ASP.NET Core AuthenticationHandler<DeviceApiKeyOptions>: X-Device-Api-Key başlığını doğrular, cihazın TenantId ve DeviceId bilgilerini ClaimsPrincipal ve ITenantContext'e yazar.

Doğrulama & Kırma Testi: Geçersiz API Key (401), Revoked edilmiş cihaz anahtarı (401/403), cihaz API Key'i ile Admin endpoint'ine girme denemesi (reddedilmeli).

Çıktı: DAY-08-REPORT.md.

Gün 9 — Lisans Kiralama (Lease), Heartbeat ve Eşzamanlı Kota Kilidi (Concurrency)
Hedef: Projenin kalbi olan eşzamanlı koltuk (seat) yönetimini yarış durumlarına (race condition) karşı kurşun geçirmez yapmak.

Teknik Çıktılar:

POST /api/v1/sessions/acquire (Cihaz lisans koltuğu kiralar; LeaseExpiresAtUtc = now + 90s).

POST /api/v1/sessions/{id}/heartbeat (Kiralama süresini uzatır, cihazın LastSeenAtUtc bilgisini günceller).

POST /api/v1/sessions/{id}/release (Koltuğu temiz şekilde iade eder).

Eşzamanlılık Koruması: PostgreSQL atomik koşullu güncelleme (UPDATE "Licenses" SET "ActiveSeatsCount" = "ActiveSeatsCount" + 1 WHERE "Id" = @id AND "ActiveSeatsCount" < "MaxConcurrentSeats") + xmin concurrency kontrolü + idempotent aynı cihazın aktif oturumunu yeniden kullanma mantığı.

Doğrulama & Kırma Testi: 2 koltuklu bir lisansa küçük bir paralel script ile aynı milisaniyede 10 farklı cihazdan acquire isteği at. Tam olarak 2 adet 200 OK ve 8 adet 409 Conflict (Quota Exceeded) döndüğünü, ActiveSeatsCount == 2 kaldığını doğrula.

Çıktı: DAY-09-REPORT.md + docs/decisions/ADR-0003-concurrency-seat-enforcement.md.

Gün 10 — Hibrit Veri Erişimi: Dapper ile Yüksek Performanslı Raporlama
Hedef: Yazma/iş mantığında EF Core kullanırken, karmaşık okuma ve analitik sorgularında Dapper ile ham SQL performansını göstermek.

Teknik Çıktılar:

IDbConnectionFactory (Npgsql bağlantısı).

Dapper Query Handler'ları:

GET /api/v1/reports/dashboard-summary (Toplam lisans, aktif koltuk, doluluk %, çevrimiçi/çevrimdışı cihaz sayıları — tek round-trip SQL).

GET /api/v1/reports/license-utilization (Tarih aralığına göre kullanım ve kota aşım sayıları).

GET /api/v1/reports/telemetry-stats (jsonb verisi üzerinde PostgreSQL agregasyonları).

Dapper sorgularında zorunlu WHERE "TenantId" = @TenantId güvenlik kuralı.

Doğrulama & Kırma Testi: Aynı rapor sorgusunun EF Core vs Dapper çalışma sürelerini ve üretilen SQL'leri kıyaslayıp rapora ekle; Tenant izolasyonunu Dapper endpoint'lerinde test et.

Çıktı: DAY-10-REPORT.md, git tag v0.2.0.

HAFTA 3: Dağıtık Sistemler, Redis, RabbitMQ, Outbox ve Arka Plan Servisleri (v0.3)
Gün 11 — Redis Cache-Aside ve Per-Tenant / Per-Device Rate Limiting
Hedef: Sık okunan lisans/cihaz doğrulamalarında veritabanı yükünü düşürmek ve API'yi aşırı trafikten korumak.

Teknik Çıktılar:

ICacheService (StackExchange.Redis): Cihaz API Key doğrulama sonucu ve Lisans metadata'sı için Cache-Aside pattern (kısa TTL + explicit invalidation: cihaz revoke veya lisans suspend edildiğinde ilgili cache key anında silinir).

ASP.NET Core Rate Limiting: Cihaz heartbeat/telemetry için Token Bucket, Auth endpoint'leri için sıkı Fixed Window politikası (429 Too Many Requests + Retry-After header).

Doğrulama & Kırma Testi: İlk istekte cache miss (DB sorgusu), ikinci istekte cache hit (redis-cli MONITOR ile doğrula); cihazı revoke ettikten 1 saniye sonra eski anahtarın cache'ten geçemediğini doğrula; rate limit aşımında 429 gör.

Çıktı: DAY-11-REPORT.md.

Gün 12 — RabbitMQ + MassTransit ve Transactional Outbox Pattern
Hedef: Veritabanı yazımı ile mesaj kuyruğuna olay fırlatma arasındaki "dual-write" tutarsızlığını kurumsal standartla çözmek.

Teknik Çıktılar:

MassTransit + RabbitMQ entegrasyonu ve MassTransit EF Core Transactional Outbox (AddEntityFrameworkOutbox + Outbox tabloları için yeni migration).

Integration Events: LicenseSessionAcquiredEvent, LicenseSessionReleasedEvent, LicenseQuotaExceededEvent, DeviceStatusChangedEvent.

Bu olayları dinleyen ilk Consumer'lar (Audit Log / Alarm işleyici).

Doğrulama & Kırma Testi: RabbitMQ konteynerini durdur (docker stop rabbitmq). Yeni bir lisans oturumu aç — API başarıyla 200 OK dönmeli ve mesaj PostgreSQL OutboxMessage tablosunda beklemeli. RabbitMQ'yu tekrar başlat — mesajın saniyeler içinde otomatik olarak RabbitMQ'ya aktığını ve tüketildiğini gör.

Çıktı: DAY-12-REPORT.md + docs/decisions/ADR-0004-transactional-outbox.md.

Gün 13 — Asenkron Telemetri Ingestion, Idempotency ve Dead-Letter Queue (DLQ)
Hedef: Sahadaki cihazlardan gelen yoğun telemetri akışını API'yi bloklamadan, veri kaybetmeden ve mükerrer kayıt üretmeden işlemek.

Teknik Çıktılar:

POST /api/v1/telemetry (tekil veya batch; 202 Accepted döner, komutu/olayı RabbitMQ kuyruğuna atar).

TelemetryIngestionConsumer: ClientEventId (Idempotency key) kontrolü ile aynı mesaj iki kez gelse bile PostgreSQL'e yalnızca bir kez yazar.

MassTransit Retry Policy (Exponential Backoff: 3 deneme) + başarısız mesajların _error (Dead-Letter Queue) kuyruğuna yönlendirilmesi.

Doğrulama & Kırma Testi: Aynı ClientEventId ile telemetriyi 3 kez arka arkaya gönder (DB'de tek kayıt olmalı); kasıtlı bozuk/hata fırlatan bir mesajla 3 retry sonrası RabbitMQ _error kuyruğuna düştüğünü arayüzden doğrula.

Çıktı: DAY-13-REPORT.md.

Gün 14 — Arka Plan Servisleri (BackgroundService): Süresi Dolan Oturum Temizleyici
Hedef: İnterneti kopan veya çöken cihazların lisans koltuklarını sonsuza kadar işgal etmesini önlemek.

Teknik Çıktılar:

StaleSessionSweeperService (BackgroundService + PeriodicTimer, her 15 saniyede bir çalışır).

Status == Active && LeaseExpiresAtUtc < UtcNow olan oturumları PostgreSQL FOR UPDATE SKIP LOCKED (birden fazla API instance'ı çalışsa bile çakışmasın diye) ile toplu bulur, Expired yapar, ActiveSeatsCount değerini atomik düşürür, cihazı Offline işaretler ve SessionExpiredEvent yayınlar.

Doğrulama & Kırma Testi: Bir cihazla oturum aç ama hiç heartbeat gönderme. 90 saniye bekle; worker'ın oturumu otomatik kapattığını, koltuğun serbest kaldığını ve yeni bir cihazın o koltuğu alabildiğini doğrula.

Çıktı: DAY-14-REPORT.md.

Gün 15 — Dayanıklılık (Resilience) ve Hafta 3 Kaos Testi
Hedef: Altyapı parçaları bozulduğunda sistemin çökmeden kontrollü davranmasını sağlamak.

Teknik Çıktılar:

Redis erişilemez olduğunda cache katmanının exception fırlatmak yerine log basıp PostgreSQL'e düşmesi (Graceful Degradation).

Global CancellationToken akışı ve Graceful Shutdown doğrulaması.

Haftalık kaos testi senaryoları raporu.

Doğrulama & Kırma Testi: Redis konteynerini kapat; API'nin yavaşlasa da hatasız yanıt vermeye devam ettiğini doğrula. Redis'i aç; sistemin kendi kendine toparlandığını gör.

Çıktı: DAY-15-REPORT.md, git tag v0.3.0.

HAFTA 4: Gerçek Zamanlı Akış (SignalR), C# Cihaz Simülatörü ve Canlı Dashboard (v0.4)
Gün 16 — SignalR Hub ve Redis Backplane
Hedef: Sunucuda olan her lisans ve cihaz olayını milisaniyeler içinde canlı panel ekranlarına itmek.

Teknik Çıktılar:

TelemetryHub (/hubs/telemetry): JWT doğrulaması (query string access_token desteğiyle), bağlantı anında kullanıcıyı yalnızca kendi tenant:{TenantId} grubuna alma.

AddStackExchangeRedis ile SignalR Redis Backplane yapılandırması (yatay ölçeklenmeye hazır).

MassTransit Consumer'larından IHubContext<TelemetryHub> üzerinden canlı bildirimler: OnSessionChanged, OnQuotaAlert, OnTelemetryReceived, OnDeviceStatusChanged.

Doğrulama & Kırma Testi: İki farklı Tenant kullanıcısıyla SignalR bağlantısı kur; Tenant A'da oluşan olayın yalnızca Tenant A istemcisine gittiğini, Tenant B'ye sızmadığını doğrula.

Çıktı: DAY-16-REPORT.md.

Gün 17 — C# Cihaz Simülatörü (Sentinel.Simulator)
Hedef: İK uzmanı veya teknik lider canlı linke girdiğinde sistemin boş durması yerine 50–100 cihazla canlı yaşayan bir ekosistem görmesini sağlamak.

Teknik Çıktılar:

src/Sentinel.Simulator (.NET 10 Console/Worker uygulaması): Komut satırı argümanlarıyla yapılandırılabilir (--devices 50 --seats 35 --crash-rate 0.05).

Her sanal cihaz kendi Task döngüsünde: API'ye kayıt/auth olur → Lease alır (kota doluysa 409'u loglar ve yeniden dener) → Her 15–30 saniyede Heartbeat atar → Gerçekçi CPU/Sıcaklık/Sensör telemetrisi gönderir → Rastgele %5 ihtimalle "fişi çekilmiş" gibi sessizce düşer (Sweeper'ı tetiklemek için).

Doğrulama & Kırma Testi: 50 sanal cihazı 5 dakika boyunca koştur; kota aşım alarmlarının, telemetri kayıtlarının ve düşen cihazların otomatik temizlendiğini Seq ve PostgreSQL'de doğrula.

Çıktı: DAY-17-REPORT.md.

Gün 18 — Canlı Admin Dashboard (Temel İskelet & Auth)
Hedef: Backend'in gücünü görsel olarak 10 saniyede anlatan temiz, modern bir kurumsal panel çıkarmak.

Teknik Çıktılar:

src/web (React + Vite veya Next.js + TypeScript + Tailwind CSS — Antigravity ile hızlı üretim).

Login sayfası (Demo için tek tıkla "Demo Tenant ile Giriş Yap" butonu dahil), JWT + otomatik Refresh Token interceptor.

Ana Özet Ekranı (Dapper /reports/dashboard-summary verisi): Aktif Koltuk / Toplam Kota ilerleme çubuğu, Online/Offline Cihaz kartları, Son 1 saatlik kota aşım uyarıları.

Doğrulama & Kırma Testi: Tarayıcıdan giriş yap, sayfayı yenile (token yenileme çalışsın), yeni lisans oluştur ve anında listede gör.

Çıktı: DAY-18-REPORT.md.

Gün 19 — Dashboard Canlı Telemetri Akışı ve Yönetim Aksiyonları
Hedef: SignalR üzerinden sayfa yenilemeden akan gerçek zamanlı operasyon ekranını tamamlamak.

Teknik Çıktılar:

SignalR client bağlantısı (otomatik reconnect + bağlantı durumu rozeti).

Canlı Cihaz Tablosu (Online yeşil / Offline gri anlık değişim) ve tek tıkla "Cihazı Devre Dışı Bırak (Revoke)" / "Lisansı Askıya Al" butonları.

Canlı Telemetri Akış Konsolu (son 50 olay anlık akar) ve basit bir doluluk zaman çizelgesi grafiği.

Doğrulama & Kırma Testi: Simülatör çalışırken Dashboard'dan bir cihazı Revoke et; cihazın bir sonraki heartbeat'te 401 alıp düştüğünü ve ekranda Revoked olarak güncellendiğini canlı izle.

Çıktı: DAY-19-REPORT.md.

Gün 20 — Uçtan Uca Canlı Sistem Entegrasyonu ve Hafta 4 Review
Hedef: Tüm bileşenlerin (API + Postgres + Redis + RabbitMQ + Worker + SignalR + Simülatör + Dashboard) tek docker compose up ile sorunsuz çalışması.

Teknik Çıktılar:

CORS ayarları, ortam değişkeni temizliği, arayüzdeki ufak bug'ların giderilmesi.

docker-compose.yml içine opsiyonel simulator profili eklenmesi (docker compose --profile demo up).

Doğrulama & Kırma Testi: 100 cihaz simülasyonu 15 dakika açıkken RAM/CPU kullanımını (docker stats) ölç, memory leak veya bağlantı sızıntısı olmadığını doğrula.

Çıktı: DAY-20-REPORT.md, git tag v0.4.0.

HAFTA 5: Kurumsal Kalite — Testcontainers, OpenTelemetry, k6 ve SQL Optimizasyonu (v0.5)
Gün 21 — Unit Testler (Domain ve Application Katmanı)
Hedef: İş kurallarını hızlı, bağımsız ve güvenilir birim testleriyle kilitlemek.

Teknik Çıktılar:

Sentinel.UnitTests (xUnit + NSubstitute + Shouldly):

Lisans kota hesaplama, süre dolumu ve durum geçişi testleri.

Tüm FluentValidation kurallarının pozitif/negatif testleri.

Refresh token rotation ve reuse detection birim testleri.

Doğrulama & Kırma Testi: dotnet test tüm birim testlerinin 2 saniyenin altında yeşil geçmesi; kasıtlı bir iş kuralını bozup testin yakaladığını doğrula.

Çıktı: DAY-21-REPORT.md.

Gün 22 — Entegrasyon Testleri (Testcontainers ile Gerçek Altyapı)
Hedef: Mock veritabanı (InMemory) yerine gerçek PostgreSQL, Redis ve RabbitMQ konteynerleriyle kurumsal seviye entegrasyon testleri yazmak.

Teknik Çıktılar:

Sentinel.IntegrationTests: CustomWebApplicationFactory + Testcontainers.PostgreSql, Testcontainers.Redis, Testcontainers.RabbitMq.

Kritik uçtan uca test senaryoları:

Multi-tenant izolasyon testi (Tenant A, Tenant B'nin verisini göremez).

Paralel Concurrency Testi: Task.WhenAll ile 2 koltuklu lisansa eşzamanlı 15 istek → tam 2 başarı, 13 409 Conflict.

Transactional Outbox + Telemetry Idempotency testi.

Stale Session Sweeper testi.

Doğrulama & Kırma Testi: dotnet test tek komutla Docker konteynerlerini ayağa kaldırıp tüm testleri geçip temizce kapatmalı.

Çıktı: DAY-22-REPORT.md + docs/decisions/ADR-0005-testcontainers-strategy.md.

Gün 23 — Gözlemlenebilirlik (OpenTelemetry) ve Health Checks
Hedef: Production'da bir istek yavaşladığında sorunun API'de mi, PostgreSQL'de mi, Redis'te mi olduğunu tek bakışta görebilmek.

Teknik Çıktılar:

OpenTelemetry Tracing & Metrics (AspNetCore, HttpClient, Npgsql, MassTransit enstrümantasyonu + özel iş metrikleri: sentinel.leases.acquired, sentinel.leases.rejected).

docker-compose.yml içine geliştirme için Jaeger veya Aspire Dashboard (OTLP alıcısı) eklenmesi.

Standart Health Check endpoint'leri: /health/live (uygulama ayakta mı) ve /health/ready (PostgreSQL, Redis, RabbitMQ bağlantıları sağlıklı mı — JSON detaylı çıktı).

Doğrulama & Kırma Testi: Bir telemetri isteğinin API → PostgreSQL → Outbox → RabbitMQ → Consumer → SignalR boyunca tek bir TraceId ile dağılmış izini (distributed trace) görsel olarak doğrula; Redis'i kapatıp /health/ready endpoint'inin 503 Unhealthy döndüğünü gör.

Çıktı: DAY-23-REPORT.md.

Gün 24 — k6 Yük Testi ve PostgreSQL EXPLAIN ANALYZE Optimizasyonu
Hedef: CV'ne ve README'ne yazabileceğin gerçek, ölçülebilir mühendislik metrikleri üretmek.

Teknik Çıktılar:

tests/load/k6-benchmark.js: 100–200 sanal kullanıcı (VU) ile karışık trafik (Heartbeat + Telemetry + Dashboard Raporu) senaryosu.

Önce (Baseline) Ölçümü: Cache kapalı veya eksik indeksle p50/p95/p99 gecikme ve RPS (istek/saniye) ölçümü; yavaş sorgular için PostgreSQL EXPLAIN (ANALYZE, BUFFERS) analizi.

Optimizasyon & Sonra Ölçümü: Eksik composite/covering indeksleri ve Redis cache optimizasyonunu devreye alıp aynı k6 testini tekrar koş.

docs/BENCHMARKS.md: Önce/Sonra karşılaştırma tablosu ve bulgular.

Doğrulama & Kırma Testi: Hata oranının (expected 409 hariç 5xx) %0 olduğunu ve p95 gecikmesindeki iyileşmeyi somut rakamlarla kaydet.

Çıktı: DAY-24-REPORT.md.

Gün 25 — Güvenlik Denetimi (OWASP API) ve Kod Kalitesi Temizliği
Hedef: Production yayını öncesi açık, secret sızıntısı ve kod borcu bırakmamak.

Teknik Çıktılar:

OWASP API Top 10 kontrolü: BOLA/IDOR, Mass Assignment (DTO'larda fazla alan kabul edilmemesi), Rate Limit, CORS kısıtlaması, JWT signing key uzunluğu, appsettings'te hardcoded secret olmaması (User Secrets / env vars).

TreatWarningsAsErrors kontrolü, gereksiz paket/kod temizliği, dotnet list package --vulnerable taraması.

Doğrulama & Kırma Testi: Güvenlik kontrol listesindeki her maddeyi tek tek deneyip rapora işaretleyerek kapat.

Çıktı: DAY-25-REPORT.md, git tag v0.5.0.

HAFTA 6: CI/CD, Canlı Yayın, Portfolyo Paketleme ve CV Dönüşümü (v1.0.0)
Gün 26 — Production Dockerization ve Reverse Proxy
Hedef: Güvenli, hafif ve production'a hazır konteyner imajları oluşturmak.

Teknik Çıktılar:

Sentinel.Api, Sentinel.Simulator ve web için optimize edilmiş Multi-Stage Dockerfile dosyaları (ASP.NET runtime chiseled/alpine imajı, non-root kullanıcı, konteyner healthcheck).

docker-compose.prod.yml: Caddy (otomatik Let's Encrypt HTTPS) veya Nginx reverse proxy arkasında API + Web + SignalR WebSocket yönlendirmesi; veritabanı ve RabbitMQ portlarının dış internete kapalı olması.

Doğrulama & Kırma Testi: Local'de docker-compose.prod.yml ile production build'i ayağa kaldır; yalnızca reverse proxy üzerinden erişildiğini, container boyutlarının küçük olduğunu doğrula.

Çıktı: DAY-26-REPORT.md.

Gün 27 — GitHub Actions CI/CD Boru Hattı
Hedef: Her kod değişikliğinde otomatik derleme, gerçek konteyner testi ve imaj yayını yapmak.

Teknik Çıktılar:

.github/workflows/ci.yml: PR ve main push'larında .NET 10 setup → restore → build → unit + Testcontainers integration testleri → frontend build.

.github/workflows/cd.yml: main veya tag sonrası Docker imajlarını GitHub Container Registry'ye (ghcr.io) basma ve sunucuya SSH/webhook ile deploy etme.

Doğrulama & Kırma Testi: Kasıtlı olarak tek bir testi kıran bir PR aç — CI pipeline'ının kırmızı yanıp merge'ü engellediğini gör; düzeltince yeşil geçtiğini doğrula.

Çıktı: DAY-27-REPORT.md.

Gün 28 — Canlı Bulut Yayını (Production Deployment)
Hedef: Herhangi bir İK uzmanının veya teknik müdürün tarayıcıdan tıklayıp canlı çalışan sistemi görebileceği HTTPS URL'yi yayına almak.

Teknik Çıktılar:

Düşük maliyetli bir VPS (Hetzner / DigitalOcean / Oracle Free Tier) veya bulut servisi üzerinde docker-compose.prod.yml kurulumu, domain/subdomain + HTTPS aktivasyonu.

Demo ortamı için hafif modda sürekli çalışan 10–15 sanal cihazlık simülatör (ekran her açıldığında canlı hareket olsun) + saatlik veya günlük otomatik veri temizleme politikası (disk dolmasın diye).

Doğrulama & Kırma Testi: Kendi telefonundan (farklı ağdan) canlı URL'ye gir: Demo girişi yap, canlı SignalR akışını gör, /scalar dokümantasyonunu ve /health/ready yanıtını doğrula.

Çıktı: DAY-28-REPORT.md.

Gün 29 — Amiral Gemisi README, Mimari Diyagramlar ve 2 Dakikalık İngilizce Demo Video
Hedef: GitHub reposuna giren bir Engineering Manager'ı ilk 60 saniyede ikna etmek.

Teknik Çıktılar:

Kök README.md: Canlı Demo linki, Demo hesap bilgileri, sistem mimarisi diyagramı, kullanılan kurumsal desenler (Clean Arch, Multi-Tenancy, Outbox, Concurrency, Dapper, Testcontainers), k6 Before/After benchmark tablosu, ADR linkleri ve tek komutla local kurulum rehberi.

2–3 dakikalık sesli İngilizce teknik demo videosu (ekran kaydı + net anlatım: mimari → canlı 50 cihaz simülasyonu & kota kilidi → SignalR akışı → OpenTelemetry trace → k6 metrikleri). YouTube/Loom'a yükle, README'ye göm.

Doğrulama & Kırma Testi: Repoyu gizli tarayıcı sekmesinde açıp bir yabancı gözüyle oku; tüm linkler, görseller ve demo URL'si kusursuz çalışıyor olmalı.

Çıktı: DAY-29-REPORT.md.

Gün 30 — CV & LinkedIn Yeniden Konumlandırma ve Final Mülakat Provası
Hedef: 6 haftalık mühendislik çıktısını doğrudan iş görüşmelerine çevirecek profil dönüşümünü tamamlamak.

Teknik Çıktılar:

melihsapmaz.github.io ve PDF CV güncellemesi:

Başlık: Software Engineer (.NET / Backend & Distributed Systems).

En üste SentinelLicense projesi (canlı URL, GitHub linki, k6 benchmark rakamları ve mimari anahtar kelimeler).

Sanlab deneyiminin yeniden yazımı: Gerçek zamanlı senkronizasyon, lisanslama ve LMS backend mimarisi öne çekilerek hikaye bütünlüğü sağlanır.

docs/tracking/INTERVIEW_BANK.md içindeki 90 mülakat sorusunun son tekrar taraması ve 6 haftalık final gelişim özeti (FINAL-RETROSPECTIVE.md).

Doğrulama & Kırma Testi: Kendi kendine 5 dakikalık İngilizce & Türkçe "Bana son geliştirdiğin sistemin mimarisini anlat" (System Design pitch) provasını yap.

Çıktı: DAY-30-REPORT.md, FINAL-RETROSPECTIVE.md, git tag v1.0.0.