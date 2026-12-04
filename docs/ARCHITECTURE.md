# AwakenFit — Mimari

> Durum: Aşama 1 (temel altyapı). Her aşamada güncellenir; Aşama 14'te tamamlanır.

## 1. Genel bakış

```
┌───────────────┐   HTTPS (aynı origin)   ┌──────────────────────────────┐    ┌────────────┐
│ Tarayıcı (PWA)│ ──────────────────────▶ │ AwakenFit.Api (ASP.NET Core) │ ─▶ │ PostgreSQL │
└───────────────┘                         │  /api/*  + statik web (SPA)  │    └────────────┘
┌───────────────┐   WebView, server.url   │                              │
│ Android APK   │ ──────────────────────▶ │                              │
│ (Capacitor)   │                         └──────────────────────────────┘
└───────────────┘
```

* **Tek origin:** Üretimde API, derlenmiş web arayüzünü (`frontend/dist` → `wwwroot`) kendisi sunar. Android kabuğu
  (`CAP_SERVER_URL`) aynı siteyi yükler. Böylece web ve APK aynı arayüzü gösterir; web güncellemeleri APK'ya da
  kendiliğinden gelir ve HttpOnly refresh çerezi her iki ortamda da çalışır.
* **Sunucu otoritesi:** Oyun hesapları (XP, stat, savaş, ödül, market) sonraki aşamalarda yalnızca sunucuda yapılır;
  istemci sadece gösterir.

## 2. Backend katmanları

| Proje | Sorumluluk | Bağımlılık |
|---|---|---|
| `AwakenFit.Domain` | Varlıklar ve saf kurallar: sürüm politikası, özellik bayrağı değerlendirme, oturum (refresh token rotasyonu), denetim kaydı, bakım durumu. **Dış paket yok.** | — |
| `AwakenFit.Application` | Kullanım senaryoları/servisler, DTO'lar, arayüzler (`IAppDbContext`, `IAuthService`, `ICurrentUser`...), hassas veri temizleyici. | Domain, EF Core (soyutlama), MemoryCache |
| `AwakenFit.Infrastructure` | EF Core + Npgsql, ASP.NET Core Identity, JWT üretimi, Google token doğrulama, admin kullanıcı servisi, seed. | Application |
| `AwakenFit.Api` | Controller'lar, middleware (hata, bakım, güvenlik başlıkları), kimlik doğrulama, rate limiting, Swagger, Serilog, statik dosyalar. | Infrastructure |
| `AwakenFit.Tests` | xUnit: domain birim testleri + `WebApplicationFactory` ile uçtan uca API testleri (in-memory DB). | Api |

### İstek hattı (`Program.cs`)
`ForwardedHeaders → Serilog request log → SecurityHeaders → ExceptionHandling → Swagger → StaticFiles → CORS →
Authentication → RateLimiter → Maintenance → Authorization → Controllers → SPA fallback`

* **ExceptionHandlingMiddleware:** `AppException` türlerini sabit kodlu JSON'a (`{ code, message, traceId }`) çevirir.
  Beklenmeyen hatalar Serilog'a ve `ErrorLogs` tablosuna (O4) yazılır; istemciye ayrıntı sızdırılmaz.
* **MaintenanceMiddleware (O5):** Bakım açıkken Admin dışındaki `/api/*` çağrılarına `503 MAINTENANCE` (+ `Retry-After`).
  Sürüm, durum, auth, özellik bayrakları, hata raporu, Swagger ve statik dosyalar açık kalır.

## 3. Kimlik doğrulama (spec §2)

