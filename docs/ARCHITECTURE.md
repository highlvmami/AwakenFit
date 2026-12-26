# AwakenFit — Mimari

> Bütün modüllerin ayrıntılı mimarisi. Kısa özet ve mimari kararlar: [02_ARCHITECTURE.md](02_ARCHITECTURE.md).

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

* **Tek origin:** Üretimde API, derlenmiş web arayüzünü (`src/frontend/dist` → `wwwroot`) kendisi sunar. Android kabuğu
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
  features/     auth, sessions, admin, flags, home, training  (her biri kendi api + ekranları)
  system-ui/    A1 SystemWindow + bildirim kuyruğu
  update/       sürüm politikası, kontrol, web güncelleyici, native güncelleme penceresi, Yenilikler
  offline/      IndexedDB kuyruğu (G1 temeli)
  maintenance/  bakım ekranı ve durumu
  i18n/         tr.json (varsayılan), en.json
  lib/          API istemcisi (401 → tek seferlik refresh + yeniden deneme), hata raporlayıcı
android/        Capacitor Android projesi + ApkUpdaterPlugin.java
```

* Sunucu verisi TanStack Query, istemci durumu Zustand.
* Uygulama adı/kimliği/native sürüm **tek noktada**: `src/frontend/app.config.json` (Vite, Capacitor ve Gradle buradan okur).

## 9. Antrenman kaydı (Aşama 2)

### Veri modeli
* `Sport` (kayıt modu: `ExerciseSets` veya `Session`; mesafe/tempo/fotoğraf gereksinimi; stat ağırlıkları) ve `Exercise`
  (kaslar, ekipman, varsayılan dinlenme, TR/EN form ipuçları). Değer nesneleri ve listeler JSON kolon olarak saklanır.
* `Workout` → `WorkoutExercise` → `WorkoutSet`. Güncellemede alt kayıtlar tamamen değiştirilir (`ValueGeneratedNever`).
* `WorkoutTemplate`: `OwnerId = null` hazır program, dolu ise kullanıcı şablonu (en fazla 50).
* Silme yumuşaktır (`DeletedAt`); `RestoreWindowHours` içinde geri yüklenir (M6).
* Kurallar `WorkoutRules` (SystemSettings, 30 sn önbellek) ile doğrulanır; ihlal `DomainException(kod)` → HTTP 400 + i18n hata kodu.

### Çevrimdışı kayıt (G1)
```mermaid
sequenceDiagram
    participant UI as Logger
    participant Q as IndexedDB kuyruğu
    participant API as /api/workouts
    UI->>UI: clientId = UUID (taslak oluşurken)
    UI->>API: POST (fotoğraf varsa önce /api/photos)
    alt Ağ yok / 5xx
        UI->>Q: antrenman + fotoğraf (ArrayBuffer)
        Note over Q: 'online' olayında ve 2 dk'da bir boşaltılır
        Q->>API: POST aynı clientId ile
    end
    API-->>UI: 201 yeni · 200 zaten var (UserId, ClientId benzersiz)
