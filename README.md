<div align="center">

<img src="docs/assets/banner.svg" alt="AwakenFit" width="100%" />

<br/>

**Gerçek antrenmanlarını Solo Leveling tarzı bir RPG'ye dönüştüren oyunlaştırılmış spor uygulaması.**
<br/>
Antrenman yaptıkça XP kazan, seviye atla, statlarını geliştir ve karakterini uyandır.

<br/>

[![CI](https://github.com/highlvmami/AwakenFit/actions/workflows/ci.yml/badge.svg)](https://github.com/highlvmami/AwakenFit/actions/workflows/ci.yml)
[![Android APK](https://github.com/highlvmami/AwakenFit/actions/workflows/android-apk.yml/badge.svg)](https://github.com/highlvmami/AwakenFit/actions/workflows/android-apk.yml)
![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-strict-3178C6?logo=typescript&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)
![Capacitor](https://img.shields.io/badge/Capacitor-Android-119EFF?logo=capacitor&logoColor=white)

[Özellikler](#-aşama-1--temel-altyapı) ·
[Ekran görüntüleri](#-ekran-görüntüleri) ·
[Kurulum](#-hızlı-başlangıç) ·
[Test](#-testler) ·
[APK](#-android-apk) ·
[Yol haritası](#%EF%B8%8F-yol-haritası) ·
[Mimari](docs/ARCHITECTURE.md) ·
[Oyun tasarımı](docs/GAME_DESIGN.md)

</div>

---

## ✨ Proje hakkında

AwakenFit; fitness, koşu, bisiklet, halı saha ve daha birçok spor dalındaki **gerçek antrenmanları** kaydeder ve bunları
bir RPG ilerlemesine çevirir. Kullanıcı antrenman yaptıkça XP kazanır, seviye atlar, yaptığı harekete göre ilgili statları
(STR, END, AGI, PRE, FLX, INT, WIL, CHA, LUK) gelişir ve 3D karakteri güçlenir. Statlar yükseldikçe gelişmek zorlaşır.

| | |
|---|---|
| 🌐 **Web uygulaması** | React + TypeScript, PWA, çevrimdışı çalışma |
| 📱 **Android APK** | Aynı web arayüzü, Capacitor kabuğu, uygulama içi güncelleme |
| 🛡️ **Sunucu otoritesi** | Tüm oyun hesapları sunucuda, istemciye güvenilmez |
| 🧭 **Yönetim paneli** | Her ayar ve denge sayısı koda dokunmadan yönetilir, her değişiklik denetim kaydına yazılır |

Proje 14 aşamada geliştiriliyor. **Şu an Aşama 1 (temel altyapı) tamamlandı.**

---

## 🧩 Aşama 1 — Temel altyapı

| ID | Özellik | Durum |
|---|---|:---:|
| — | Katmanlı .NET 8 solution (Domain / Application / Infrastructure / Api / Tests) | ✅ |
| — | PostgreSQL + EF Core migration'ları | ✅ |
| — | Kayıt, giriş, çıkış · JWT access token + dönen (rotating) refresh token | ✅ |
| — | Hesap kilitleme, IP bazlı rate limiting, roller (`User`, `Moderator`, `Admin`) | ✅ |
| G7 | Google ile giriş — sunucu tarafı iskelet (özellik bayrağıyla kapalı) | 🟡 iskelet |
| O2 | Oturum yönetimi: açık cihazlar, tek tek / tümünden çıkış | ✅ |
| G3 | Yönetim paneli iskeleti: genel bakış, kullanıcılar ve roller | ✅ |
| — | **Silinemez denetim kaydı** (uygulama + PostgreSQL tetikleyicisi) | ✅ |
| §3 | Sürüm kontrolü: web otomatik yeniden başlatma, APK indirme + SHA-256 + zorunlu güncelleme | ✅ |
| — | Capacitor Android kabuğu + GitHub Actions ile APK üretimi | ✅ |
| G4 | i18n altyapısı — Türkçe (varsayılan) ve İngilizce | ✅ |
| A1 | "Sistem" pencere ve bildirim bileşenleri | ✅ |
| R2 | Swagger / OpenAPI (auth gerektiren uçlar işaretli) | ✅ |
| O4 | Yapılandırılmış loglama (Serilog) ve admin hata listesi | ✅ |
| O5 | Tek tuşla bakım modu | ✅ |
| O6 | Özellik bayrakları (yüzde, rol ve kullanıcıya göre kademeli açılış) | ✅ |
| G1 | Çevrimdışı kayıt kuyruğu (IndexedDB) — altyapı | 🟡 altyapı |

---

## 📸 Ekran görüntüleri

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/login.png" alt="Giriş"/><p align="center"><sub><b>Avcı girişi</b></sub></p></td>
    <td width="50%"><img src="docs/screenshots/system-window.png" alt="Sistem penceresi"/><p align="center"><sub><b>A1 · Sistem penceresi ve bildirimi</b></sub></p></td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/admin-dashboard.png" alt="Yönetim paneli"/><p align="center"><sub><b>G3 · Yönetim paneli</b></sub></p></td>
    <td><img src="docs/screenshots/admin-version.png" alt="Sürüm yönetimi"/><p align="center"><sub><b>§3 · Sürüm yönetimi</b></sub></p></td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/sessions.png" alt="Oturumlarım"/><p align="center"><sub><b>O2 · Açık oturumlarım</b></sub></p></td>
    <td><img src="docs/screenshots/admin-audit.png" alt="Denetim kaydı"/><p align="center"><sub><b>Silinemez denetim kaydı</b></sub></p></td>
  </tr>
</table>

<p align="center">
  <img src="docs/screenshots/mobile-login.png" alt="Mobil giriş" width="260"/>
  &nbsp;&nbsp;&nbsp;
  <img src="docs/screenshots/mobile-maintenance.png" alt="Bakım modu" width="260"/>
  <br/>
  <sub><b>Mobil görünüm · O5 bakım ekranı</b></sub>
</p>

---

## 🧱 Teknoloji yığını

| Katman | Teknoloji |
|---|---|
| Backend | ASP.NET Core 8 Web API, C# 12 |
| Veritabanı | PostgreSQL 16 + Entity Framework Core 8 |
| Kimlik | ASP.NET Core Identity, JWT + HttpOnly refresh çerezi |
| Frontend | React 19, TypeScript (strict), Vite |
| Durum | Zustand (istemci), TanStack Query (sunucu verisi) |
| Stil | Tailwind CSS 4 — koyu mavi / neon "Sistem" teması |
| PWA | Workbox service worker, IndexedDB |
| Mobil | Capacitor 9 (Android) + yerel `ApkUpdater` eklentisi |
| Log | Serilog (konsol + JSON dosyaları) |
| Test | xUnit + WebApplicationFactory, Vitest + Testing Library |
| CI/CD | GitHub Actions (test, build, APK, release) |

Sonraki aşamalarda eklenecekler: SignalR, React Three Fiber, MediaPipe Pose, Leaflet. Her bağımlılığın gerekçesi
[ARCHITECTURE.md](docs/ARCHITECTURE.md#9-bağımlılıklar-ve-nedenleri) içinde.

---

## 🏛️ Mimari

```mermaid
flowchart LR
    subgraph Clients[İstemciler]
        W[🌐 Tarayıcı / PWA]
        A[📱 Android APK<br/>Capacitor WebView]
    end
    subgraph Server[AwakenFit.Api]
        MW[Middleware<br/>güvenlik başlıkları · hata · rate limit · bakım]
        C[Controller'lar]
        S[Application servisleri]
        D[Domain kuralları]
        I[Infrastructure<br/>EF Core · Identity · JWT]
        SPA[Statik web arayüzü]
    end
    DB[(PostgreSQL)]

    W -->|HTTPS| MW
    A -->|HTTPS, aynı site| MW
    MW --> C --> S --> D
    S --> I --> DB
    MW --> SPA
```

* **Aynı origin:** API, derlenmiş web arayüzünü kendisi sunar; APK aynı siteyi yükler. Web'e çıkan her güncelleme APK'ya da
  kendiliğinden gelir.
* **Domain saf C#:** Formüller ve kurallar dış bağımlılık olmadan, birim testleriyle korunur.
* Ayrıntılar: **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)** · Formüller ve denge: **[docs/GAME_DESIGN.md](docs/GAME_DESIGN.md)**

<details>
<summary><b>🔄 Açılışta sürüm kontrolü akışı</b></summary>

```mermaid
sequenceDiagram
    participant U as Uygulama
    participant API as /api/version
    participant OS as Android
    U->>U: [Sistem sürümü kontrol ediliyor...]
    U->>API: GET (6 sn zaman aşımı)
    alt Sunucuya ulaşılamadı
        U->>U: Çevrimdışı mod (bilinen zorunlu güncelleme hariç)
    else webVersion daha yeni
        U->>U: Çevrimdışı kuyruğu kesinleştir
        U->>U: Service worker + önbelleği temizle
        U->>U: Kendini yeniden başlat
    else APK < minNativeVersion
        U->>U: Zorunlu güncelleme ekranı (giriş yok)
    else APK < latestNativeVersion
        U->>API: APK indir (ilerleme çubuğu)
        U->>U: SHA-256 doğrula
        U->>OS: Yükleyiciyi aç → kullanıcı "Yükle"ye dokunur
    end
```
</details>

---

## 🚀 Hızlı başlangıç

### Gereksinimler

| Araç | Sürüm | Ne için |
|---|---|---|
| .NET SDK | 8.0 | Backend |
| Node.js | 24+ | Frontend ve Capacitor CLI |
| PostgreSQL | 16 | Veritabanı (veya Docker) |
| Docker *(isteğe bağlı)* | — | Tek komutla çalıştırma |
| JDK 21 + Android SDK *(isteğe bağlı)* | — | APK'yı yerelde üretmek için |

### Seçenek A — Docker ile tek komut

```bash
cp .env.example .env          # şifreleri ve JWT anahtarını düzenle
docker compose up --build
```

➡️ Uygulama: <http://localhost:8080> · Swagger: <http://localhost:8080/swagger>
Yönetici hesabı `.env` içindeki `ADMIN_*` değerleriyle ilk açılışta oluşturulur.

### Seçenek B — Geliştirme ortamı

```bash
# 1) Veritabanı (yerel PostgreSQL)
createuser -P awakenfit            # şifre: awakenfit
createdb -O awakenfit awakenfit

# 2) Backend  →  http://localhost:5080  (migration'lar açılışta otomatik uygulanır)
cd backend/AwakenFit.Api
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)"
dotnet user-secrets set "Seed:AdminEmail" "admin@awakenfit.local"
dotnet user-secrets set "Seed:AdminPassword" "Admin12345"
dotnet run

# 3) Frontend  →  http://localhost:5173  (/api istekleri backend'e proxy'lenir)
cd frontend
npm install
npm run dev
```

> 🔐 **Gizli anahtarlar repoya girmez.** Tüm ayarlar ortam değişkeni ile verilebilir
> (`Jwt__SigningKey`, `ConnectionStrings__Default`, `Seed__AdminPassword` ...). Örnekler: [`.env.example`](.env.example)

<details>
<summary><b>⚙️ Yapılandırma anahtarları</b></summary>

| Anahtar | Varsayılan | Açıklama |
|---|---|---|
| `ConnectionStrings:Default` | yerel `awakenfit` DB | PostgreSQL bağlantısı |
| `Jwt:SigningKey` | — (**zorunlu**, ≥ 32 bayt) | Access token imza anahtarı |
| `Jwt:AccessTokenMinutes` / `RefreshTokenDays` | 15 / 30 | Token ömürleri |
| `Auth:MaxFailedAccessAttempts` / `LockoutMinutes` | 5 / 15 | Hesap kilitleme |
| `Auth:RequireConfirmedEmail` | `false` | E-posta onayı (altyapı hazır, şimdilik kapalı) |
| `Authentication:Google:ClientIds` | boş | G7 için Google OAuth istemci kimlikleri |
| `Seed:AdminEmail` / `AdminUserName` / `AdminPassword` | boş | İlk yönetici hesabı |
| `Cors:AllowedOrigins` | Vite + Capacitor | Farklı origin'den erişim |
| `RateLimits:*PerMinute` | 10 / 30 / 20 | Auth, refresh, hata raporu limitleri |
| `Swagger:Enabled` | `true` | Swagger arayüzü |
| `Database:SkipInitialization` | `false` | Açılışta migration + seed |

</details>

---

## 🧪 Testler

```bash
dotnet test                       # backend: 74 test (domain + uçtan uca API)
cd frontend && npm test           # frontend: 39 test (Vitest)
```

| Kapsam | Örnekler |
|---|---|
| Domain | Sürüm karşılaştırma, güncelleme kararı, özellik bayrağı kademeli açılışı, refresh token rotasyonu, sürüm doğrulama |
| API (uçtan uca) | Kayıt/giriş, kilitleme, refresh token çalınma tespiti, çıkışta erişimin kesilmesi, oturum iptali, rol yetkileri, bakım modu, denetim kaydının değiştirilemezliği, hata temizleme, Swagger |
| Frontend | Sürüm politikası (backend ile aynı vakalar), otomatik güncellemede kuyruk koruması ve döngü engeli, 401 → refresh → tekrar deneme, bakım algılama, Sistem penceresi, TR/EN anahtar eşitliği |

Her push'ta GitHub Actions iki test paketini de çalıştırır.

---

## ✅ Aşama 1 kabul kriterleri — nasıl denenir?

| Kriter | Adımlar |
|---|---|
| **Kayıt ve giriş** | `/register` → formu doldur → ana sayfaya yönlenir. Çıkış yap, `/login` ile tekrar gir. |
| **Web otomatik güncelleme** | Önce `frontend/package.json` içindeki `version`'ı artırıp yeni derlemeyi yayınla. Sonra **Yönetim → Sürüm Yönetimi**'nde `webVersion`'ı aynı değere çıkar. Açık sekme 30 dk içinde (ya da sekmeye dönünce / yenileyince) `[Sistem Güncellemesi Algılandı]` gösterip kendini yeniden başlatır. |
| **APK açılış kontrolü** | APK'yı kur → splash'tan sonra `[Sistem sürümü kontrol ediliyor...]` görünür, ardından web ile aynı arayüz açılır. |
| **APK güncelleme** | `latestNativeVersion`'ı yüklü APK'dan büyük yap, `apkUrl` + `apkSha256` gir → uygulamayı aç → `[Yeni Sistem Sürümü Mevcut]` → indir → Android yükleyicisi açılır. |
| **Zorunlu güncelleme** | `minNativeVersion`'ı yüklü sürümden büyük yap → uygulama güncelleme ekranında kalır, "Daha sonra" yoktur. |
| **Swagger** | `/swagger` açılır; kilit simgeli uçlar için `/api/auth/login` ile alınan token'ı "Authorize"a yapıştır. |
| **Bakım modu** | **Yönetim → Bakım Modu** → aç. Normal kullanıcı `[Sistem Bakımda]` görür, yönetici çalışmaya devam eder. |
| **Testler** | `dotnet test` ve `npm test` geçer (CI rozeti yeşil). |

---

## 📱 Android APK

APK, web arayüzünü **sunucudan** yükleyen ince bir Capacitor kabuğudur. Web'e çıkan her sürüm APK'ya da gelir. Sadece
native kabuk değiştiğinde yeni APK gerekir.

### GitHub Actions ile (önerilen)

1. **Settings → Secrets and variables → Actions**:
   * Değişken `CAP_SERVER_URL` = yayındaki site (ör. `https://awakenfit.example.com`)
   * İmzalama sırları: `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`
     ```bash
     keytool -genkeypair -v -keystore awakenfit.keystore -alias awakenfit -keyalg RSA -keysize 4096 -validity 10000
     base64 -w0 awakenfit.keystore    # çıktıyı ANDROID_KEYSTORE_BASE64 olarak kaydet
     ```
2. `frontend/app.config.json` içinde `nativeVersion` ve `nativeVersionCode`'u artır.
3. Etiketi gönder: `git tag apk-v0.1.0 && git push origin apk-v0.1.0`
4. Workflow APK'yı derler ve **Release** oluşturur. Notlarda yer alan `apkUrl` ve `apkSha256`'yı
   **Yönetim → Sürüm Yönetimi**'ne yapıştır, `latestNativeVersion`'ı güncelle.

> ⚠️ Güncellemelerin birbirinin üstüne kurulabilmesi için **her sürüm aynı anahtarla imzalanmalıdır**. İmza sırları
> yoksa workflow debug imzalı bir APK üretir. Bu, denemek için yeterlidir ama uygulama içi güncelleme için uygun değildir.

### Yerelde

```bash
cd frontend
CAP_SERVER_URL=https://awakenfit.example.com npm run cap:sync
npx cap open android          # Android Studio → Build APK
```

### Sınırlamalar (Android kuralları)

* Android, kullanıcı onayı olmadan APK kurulumuna **izin vermez**. Uygulama APK'yı indirir, SHA-256 ile doğrular ve sistem
  yükleyicisini açar. Kullanıcı "Yükle"ye dokunur.
* "Bilinmeyen kaynaklardan yükleme" izni yoksa uygulama kullanıcıyı ilgili ayar ekranına yönlendirir.
* Sunucuya ilk açılışta hiç ulaşılamazsa kabuk, paketlenmiş `offline.html` sayfasını gösterir. Daha önce açıldıysa
  service worker önbelleği sayesinde arayüz çevrimdışı açılır.

---

## 🗺️ Yol haritası

| # | Aşama | İçerik | Durum |
|:-:|---|---|:-:|
| 1 | **Temel altyapı** | Auth, oturumlar, admin iskeleti, denetim kaydı, sürüm/güncelleme, APK, i18n, Sistem penceresi, Swagger, log, bakım, bayraklar | ✅ |
| 2 | Antrenman kaydı | Çoklu spor, şablonlar, dinlenme sayacı, süper set, RPE, 1RM, plaka hesaplayıcı, halı saha (fotoğraflı), çevrimdışı kayıt | ⏳ |
| 3 | XP, stat ve profil | Seviye, 9 stat, puan dağıtımı, İncele + radar, profil, PR, yorgunluk, kas haritası, hile önleme | ⏳ |
| 4 | Görevler ve motivasyon | Günlük/haftalık görev, seri, ceza zindanı, başarımlar, zincirler, takvim, kombo, buff/debuff | ⏳ |
| 5 | Arayüz cilası | İlk giriş rehberi, iskelet yükleme, boş durumlar, erişilebilirlik, temalar, ses | ⏳ |
| 6 | 3D karakter | Özelleştirme, stat'a göre görünüm, animasyonlar, aura, vitrin, fotoğraf modu | ⏳ |
| 7 | Ekipman ve ekonomi | Ekipman, setler, sandıklar, güçlendirme, yoldaş, iki para birimi, market | ⏳ |
| 8 | Savaş sistemleri | Savaş motoru, kapılar, haftalık boss, rütbe, uyanış ve sınıflar, yetenek ağacı | ⏳ |
| 9 | Sosyal temel | Arkadaşlar, QR, şifreli sohbet, moderasyon, akış, bildirimler | ⏳ |
| 10 | Sosyal rekabet | Lonca, liderlik tabloları, PvP, raid, dünya bossu, meydan okumalar | ⏳ |
| 11 | Gelişmiş antrenman | GPS, hava durumu, kamerayla tekrar sayma, sesli komut, vücut ölçüleri | ⏳ |
| 12 | Sezonlar | Etkinlikler, sezon kartı, prestij | ⏳ |
| 13 | Admin ve operasyon | Tam admin paneli, duyurular, destek, yedekleme | ⏳ |
| 14 | Native ve son cila | Ana ekran widget'ı, Google girişi, veri dışa aktarma/silme, demo modu | ⏳ |

---

## 📁 Proje yapısı

```
AwakenFit.sln
backend/
  AwakenFit.Domain/          Saf C# kurallar: sürüm politikası, bayraklar, oturumlar, denetim
  AwakenFit.Application/     Servisler, DTO'lar, arayüzler, hassas veri temizleyici
  AwakenFit.Infrastructure/  EF Core, Identity, JWT, Google doğrulama, migration'lar
  AwakenFit.Api/             Controller'lar, middleware, Swagger, Serilog
  AwakenFit.Tests/           xUnit birim + entegrasyon testleri
frontend/
  app.config.json            Uygulama adı / kimliği / native sürüm (tek yapılandırma noktası)
  src/app/                   Router, açılış sırası (BootGate), yerleşim
  src/features/              auth · sessions · admin · flags · home
  src/system-ui/             A1 Sistem penceresi ve bildirimleri
  src/update/                Sürüm kontrolü, web ve APK güncelleme
  src/offline/               IndexedDB kuyruğu
  src/i18n/                  tr.json · en.json
  android/                   Capacitor projesi + ApkUpdaterPlugin
docs/
  ARCHITECTURE.md            Mimari kararlar ve akışlar
  GAME_DESIGN.md             Formüller ve denge tabloları
.github/workflows/           CI ve APK üretimi
```

---

## 🔒 Güvenlik ve gizlilik

* Şifreler Identity ile hash'lenir; refresh token'ların yalnızca **SHA-256 özeti** saklanır, her kullanımda döner, tekrar kullanım çalıntı sayılır.
* Refresh token **HttpOnly + SameSite=Strict** çerezde taşınır; access token yalnızca bellekte tutulur.
* Rate limiting, hesap kilitleme, CORS, güvenlik başlıkları (CSP, X-Frame-Options, nosniff, Referrer-Policy).
* Loglara ve hata listesine şifre, token, e-posta ve mesaj içeriği yazılmaz (otomatik temizleme).
* Yönetici işlemleri silinemez denetim kaydına yazılır (eski → yeni değer).
* KVKK aydınlatma metni kayıtta onaylanır. Arayüzde asla "uçtan uca şifreli" ifadesi kullanılmaz.
* Sağlık uyarısı: *AwakenFit tıbbi tavsiye vermez. Ağrı veya rahatsızlıkta antrenmanı bırakın.*

---

<div align="center">
<sub>AwakenFit · Yazılım Mühendisliği proje ekibi · <i>"Sistem seni seçti, Avcı."</i></sub>
</div>