* ASP.NET Core Identity: şifre hash'i (PBKDF2), kilitleme (5 hatalı deneme → 15 dk), benzersiz e-posta, kullanıcı adı karakter kuralları.
* `EmailConfirmed` alanı ve `Auth:RequireConfirmedEmail` anahtarı hazır; e-posta altyapısı `IEmailSender` (şimdilik NoOp) üzerinden eklenecek.
* **Access token:** 15 dk, HMAC-SHA256 JWT. İddialar: `sub`, `unique_name`, `email`, rol(ler), `sid` (oturum), `mcp` (şifre değiştirme zorunlu).
* **Refresh token:** 256 bit rastgele, **sadece SHA-256 hash'i** veritabanında (`UserSessions`). Her kullanımda döner
  (rotation). Eski token tekrar gelirse çalıntı sayılır ve oturum iptal edilir.
  Tarayıcıda `af_refresh` adlı **HttpOnly, SameSite=Strict, Path=/api/auth** çerezinde taşınır; sayfa betikleri okuyamaz.
  Access token yalnızca bellekte (Zustand) tutulur.
* **Oturum iptali hemen etkili:** JWT doğrulamasında `sid` aktif mi diye bakılır (30 sn önbellek). Çıkış / "tüm cihazlardan çık" sonrası eski access token da reddedilir.
* **Rate limiting:** IP başına sabit pencere — auth 10/dk, refresh 30/dk, istemci hata raporu 20/dk (yapılandırılabilir).
* **Google girişi (G7):** `POST /api/auth/google` ID token'ı `Google.Apis.Auth` ile doğrular. `auth.google` bayrağı ve
  `Authentication:Google:ClientIds` ayarlanana kadar `404 FEATURE_DISABLED` döner. İstemci tarafı düğmesi Aşama 14'te tamamlanır.
* **Roller:** `User`, `Moderator`, `Admin`. Admin uçları taban sınıfta `Admin,Moderator`; yalnız-admin olanlar ek `[Authorize(Roles = Admin)]` taşır (birden fazla Authorize = VE).

## 4. Denetim kaydı (spec §10)

* `IAuditService.Record(action, entityType, entityId, old, new)` — eski/yeni değerler JSON. Değişiklikle **aynı SaveChanges** içinde yazılır (ya ikisi ya hiçbiri).
* **Silinemez:** `AppDbContext` değiştirme/silmeyi reddeder; ayrıca migration'daki PostgreSQL tetikleyicisi `UPDATE/DELETE/TRUNCATE`'i engeller.
* Kayıt altına alınanlar (Aşama 1): rol değişikliği, özellik bayrağı CRUD, sürüm güncellemesi, bakım modu, admin'in oturum kapatması.

## 5. Sürüm kontrolü ve otomatik güncelleme (spec §3)

```
Açılış ─▶ [Sistem sürümü kontrol ediliyor...] ─▶ GET /api/version (6 sn zaman aşımı)
   ├─ ulaşılamadı ─▶ çevrimdışı mod (daha önce bilinen ZORUNLU native güncelleme hariç)
   ├─ webVersion > istemci sürümü ─▶ [Sistem Güncellemesi Algılandı]
   │        ─▶ offline kuyruğu IndexedDB'ye kesin yazılır (ensurePersisted)
   │        ─▶ service worker kaydı silinir + Cache Storage temizlenir (IndexedDB'ye dokunulmaz)
   │        ─▶ sayfa / WebView yeniden yüklenir
   │        (aynı sürüm için ikinci kez denenmez → sonsuz döngü yok)
   └─ native (APK) ise: App.getInfo().version ile karşılaştır
            ├─ < minNativeVersion ─▶ zorunlu güncelleme ekranı, giriş yok
            └─ < latestNativeVersion ─▶ [Yeni Sistem Sürümü Mevcut] + changelog, "Daha sonra" mümkün
                    ─▶ izin yoksa "bilinmeyen kaynaklar" ayarına yönlendir
                    ─▶ indir (ilerleme) ─▶ SHA-256 doğrula ─▶ Android yükleyicisi ("Yükle"ye kullanıcı dokunur)
```