```
* Katalog (sporlar, egzersizler, şablonlar, ayarlar) localStorage'da önbelleklenir, çevrimdışı da kayıt açılır.
* Taslak Zustand `persist` ile saklanır; uygulama kapanınca kaybolmaz (fotoğraf hariç).
* Dinlenme sayacı bitiş zamanını (`endsAt`) tutar; APK'da ekran kapalıyken `@capacitor/local-notifications` bildirir.

### Fotoğraf kanıtı (halı saha)
1. Tarayıcıda en uzun kenar 1920 px'e küçültülür (yükleme hızı).
2. Sunucu: boyut sınırı → orijinalin SHA-256'sı (birebir kopya → `PHOTO_DUPLICATE`, 409) → ImageSharp ile otomatik
   döndürme + yeniden kodlama, **EXIF/IPTC/XMP/ICC silinir** → 8×8 aHash.
3. Son 180 gündeki fotoğraflarla Hamming mesafesi ≤ eşik ise antrenman `PendingReview` olur ("similar-photo");
   eşikten uzun seans da "long-session" bayrağıyla incelemeye düşer.
4. Dosyalar `IFileStorage` (yerel klasör ya da `StoredFiles` tablosu, yol kaçışı korumalı) üzerinden yazılır, yalnızca yetkili
   `GET /api/photos/{id}` ile sahibine veya moderatöre sunulur.
5. Moderatör **İnceleme Kuyruğu**'nda fotoğrafları yan yana görür, onaylar/reddeder (denetim kaydına yazılır).

## 10. İlerleme sistemi (Aşama 3)

### Kayıt defteri

* Her antrenmanın ödülü `WorkoutReward` satırında dondurulur (XP, puan, stat ilerlemesi, rekorlar, çarpanlar).
* Yönetici düzeltmeleri `ProgressAdjustment` satırı olarak eklenir. Toplamlar bu satırlardan türetilir ve hız için
  `UserProgress` içinde önbelleğe alınır.
* Antrenman eklendiğinde, düzenlendiğinde, silindiğinde, geri yüklendiğinde veya incelemeden döndüğünde
  `RebuildAsync(userId, from)` o günün bir gün öncesinden itibaren ödülleri sırayla yeniden hesaplar. Günlük sınır,
  yorgunluk, rekor ve dinlenme bonusu hep tutarlı kalır.
* İncelemedeki, reddedilen ve sıfırlamadan önceki antrenmanlar `Counted = false` olarak saklanır, toplamlara girmez.

### Formüller

`AwakenFit.Domain/Progression` saf C#'tır: `Curves` (seviye ve stat maliyeti), `TrainingLoad` (puan ve kas yükü),
`FatigueModel`, `PersonalRecords`, `AntiCheat`, `RewardCalculator`, `DerivedStats`. Hepsi `GameBalance` ile
parametrelenir ve birim testleriyle korunur.

### Hesap güvenliği

* Şifre değiştirme diğer oturumları kapatır.
* Yönetici geçici şifre verdiğinde kullanıcının token'ına bir işaret eklenir. `PasswordChangeMiddleware`, şifre
  değiştirilene kadar diğer API çağrılarını `403 PASSWORD_CHANGE_REQUIRED` ile durdurur. Geçici şifre denetim kaydına yazılmaz.

### Profil fotoğrafı

ImageSharp ile 256 px JPEG'e yeniden kodlanır (EXIF silinir), `GET /api/users/{id}/avatar` ile sunulur.

## 11. Görevler ve motivasyon (Aşama 4)

### İçerik veri olarak

Görev, başarım, zincir, kombo, mesaj ve kilit tanımları `ContentDefinitions` tablosunda JSON olarak durur (`type`,
`key`, `spec`, `isActive`, `sortOrder`).

* **Doğrulama ve kayıt:** `ContentService.Validate` spec'i domain kaydına (`QuestSpec`, `AchievementSpec`…) çevirip
  doğrular. Normalleştirilmiş hâli kaydedilir.
* **Okuma ve tohum:** Okumalar 30 saniye önbelleklenir. Tohum (`MotivationSeed`) sadece eksik anahtarları ekler, yani
  yönetimde yapılan değişiklikleri ezmez.

### Motor

* **Ne zaman çalışır:** `IMotivationEngine.EvaluateAsync`, ilerleme kaydı yeniden hesaplanırken (`RebuildAsync`) ve gün
  ilk açıldığında çalışır.
* **Gün devri:** Gün devri tembel yapılır:
  * Biten dönemler kapatılır.
  * Dün değerlendirilir (zorluk ve ceza zindanı).
  * Atlanan günün görevleri geriye dönük oluşturulur.
  * Bugünün günlük, haftalık ve hedef görevleri üretilir.
* **Görevler:** `UserQuest` satırlarıdır, hedefleri oluşurken dondurulur.
* **Ödüller:** `RewardGrant` satırlarıdır, `(UserId, Kind, SourceId, Key)` üzerinde tekildir.
  * Görev ve kombo ödülleri geri alınabilir: antrenman silinirse geri gider.
  * Başarım, zincir, gizli görev, seri, giriş ödülü, hedef ve yönetici ödülleri kalıcıdır.
* **Toplamlar:** `WorkoutReward + ProgressAdjustment + RewardGrant` toplamından türetilir (altın ve elmas dahil).
* **Ölçüm:** `MetricEvaluator` saf bir fonksiyondur. `ActivityFact` listesi ve anlık durumdan (seri, seviye, görev sayısı)
  bir ölçütün değerini hesaplar.
* **Rastgelelik:** `SeededRandom` (SHA-256), aynı kullanıcı ve gün için hep aynı seçimi yapar. Görev seçimi, seri
  koruması ve günün mesajı buna dayanır.
* **Yerel gün:** Kullanıcının saat dilimine göre hesaplanır (`LocalTime`).

### API

* `GET /api/motivation/today`
* `POST /api/motivation/daily-bonus`, `POST /api/motivation/rest-day`, `PUT /api/motivation/sleep`
* `GET /api/motivation/achievements`, `GET /api/motivation/chains`
* `GET|POST|DELETE /api/motivation/goals`
* `GET /api/motivation/report?week=`, `GET /api/motivation/calendar?days=`

Yönetim:

* `/api/admin/content/{type}`
* `/api/admin/settings/motivation-balance`
* `/api/admin/users/{id}/motivation` (cezayı kaldır, görevleri yeniden çek, ödül gönder, zorluk)

Hepsi denetim kaydına yazılır.

Antrenman kaydının yanıtındaki `reward.earned` listesi, o kayıtla kazanılan görev, başarım ve kombo pencerelerini
istemcide sırayla gösterir.

## 12. Arayüz cilası (Aşama 5)

### Temalar ve erişilebilirlik (G4, M10)

* Tercihler `UserSettings.Ui` (JSON) alanında durur, böylece her cihazda aynı görünür. Kullanıcı bir şey seçmediyse
  yönetimdeki `ui-defaults` ayarı geçerlidir. Tarayıcı son seçimi `localStorage`'da tutar, ilk boyama sunucuyu beklemez.
* Tercihler `<html>` üzerinde `data-theme`, `data-text-size`, `data-palette`, `data-motion` olarak yazılır. Temalar
  Tailwind'in `--color-sky-*` ve `--color-cyan-*` değişkenlerini ve `--glow`, `--bg-base` değişkenlerini değiştirir.
  Bileşenlerde tema kodu yok, sabit renk yerine `var(--glow)` kullanılır.
* Renk körlüğü paleti yeşil/kırmızıyı maviye/turuncuya çevirir. Yazı boyutu kök `font-size` ile büyür.
  `data-motion="reduced"` animasyonları kapatır, `auto` işletim sisteminin ayarını izler.
* Modal pencereler odağı içeride tutar ve kapanınca eski yere döner. "İçeriğe geç" bağlantısı ve `main` odağı var.

### Ses ve müzik (G5)

Ses dosyası yok. Efektler ve arka plan müziği Web Audio ile üretilir (indirme yok, lisans derdi yok). Tarayıcı kuralı
gereği ses ilk dokunuşta açılır. Bildirimler türüne göre ses çalar (görev, rekor, seviye atlama, uyarı).

### İlk giriş (G6) ve boş durumlar (M2, M3, M9)

* `OnboardingCompletedAt` ve `HealthNoticeAcceptedAt` sunucuda tutulur. Yönetim tanıtımı kapatsa bile sağlık uyarısı
  onaylanmadan geçilmez. Yönetim bir kullanıcıya tanıtımı yeniden gösterebilir.
* Listelerde yükleniyor iskeleti ve eylem düğmeli boş durum bileşenleri ortak (`system-ui/states.tsx`).
* Aşağı çekip yenileme etkin sorguları yeniden çeker. Geçmişte sola kaydırma silmeyi açar, mevcut geri alma ile çalışır.

### API

* `GET /api/me/ui`, `PUT /api/me/ui/preferences`, `POST /api/me/ui/onboarding`, `POST /api/me/ui/health-notice`
* `GET /api/ui/defaults` (girişsiz, giriş ekranının teması ve sağlık metni)
* Yönetim: `GET|PUT /api/admin/settings/ui-defaults`, `POST /api/admin/users/{id}/reset-onboarding`

Bu aşamada yeni paket eklenmedi.

### Eşzamanlı ilk istekler

Yeni bir kullanıcının ilk ekranı ilerleme ve görev isteklerini aynı anda atar. İkisi de ilk kayıtları oluşturmaya
çalışırsa biri benzersizlik hatası alır. `RebuildAsync` bu durumda kendi kaydedilmemiş değişikliklerini bırakıp
kayıtlı durumdan bir kez daha hesaplar. Çağıranlar kendi değişikliklerini önceden kaydettiği için bu güvenlidir.

## 13. 3D karakter (Aşama 6)

### Görünüm verisi

* `UserCharacters` tablosu: kullanıcı başına bir satır. `Appearance` (vücut ölçüleri, renkler, slotlara göre parça
  anahtarları, dövme/yara ve aksesuar listeleri) ve `Looks` (kayıtlı görünümler, K5) JSON kolonlarıdır.
* Parçalar `ContentDefinitions` içinde `part` tipiyle durur. Spec alanları: slot, şekil (`shape`), sayısal parametreler,
  iki renk, kilit kuralı, varsayılan mı. Yeni bir saç ya da kıyafet eklemek için kod gerekmez, mevcut bir şekli farklı
  renk ve parametrelerle kullanmak yeter. Tamamen yeni bir geometri için `src/three/CharacterModel.tsx` içine o şeklin
  çizimi eklenir.
* Kaydederken sunucu her parçanın var olduğunu, slotunun doğru olduğunu ve kilidinin açık olduğunu kontrol eder.
  Zorunlu slotlar (göz, gövde, bacak, ayak gibi) boş bırakılamaz.

### Görünüş durumu

`CharacterVisuals.Compute` statlardan, yorgunluk modelinden, son antrenman bitişinden ve son rekordan
`CharacterVisualState` üretir (kas, parıltı, hız, göz, rütbe, aura rengi, ruh hali, ter). Eşikler `character-visuals`
sistem ayarındadır. İstemci bu değeri sadece çizer, kendisi hesaplamaz.

### Çizim

* three.js + React Three Fiber. Model dosyası yok, karakter basit geometrilerden (kutu, küre, kapsül, koni) kurulan bir
  iskelettir. Low-poly olduğu için indirme küçük ve her cihazda tutarlı.
* `CharacterScene` `React.lazy` ile ayrı bir parçaya bölünür. three.js sadece karakterin göründüğü sayfalarda iner.
* Kalite: `UiPreferences.Graphics` (`auto`, `low`, `high`). `auto` çekirdek sayısı, bellek ve dokunmatik küçük ekrana
  bakar. Hafif modda gölge, kenar yumuşatma ve parçacıklar kapanır, piksel oranı 1'e iner.
* Pozlar eklem açıları olarak tanımlıdır, ruh hali değişince model hedef poza yumuşakça geçer.
* Fotoğraf modu (K6) sahneyi istenen boyutta bir kez çizip PNG üretir. Görsel cihazda kalır, sunucuya yüklenmez.
  Web Share destekleniyorsa paylaşılır, değilse indirilir.
* Pencereler ölçek animasyonuyla açıldığı için tuval boyutu `offsetSize` ile ölçülür (ekrandaki dönüşüm değil, yerleşim
  boyutu).
* WebGL yoksa ya da sahne hata verirse yerine açıklama metni çıkar, sayfanın geri kalanı çalışır.

### API

* `GET|PUT /api/me/character`, `PUT /api/me/character/looks/{slot}`, `POST .../looks/{slot}/apply`,
  `DELETE .../looks/{slot}`
* `GET /api/characters/{userName}` (vitrin, C6). Profil herkese açıksa, sahibiyse ya da yöneticiyse görülür.
  Arkadaşlara açık profiller Aşama 9'da eklenecek.
* Yönetim: `GET|PUT /api/admin/settings/character-visuals`, `GET .../character-visuals/defaults`,
  `GET /api/admin/users/{id}/character`, `POST /api/admin/users/{id}/character/reset` (denetim kaydına yazılır)

## 14. Ekipman ve ekonomi (Aşama 7)

### Veri modeli

* Eşyalar, setler ve market teklifleri içerik tablosunda durur (`item`, `set`, `offer`); sunucu her kaydı
  `ItemSpec.Validate` vb. ile doğrular. Silah ve set görünüşleri `ItemOnly` karakter parçalarıdır: düzenleyicide
  seçilemez, sadece takılan eşyadan gelir.
* `InventoryItems`: kullanıcının eşyaları. Yığılabilen türler (tüketilebilir, malzeme, sandık) tek satırda adetle,
  ekipman ve yoldaşlar ayrı satırlarda (güçlendirme seviyesi, yoldaşın başladığı toplam XP).
* `UserLoadouts`: yuva → eşya kimliği eşlemeleri (ekipman ve kozmetik ayrı), seçili yoldaş, "ekipmanı göster".
* `ActiveEffects`: süreli etkiler (başlangıç, bitiş, tür, miktar).
* `WalletTransactions`: her harcama ve satış satırı (neden, referans, adet, gün). Cüzdan = ödüller + antrenman altını +
  bu satırlar; sonuç `UserProgress` içinde önbelleğe yazılır. Değişiklikler kullanıcı başına kilitle sıraya girer.
* `ItemDeliveries`: ödüldeki eşyaların bir kez teslim edildiğini tutar (ödül kimliği başına).

### Hesap

* `Gear.Compute` takılı eşyalardan stat, bonus ve set kademelerini toplar. İlerleme servisi bunları statlarda
  "Ekipman" ve "Yoldaş" kaynağı, türetilmiş değerlerde "equipment" parçası olarak gösterir.
* Etkiler yeniden hesaplamaya girer: XP iksiri `EffectMultiplier` ile, toparlanma tonu yorgunluk modelinde önceki
  yükleri azaltarak, seri kalkanı korunan günleri dinlenme günü gibi sayarak.
* Sandık açma ve güçlendirme rastgeleliği sunucuda üretilir; olasılıklar istemciye aynı formülle gösterilir.
* Market vitrini tarih tohumlu SHA-256 ile seçilir: aynı gün herkes aynı vitrini görür, sunucu yeniden başlasa da değişmez.

### Çizim

* Takılı eşyalar `LookOverride` (parça, renk) olarak karakter verisiyle birlikte gelir; istemci bunları görünümün
  üstüne uygular (`applyGear`). Kaydedilmiş görünüm değişmez. Düzenleyici yalnızca silah ve kolyeyi üste çizer.
* Silahlar sağ elde, kolye göğüste, yoldaş karakterin yanında; hepsi model dosyası olmadan temel şekillerden.
* Sandık açılışı CSS animasyonu, Web Audio sesi ve titreşimle yapılır; azaltılmış hareket seçiliyse animasyon atlanır.

### API

* `GET /api/me/inventory`, `POST .../equip`, `POST .../unequip`, `PUT .../companion`, `PUT .../show-gear`,
  `POST .../{id}/use|sell|open|enhance`, `POST .../preview` (K4), `GET /api/chests/{key}/odds`
* `GET /api/market`, `POST /api/market/{offerKey}/buy`
* Yönetim: `GET /api/admin/economy/dashboard`, `GET|PUT /api/admin/economy/balance`, `GET .../balance/defaults`,
  `GET|POST /api/admin/users/{id}/inventory`, `DELETE .../inventory/{itemId}`, `POST /api/admin/users/{id}/wallet`
  (hepsi denetim kaydına yazılır)

## 15. Savaş ve Solo Leveling sistemleri (Aşama 8)

### Veri modeli

* Canavar, kapı, boss, sınıf, yetenek, unvan ve olay tanımları içerik tablosunda (`monster`, `gate`, `boss`, `class`,
  `skill`, `title`, `event`). Kurallar ve sınavlar `CombatBalance` ayarında.
* `UserCombats`: rütbe, sınıf, öğrenilen ve takılı yetenekler, takılı unvan, açılan unvanlar, boss/sınav denemeleri.
* `Battles`: her savaş (kaynak, hedef, sonuç, tohum ve tekrar oynatma kaydı JSON olarak).
* `CodexEntries`: görülen canavarlar ve elde edilen eşyalar (eşyalar envantere girerken yazılır).
* `UserEvents`: kullanıcının günlük olayı (başlangıç, bitiş, durum, görüldü mü).

### Akış

* `CombatEngine.Run` saf bir fonksiyon: avcı, dalgalar, kurallar ve tohum alır, savaş kaydını döner. Sonuç sadece
  sunucuda hesaplanır; istemci kaydı adım adım oynatır (`buildFrames`).
* Ödüller (kapı, boss, sınav, kodeks, olay) yapışkan `RewardGrant` olarak yazılır, sonra ilerleme yeniden hesaplanır.
  Yeniden hesaplama bu ödülleri silmez.
* `CombatBonusService` rütbe, sınıf, pasif yetenek ve unvandan gelen stat ve bonusları toplar. İlerleme servisi bunları
  stat kırılımında "Sınıf" ve "Unvan" kaynağı olarak gösterir; olayların XP çarpanı da yeniden hesaplamaya girer.
* Savaşlar kullanıcı başına kilitle sıraya girer (aynı anda iki istek iki kez ödül veremez).
* Karakterin aura rengi `UserCombats` içindeki rütbeden gelir.
* Olaylar istek anında, tarih tohumuyla tembel olarak üretilir ve başlama saatinden önce istemciye gönderilmez.

### API

* `GET /api/combat/overview`, `POST /api/combat/gates/{key}/enter`, `POST .../boss/fight`, `POST .../exam`,
  `GET .../battles`, `GET .../battles/{id}`
* `GET .../classes`, `POST .../awaken`, `GET .../skills`, `POST .../skills/{key}/learn`, `PUT .../skills/equipped`,
  `GET .../titles`, `PUT .../title`, `GET .../codex`, `GET .../event`, `POST .../event/seen`
* Yönetim: `GET /api/admin/combat/dashboard`, `GET|PUT .../balance`, `GET .../balance/defaults`, `POST .../simulate`,
  `GET|PUT /api/admin/users/{id}/combat` (rütbe, sınıf, yetenek puanı düzeltme; denetim kaydına yazılır)

## 16. Sosyal, sohbet ve bildirimler (Aşama 9)

### Veri modeli

* `Friendships`: istek ve arkadaşlık tek satırda (`Pending` / `Accepted`). `UserLow`/`UserHigh` çifti tekil indeksli, yani
  iki kişi arasında tek kayıt olur. `UserBlocks`: engellemeler.
* `UserProfiles` ek alanları: davet kodu (8 karakter, karışmayan harfler), davet eden, davet ödülü zamanı, çevrimiçi
  görünürlüğü, son görülme ve akış paylaşım tercihleri (JSON).
* `Conversations`, `ConversationMembers` (son okuma zamanı), `ChatMessages` (şifreli metin, nonce, etiket, anahtar sürümü),
  `MessageReports`.
* `FeedEvents` (`UserId` + `RefKey` tekil, yayın idempotent), `FeedReactions`.
* `Notifications` (tekrar anahtarı, teslim zamanı, push durumu), `PushSubscriptions`.
* Ayarlar: `social`, `profanity`, `notifications` (hepsi yönetim panelinden düzenlenir).

### Şifreleme

* Mesajlar AES-256-GCM ile şifrelenir. Anahtar `Chat:Keys:{n}` değerinden HKDF ile türetilir, `Chat:ActiveKeyVersion`
  yeni mesajların anahtarını seçer. Anahtar sürümü ek doğrulama verisi olarak şifreye bağlanır, satırda saklanır.
  Anahtar değiştirmek eski mesajları bozmaz.
* Anahtar tanımlı değilse JWT anahtarından türetilen sürüm 0 kullanılır (geliştirme için). Üretimde `Chat__Keys__1`
  ayrı bir sır olarak verilir.
* Yöneticinin sohbet açması (`GET /api/admin/moderation/conversations/{id}?reason=`) gerekçe ister ve `moderation.chat-viewed`
  olarak denetim kaydına yazılır. Kullanıcının sohbet listesi yöneticiye sadece özet olarak gelir.
* Bildirim tablosuna mesaj metni yazılmaz, sadece "X sana mesaj gönderdi".

### Gerçek zamanlı

* Tek SignalR hub: `/hubs/app`. JWT sorgu dizesinden okunur, kullanıcı `sub` iddiasıyla eşlenir.
* Olaylar: `message`, `read`, `typing`, `presence`, `notification`, `friends`. İstemci hub'a sadece `SetTraining` ve
  `Typing` gönderir, veri değiştiren her şey REST'ten geçer.
* Çevrimiçi durumu bellekte tutulur (tek sunucu). Bağlantı kopunca son görülme yazılır. Antrenman kaydı ekranı açıkken
  durum "antrenmanda" olur.

### Bildirimler

* `NotificationService.NotifyAsync`: kullanıcı türü kapattıysa yazmaz, aynı tekrar anahtarı varsa yazmaz, sessiz
  saatlerdeyse teslim zamanını sabaha erteler (acil türler hariç). Kullanıcı o anda bağlıysa push gönderilmez.
* `NotificationWorker` (arka plan servisi): 5 dakikada bir zamanlanmış işler (davet ödülleri, seri uyarısı, akıllı
  hatırlatma, haftalık özet, yeni boss, ceza, olaylar, eski bildirim temizliği), 30 saniyede bir push kuyruğu.
  İşler kullanıcının yerel saatine göre çalışır ve 3 saatlik pencerede tekrar anahtarıyla bir kez gönderilir.
* Web Push kütüphanesiz yazıldı: RFC 8291 (aes128gcm) şifreleme ve RFC 8292 VAPID (ES256). VAPID anahtarı `Push:PublicKey`
  ve `Push:PrivateKey` ile verilir, yoksa ilk açılışta üretilip ayarlara yazılır.
* APK'da push servisi yok. Uygulama `GET /api/notifications/local-schedule` ile önümüzdeki hatırlatmaları alır ve
  cihazın yerel bildirimleriyle zamanlar; uygulama her öne geldiğinde liste yenilenir.
* Akıllı hatırlatma: son 30 gündeki antrenman başlangıç saatlerinin en sık olanı (en az 3 antrenman), bir saat önce.

### Akış

* İlerleme yeniden hesaplandığında son iki günün antrenmanları, rekorlar, seviye atlamaları ve başarımlar akışa
  yazılır; rütbe ve boss zaferleri savaş servisinden gelir. Silinen antrenmanın kaydı akıştan da kalkar.
* Paylaşım tercihleri okuma anında uygulanır, yani bir türü kapatmak eski kayıtları da gizler. Fotoğraf sadece hem
  tercih açıksa hem de o kayıt için paylaşıldıysa arkadaşlara görünür.

### Paylaşım kartı

* 1080×1920 kart tarayıcıda canvas ile çizilir (`shareCard.ts`), sunucuya gitmez. Paylaşım menüsü varsa dosya olarak
  paylaşılır, yoksa indirilir.

### API

* `/api/social`: `search`, `friends`, `friends/requests`, `friends/requests/{id}/accept`, `DELETE friends/{userId}`,
  `blocks/{userId}`, `users/{name}`, `users/{name}/compare`, `invite`, `privacy`; `GET /api/invites/{code}` (girişsiz)
* `/api/chat`: `info`, `conversations`, `conversations/{id}/messages`, `.../read`, `messages/{id}/report`
* `/api/feed`, `/api/feed/{id}/reaction`, `/api/feed/{id}/photo`
* `/api/notifications`, `.../unread`, `.../read`, `.../preferences`, `.../push`, `.../local-schedule`
* Yönetim: `/api/admin/moderation/*` (moderatör de görür), `/api/admin/social/*` (sadece yönetici)

## 16b. Rekabet (Aşama 10)

### Veri modeli

* `Guilds` (tekil `NormalizedName`), `GuildMembers` (anahtar `UserId`: bir kişi tek loncada), `GuildJoinRequests`,
  `GuildRaids` + `RaidContributions`, `WorldBosses` + `WorldBossContributions`, `PvpProfiles` + `PvpMatches`, `Challenges`,
  `WorkoutTags` (`WorkoutId` + `TaggedUserId` tekil), `Leagues` (okul/şehir) ve `UserAffiliations` (seçilen okul ve şehir,
  son lonca ayrılışı).
* `Conversations` iki alan aldı: `GuildId` ve `PinnedMessageId`. Lonca odası özel sohbetle aynı tablo ve aynı şifreleme;
  `ChatService.SendAsync` lonca odasında arkadaşlık şartı aramaz ve mesaj başına bildirim göndermez.
* `Workouts.TaggedFromWorkoutId`: etiketle eklenen maç kopyası. Kopya düzenlenemez.
* Ödüller yeni bir tablo istemedi: hepsi `RewardGrants` defterine yapışkan kayıt olarak yazılır
  (`guild-quest`, `raid`, `world-boss`, `pvp`, `challenge`, `partner`, `team`). Tekil indeks aynı ödülün iki kez
  yazılmasını engeller; yarışan iki istekten ikincisi sessizce geri çekilir.

### Puanların akışı

* `CompetitionTracker.RefreshAsync(userId)` antrenman kaydedilince, düzenlenince, silinince, geri alınınca ve yönetici
  inceleme kararından sonra çağrılır (`WorkoutService`, `ReviewService`, `TagService`). Lonca katkısını, haftalık lonca
  görevlerini, raid ve dünya bossu hasarını, meydan okuma skorlarını ve antrenman ortağı eşleşmelerini defterden yeniden
  hesaplar. Böylece silinen ya da reddedilen antrenman puanı da geri alır.
* `CompetitionTracker.RunDueAsync` bildirim işçisinde 5 dakikada bir çalışır: dünya bossunu duyurur, süresi biten raid,
  boss ve meydan okumaları kapatır ve ödüllerini dağıtır, eski etiketleri düşürür.
* PvP `CombatService` içinde (`CombatService.Pvp.cs`): Aşama 8'deki motor ve kahraman hesabı aynen kullanılır.
  Savunanın da savaşı izleyebilmesi için `GET /api/combat/battles/{id}` düello kaydını savunana da açar.

### Gerçek zamanlı

* Yeni olaylar: `guild` (üye ve sabitleme değişti), `raid` (can barı), `world-boss` (herkese yayın, `Clients.All`),
  `challenge` (skor). `IRealtime.ToAllAsync` eklendi.
* Bildirim türleri: `guild`, `world-boss`, `pvp`, `tag`, `partner` (ve var olan `raid`, `challenge`). Bir tür birden fazla
  metin taşıyabilir (`raid-won`, `raid-lost`, `challenge-won` ...): `INotifier.NotifyAsync(user, type, textKey, ...)`.
  Kullanıcı türü kapatınca varyantları da kapanır; yönetici her metni ayrı ayrı değiştirebilir.

### API

* `/api/guilds`: `mine`, `?q=`, `{id}`, `POST` (kur), `PUT {id}`, `DELETE {id}` (dağıt), `{id}/join`, `DELETE {id}/request`,
  `{id}/requests/{rid}/accept|decline`, `leave`, `DELETE {id}/members/{userId}`, `PUT {id}/members/{userId}/role`,
  `{id}/raids`, `{id}/chat` (GET/POST), `PUT {id}/chat/pin`
* `/api/leaderboards?category=&period=&scope=&leagueId=`, `/api/leaderboards/guilds`, `/api/leagues`, `PUT /api/leagues/mine`
* `/api/pvp`, `POST /api/pvp/duel`
* `/api/challenges`, `POST /api/challenges`, `{id}/accept`, `{id}/decline`
* `/api/world-boss`
* `/api/workouts/{id}/tags` (GET/POST), `/api/tags/incoming`, `/api/tags/{id}/accept|decline`
* Yönetim `/api/admin/competition`: `dashboard`, `settings`, `settings/defaults`, `leagues`, `world-bosses`,
  `world-bosses/{id}/cancel`, `pvp/{userId}` (yönetici); `guilds`, `PUT/DELETE guilds/{id}` (moderatör de)

## 16c. Gelişmiş antrenman (Aşama 11)

* `WorkoutExtras` (Application) antrenman kaydının etrafındaki üç adımı yapar: rota temizleme/analiz (`GpsRoutes`, saf Domain
  kodu), kamera sayılarının kontrolü ve hava sorgusu. `WorkoutService` sadece bu servisi çağırır.
* Tablolar: `WorkoutRoutes` (antrenman başına bir satır, noktalar JSON), `BodyMeasurements` (`UserId` + gün tekil),
  `ProgressPhotos` (dosya yolu, nonce, etiket, anahtar sürümü). `Workouts` yeni alanlar: `Weather` (JSON, konumsuz),
  `WeatherBonusKey`, `HasRoute`; `WorkoutExercises.CameraReps`.
* Ödül hesabı (`RewardCalculator`) iki yeni girdi aldı: hava bonusu ve kamerayla doğrulanmış hareketler. Bonus miktarları her
  yeniden hesaplamada güncel ayarlardan okunur; antrenmanda sadece hangi bonusa hak kazandığı saklanır.
* Hava: `OpenMeteoWeatherService` (5 sn zaman aşımı, hata olursa bonussuz devam). `Weather:Enabled=false` kapatır; testler
  sahte servis kullanır.
* İlerleme fotoğrafları: `AesGcmBlobCipher`, anahtarlar `Privacy:Keys:{n}` + `Privacy:ActiveKeyVersion` (yoksa geliştirme
  için JWT anahtarından türetilir). Fotoğraf kimliği ek doğrulama verisine bağlıdır, dosyalar birbirinin yerine konamaz.
* API: `GET /api/workouts/{id}/route`, `GET /api/training/advanced`, `POST /api/training/voice`, `/api/body/measurements`
  (`PUT/DELETE {yyyy-MM-dd}`), `/api/body/photos` (çok parçalı yükleme, `GET/DELETE {id}`); yönetim:
  `/api/admin/settings/advanced-training`, `GET /api/admin/reviews/{workoutId}/route`.

## 16d. Sezonlar, etkinlikler ve prestij (Aşama 12)

* Tablolar: `Seasons` (kademeler ve tekrar ödülü JSON), `SeasonEvents` (görevler JSON). `UserProgress` yeni alanlar:
  `PrestigeLevel`, `Prestiges` (JSON geçmiş).
* Prestij defteri bozmaz: `UserProgress.TotalXp` = defter toplamı − prestijlerde ayrılan XP. Seviye kullanan her yer bu
  sayede değişmeden mevcut döngünün seviyesini görür. Kalıcı XP bonusu ve etkinlik çarpanı ödül hesabında
  `EffectMultiplier`'a girer ve antrenmanın başladığı ana göre hesaplanır, yani yeniden hesaplamada da aynı çıkar.
* Sezon kartı alımları, etkinlik görevleri ve prestij ödülleri `RewardGrants` defterine yapışkan kayıt olarak yazılır
  (`season-pass`, `event-quest`, `prestige`); tekil indeks çift ödemeyi önler.
* `SeasonTracker.RefreshAsync` (antrenman değişince, `CompetitionTracker` üzerinden) tamamlanan etkinlik görevlerini öder;
  `RunDueAsync` (bildirim işçisi) başlayan sezon ve etkinlikleri herkese bir kez duyurur.
* Kilitler: parçalardaki `Prestige` ve `Event` kuralları ile `Prestige` unvanları artık gerçek verilerle çalışır.
* İlk açılış içeriği `SeasonSeed` ile kurulur (`Seed:Seasons=false` kapatır; testlerde kapalı).
* API: `GET /api/seasons`, `POST /api/seasons/{id}/claim`, `GET /api/seasons/events/{key}`, `.../leaderboard`,
  `GET/POST /api/seasons/prestige`; yönetim `/api/admin/seasons` (sezonlar, `events`, `settings`).

## 16e. Yönetim ve operasyon (Aşama 13)

* Tablolar: `Announcements`, `BulkGrants` (hedef kitle JSON), `AdminJobReceipts` (iş + kullanıcı anahtarlı),
  `UserSanctions`, `SupportTickets` ve `SupportMessages`.
* **Toplu işler**: duyurular ve toplu gönderimler `AdminJob` yaşam döngüsünü paylaşır (Scheduled → Running → Done /
  Cancelled). `AdminJobs.RunDueAsync` işçi döngüsünde (30 sn) ve "hemen gönder"de çalışır. Kullanıcılar
  `IUserDirectory.NextForJobAsync` ile makbuzu olmayanlardan sırayla, `BatchSize`'lık partilerle alınır; hedef kitle
  `AudienceResolver` ile partide bellekte uygulanır. Eşleşmeyenler de makbuz alır, böylece aynı kişiye tekrar bakılmaz.
  Toplu ödemede cüzdan, eşya, makbuz ve iş sayacı `EconomyService.GrantFromJobAsync` içinde kullanıcının cüzdan kilidi
  altında tek `SaveChanges` ile yazılır. Tek sunucuda `AdminJobGate` aynı anda tek geçişe izin verir; birden fazla sunucuda
  makbuzun birincil anahtarı çift ödemeyi engeller.
* **Yaptırımlar**: Identity kilidi (`LockoutEnd`, yasakta 9000 yılı) + `UserSanctions` kaydı + bütün oturumların
  kapatılması. `AuthService` kilitli hesapta yaptırımı bulur ve `ACCOUNT_SUSPENDED` / `ACCOUNT_BANNED` kodunu
  `details` (tür, gerekçe, bitiş) ile döner; `ApiError` bu yüzden isteğe bağlı `Details` alanı kazandı.
* **View-as (P2)**: `TokenService.CreateViewAsToken` hedef kullanıcının `sub`'ı, yalnız `User` rolü, admin'in `sid`'i ve
  `vas`/`vasn` claim'leriyle kısa ömürlü bir JWT üretir (refresh yok). `ViewAsMiddleware` bu claim'i görünce GET/HEAD
  dışını `VIEW_AS_READ_ONLY`, kapalı alanları (`/api/body/photos`, `/api/chat`, `/api/sessions`, `/api/admin`, `/hubs`)
  `VIEW_AS_PRIVATE` ile reddeder, her isteği admin kimliğiyle loglar ve `X-View-As` başlığı ekler. Admin çıkış yaparsa
  `sid` geçersizleştiği için anahtar da ölür.
* **Destek (P4)**: ekran görüntüsü `IImageProcessor` ile yeniden kodlanır ve F2 fotoğrafları gibi `IBlobCipher`
  (AES-GCM, bağlam `support-screenshot:{id}`) ile şifreli saklanır.
* **Bildirimler**: yeni türler `announcement` ve `support`; metin anahtarları `announcement`, `bulk-gift`, `support`,
  `support-status`. `INotifier.NotifyAsync` duyuruda push'u kapatmak için `push` parametresi aldı. Metin dosyalarındaki
  `_` ile başlayan gruplar (`_reactions`, `_ticketStatus`, `_currency`) etiket olarak okunur.
* **Yedekler (O3)**: `docker-compose` içindeki `backup` servisi `scripts/backup.sh --loop` ile günlük `pg_dump`
  (custom format) alır, okunabilirliğini `pg_restore --list` ile sınar ve 14 günden eskileri siler. Barındırılan
  veritabanları için `.github/workflows/db-backup.yml` aynı betiği çalıştırıp dökümü GPG (AES-256) ile şifreleyerek
  14 günlük artifact olarak saklar. API, `Backups:Directory` salt okunur bağlıysa dosyaları listeler
  (`GET /api/admin/backups`; 26 saatten eski son yedek "sağlıksız").
* API: kullanıcı `GET /api/announcements`, `POST /api/announcements/{id}/dismiss`, `/api/support/tickets`,
  `GET /api/view-as`; yönetim `/api/admin/stats`, `/api/admin/announcements`, `/api/admin/audience/preview`,
  `/api/admin/bulk-grants`, `/api/admin/users/{id}/sanctions`, `/api/admin/users/{id}/view-as`, `/api/admin/support`,
  `/api/admin/backups`, `/api/admin/settings/admin-ops`. Feature flag yönetimi (O6) Aşama 1'den beri
  `/api/admin/feature-flags`'te.

## 16f. Hesap, gizlilik, demo ve performans (Aşama 14)

* **G7**: `ApplicationUser` yeni alanlar `NeedsUserName`, `IsDemo`. `UserDto` artık `HasPassword`, `GoogleLinked`,
  `NeedsUserName`, `DeletionScheduledFor`, `IsDemo` taşır. `AccountLinkService` bağlama/kaldırma, ilk şifre ve tek seferlik
  kullanıcı adı seçimini yapar. Testlerde `FakeGoogleValidator` `google|sub|email|1` biçimindeki anahtarları kabul eder.
* **G8**: `AccountDeletions` tablosu. Dışa aktarma ve silme EF modelini dolaşır (`UserRows`): `UserId`, `OwnerId`,
  `SenderId`, `RequesterId`… adlı Guid kolonu olan her tablo kişinin kabul edilir. Böylece sonraki aşamalarda eklenen
  tablolar kod değişmeden kapsanır. Dışa aktarmada `byte[]`, `*Hash`, `*Path` ve push anahtarları bir
  `JsonTypeInfo` düzenleyicisiyle çıkarılır. Silme `AccountPurger` ile yapılır (lonca devri, dosyalar, satırlar, Identity
  kullanıcısı, oturum önbelleği). `AccountDeletionJobs.RunDueAsync` bildirim işçisinin 5 dakikalık döngüsünde çalışır.
* **R1**: `DemoService` (Api katmanı) hesabı ve üç arkadaşı oluşturur, antrenmanları doğrudan `Workout.Create` ile yazar
  (7 günlük geriye tarihleme sınırı demo için genişletilir) ve `RebuildAsync` ile ödüllere çevirir. Stat, ekipman, sınıf,
  savaş ve lonca adımları gerçek servislerle, demo kullanıcısı adına çalışır: ayrı bir kapsamda, akışı bastırılmış
  `ExecutionContext` içinde sahte bir `HttpContext` kurulur, böylece çağıran isteğe dokunulmaz. Başarısız bir adım
  loglanıp atlanır. Giriş `POST /api/auth/demo` (`auth.demo` bayrağı ya da `Demo:Enabled`), sıfırlama
  `--reset-demo` komut satırı argümanı ya da `POST /api/admin/demo/reset`.
* **Performans**: JSON ve statik dosyalar için Brotli/gzip yanıt sıkıştırma (`/api/auth` yanıtları BREACH'e karşı
  sıkıştırılmaz). `/assets` dosyaları zaten bir yıl `immutable` önbelleklenir.
* API: `POST/DELETE /api/me/google`, `POST /api/me/password/set`, `PUT /api/me/username`, `GET /api/me/export`,
  `GET/POST/DELETE /api/me/deletion`, `GET/POST /api/auth/demo`; yönetim `/api/admin/deletions`, `/api/admin/demo`.

## 16g. Arayüz ve Android widget'ı (Aşama 10-14)

* Web: `features/competition` (lonca, sıralama ve ligler, PvP, meydan okuma, etiketleme, dünya bossu), `features/advanced`
  (GPS kaydı, hava bonusu, sesli komut, kamerayla tekrar sayma, vücut ölçüleri ve ilerleme fotoğrafları), `features/seasons`
  (sezon kartı, etkinlikler, prestij), `features/ops` (duyuru banner'ları, destek, Google, veri indirme, hesap silme,
  view-as şeridi, demo düğmesi). Yönetim: `AdminStages` (Aşama 10-12) ve `AdminOps` (Aşama 13-14). Her ayar nesnesi ortak
  `SettingsEditor` ile düzenlenir.
* Kamerayla sayma cihazda yapılır: kareler 64×48'e küçültülür, kareler arası fark bir hareket sinyaline dönüşür ve
  `countReps` histerezisli eşiklerle tekrarı sayar. Görüntü cihazdan çıkmaz.
* View-as sekmesi salt okunur anahtarı URL parçasında (`#view-as=`) alır ve sekmeye özel `sessionStorage`'da tutar.
  O sekmede refresh çerezi hiç kullanılmaz.
* **M4 widget'ı** (Kotlin, AGP 9'un yerleşik Kotlin desteği): `AwakenWidgetProvider` son kaydedilen seri, seviye ve günlük
  görev sayılarını çizer, dokununca uygulamayı açar. Uygulama değerleri ve kullanıcının dilindeki etiketleri
  `AwakenWidget.update()` Capacitor eklentisiyle (`useWidgetSync`) değiştikçe gönderir.

## 17. Yayın (Render)

* `render.yaml` blueprint: Docker web servisi (`awakenfit`, Frankfurt) + PostgreSQL 16 (`awakenfit-db`).
* `DATABASE_URL` (`postgres://` URL) `fromDatabase` ile verilir; `Jwt__SigningKey` ve `Seed__AdminPassword` Render tarafından üretilir.
* `main`'e her push otomatik yayın; sağlık kontrolü `/api/version`.
* APK, `app.config.json` → `serverUrl` adresini yükler; web güncellemesi APK'ya da yansır.
* Yüklenen dosyalar `Storage__Provider=database` ile PostgreSQL'deki `StoredFiles` tablosunda durur, yeniden yayında
  silinmez ve veritabanıyla birlikte taşınır. Yerel kurulumda varsayılan hâlâ `Storage:Root` klasörüdür.
* Ücretsiz plan sınırları: Render veritabanı 30 gün sonra sona erer (kalıcı bir Postgres'e taşınacak), sunucu boşta uyur.

## 18. Bağımlılıklar ve nedenleri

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
| SixLabors.ImageSharp | Saf .NET görsel işleme: EXIF temizleme, yeniden kodlama, aHash (native kütüphane gerektirmez; Six Labors Split License, açık kaynak projelerde ücretsiz) |
| @capacitor/local-notifications | Ekran kapalıyken dinlenme sayacı bitiş bildirimi (I1) |
| @capacitor/haptics | Seviye atlama, rekor ve görevde titreşim (M1). Web'de `navigator.vibrate` kullanılır |
| idb | IndexedDB için ince, tipli sarmalayıcı (çevrimdışı kuyruk) |
| @capacitor/core, /app, /android, /cli | APK kabuğu, native sürüm okuma, öne gelme olayı |
| vitest, @testing-library/*, jsdom, fake-indexeddb | Frontend testleri |
| Microsoft.AspNetCore.Mvc.Testing, EF InMemory (test) | API entegrasyon testleri |
| three | 3D karakter çizimi (şartname) |
| @react-three/fiber | three.js sahnesini React bileşenleriyle kurmak (şartname) |
| @react-three/drei | Hazır kamera kontrolü, temas gölgesi, parçacıklar (şartname) |
| three-stdlib | OrbitControls tipi. drei zaten kullanıyor, tip için açıkça eklendi |
| @types/three | three.js TypeScript tipleri (geliştirme) |
| @microsoft/signalr | Şartnamedeki SignalR istemcisi: yeniden bağlanma ve WebSocket/SSE yedeği hazır |
| uqr | Profil ve davet QR kodu. Bağımlılığı olmayan küçük bir kodlayıcı; QR standardını elle yazmak hata riski taşır |