* Kontrol uygulama öne geldiğinde (30 dk geçtiyse), her 30 dakikada bir ve bağlantı geri geldiğinde tekrarlanır.
* Güncelleme sonrası ilk açılışta changelog "Yenilikler" penceresinde gösterilir.
* `index.html`, `sw.js` ve Workbox dosyaları `no-cache` ile sunulur; `/assets/*` değişmez (hash'li) ve 1 yıl önbelleklenir.
* Kurallar backend'de `Domain/Versioning/UpdatePolicy.cs`, frontend'de `src/update/versionPolicy.ts`; ikisi aynı test vakalarıyla test edilir.

### Neden sessiz APK kurulumu yok?
Android, Play Store/MDM dışındaki uygulamaların kullanıcı onayı olmadan APK kurmasına izin vermez. En yakın uygulanabilir çözüm:
uygulama içinden indirme + SHA-256 doğrulama + sistem yükleyicisini açmak. Kullanıcıya bu adım açıkça anlatılır.

## 6. Özellik bayrakları (O6)

`FeatureFlag.IsEnabledFor(context)`: kapalı → hayır; kullanıcı listesinde → evet; rol listesinde → evet; liste tanımlıysa ve
eşleşme yoksa → hayır; değilse kullanıcıya özel sabit kova (FNV-1a, 0–99) `< RolloutPercent`. Yüzde arttıkça daha önce açık
olan kullanıcı kapanmaz. API'de `[RequireFeature("key")]`, istemcide `useFeature('key')`.

## 7. Loglama ve hata takibi (O4)

* Serilog: konsol + günlük dönen JSON dosyaları (`logs/awakenfit-*.json`, 14 gün). İstek logunda yalnızca yol, sorgu dizesi yok.
* Hata kayıtları (backend + istemciden gelen) `SensitiveDataScrubber` ile temizlenir: Bearer/JWT, `password/token/secret` alanları, e-posta adresleri. Mesaj içeriği asla loglanmaz.

## 8. Frontend

```
src/
  app/          Router, BootGate (açılış sırası), AppLayout, yapılandırma
  features/     auth, sessions, admin, flags, home  (her biri kendi api + ekranları)
  system-ui/    A1 SystemWindow + bildirim kuyruğu
  update/       sürüm politikası, kontrol, web güncelleyici, native güncelleme penceresi, Yenilikler
  offline/      IndexedDB kuyruğu (G1 temeli)
  maintenance/  bakım ekranı ve durumu
  i18n/         tr.json (varsayılan), en.json
  lib/          API istemcisi (401 → tek seferlik refresh + yeniden deneme), hata raporlayıcı
android/        Capacitor Android projesi + ApkUpdaterPlugin.java
```

* Sunucu verisi TanStack Query, istemci durumu Zustand.
* Uygulama adı/kimliği/native sürüm **tek noktada**: `frontend/app.config.json` (Vite, Capacitor ve Gradle buradan okur).

## 9. Bağımlılıklar ve nedenleri

| Paket | Neden |
|---|---|
| Npgsql.EntityFrameworkCore.PostgreSQL | Şartnamedeki PostgreSQL + EF Core |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore | Şifre hash'i, kilitleme, roller (şartname) |
| Microsoft.AspNetCore.Authentication.JwtBearer, System.IdentityModel.Tokens.Jwt | JWT access token |
| Google.Apis.Auth | Google ID token imza/anahtar rotasyonu doğrulaması (G7); elle yazmak riskli |
| Serilog.AspNetCore | Yapılandırılmış log (O4) |
| Swashbuckle.AspNetCore | Swagger/OpenAPI (R2) |
| HealthChecks.EntityFrameworkCore | `/health` ile DB erişilebilirliği |
| react-router-dom | Sayfa yönlendirme |
| zustand, @tanstack/react-query | Şartnamedeki durum yönetimi |
| i18next, react-i18next | G4 çoklu dil |
| tailwindcss, @tailwindcss/vite | Şartnamedeki stil |
| vite-plugin-pwa (Workbox) | Service worker / PWA |
| idb | IndexedDB için ince, tipli sarmalayıcı (çevrimdışı kuyruk) |
| @capacitor/core, /app, /android, /cli | APK kabuğu, native sürüm okuma, öne gelme olayı |
| vitest, @testing-library/*, jsdom, fake-indexeddb | Frontend testleri |
| Microsoft.AspNetCore.Mvc.Testing, EF InMemory (test) | API entegrasyon testleri |
