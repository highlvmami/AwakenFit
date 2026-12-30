<p align="center ">
  <img src="docs/images/banner.png" alt="AwakenFit: antrenmanını bir RPG karakterinin gelişimine çeviren spor uygulaması" width="100%" />
</p>

<p align="center">
  <a href="https://awakenfit.onrender.com"><b>Canlı demo</b></a>
  &nbsp;·&nbsp;
  <a href="#özellikler">Özellikler</a>
  &nbsp;·&nbsp;
  <a href="#ekran-görüntüleri">Ekran görüntüleri</a>
  &nbsp;·&nbsp;
  <a href="#kurulum-ve-çalıştırma">Kurulum</a>
  &nbsp;·&nbsp;
  <a href="docs/ARCHITECTURE.md">Mimari</a>
</p>

<p align="center">
  <img alt="ASP.NET Core 8" src="https://img.shields.io/badge/ASP.NET%20Core-8-512bd4" />
  <img alt="React 19" src="https://img.shields.io/badge/React-19-0ea5e9" />
  <img alt="PostgreSQL 16" src="https://img.shields.io/badge/PostgreSQL-16-336791" />
  <img alt="Dil" src="https://img.shields.io/badge/aray%C3%BCz-T%C3%BCrk%C3%A7e%20%7C%20English-22c55e" />
</p>

## Proje Özeti

**AwakenFit**, gerçek antrenmanlarını bir RPG karakterinin gelişimine çeviren bir spor uygulamasıdır.
Fitness, koşu, bisiklet ya da halı saha kaydettiğinde XP kazanır, seviye atlarsın. Ağır squat Gücü, uzun koşu Dayanıklılığı,
esneme Esnekliği büyütür. Stat yükseldikçe sonraki puan zorlaşır, yani çalışmadan güçlenemezsin.

Web'de çalışır, Android'de aynı arayüzü açan bir APK olarak kurulur. Bütün hesaplar sunucuda yapılır, istemcinin
gönderdiği XP'ye güvenilmez. Oyun dengesindeki her sayı yönetim panelinden değişir.

> [!NOTE]
> Ücretsiz sunucu bir süre kullanılmazsa uyur, ilk açılış 30-50 saniye sürebilir.

## Canlı Erişim

- **Uygulama:** https://awakenfit.onrender.com
- **Health check:** https://awakenfit.onrender.com/health

## Ekran görüntüleri

<img src="docs/screenshots/home.png" alt="Ana sayfa" />

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/character-editor.png" alt="Karakter" /></td>
    <td width="50%"><img src="docs/screenshots/dungeons.png" alt="Zindanlar" /></td>
  </tr>
  <tr>
    <td>Gerçekçi 3D karakter, kadın/erkek gövde, 11 kostüm</td>
    <td>F'den S'ye sınıflı zindanlar, her birinin kendi sahnesi</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/collection.png" alt="Koleksiyon" /></td>
    <td><img src="docs/screenshots/plan.png" alt="Haftalık plan" /></td>
  </tr>
  <tr>
    <td>Koleksiyon: açılanlar renkli, kalanlar gri</td>
    <td>Gün sayına göre haftalık program önerisi</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/battle-arena.png" alt="Savaş arenası" /></td>
    <td><img src="docs/screenshots/achievements.png" alt="Başarımlar" /></td>
  </tr>
  <tr>
    <td>Savaş tekrarı 3B arenada oynar, sesler ve müzik eşlik eder</td>
    <td>Bronz, gümüş, altın madalyalar</td>
  </tr>
</table>

<p>
  <img src="docs/screenshots/mobile-quests.png" alt="Mobil görevler" width="24%" />
  <img src="docs/screenshots/mobile-profile.png" alt="Mobil profil" width="24%" />
  <img src="docs/screenshots/mobile-combat.png" alt="Mobil savaş" width="24%" />
  <img src="docs/screenshots/mobile-inventory.png" alt="Mobil envanter" width="24%" />
</p>

Daha fazlası için [docs/screenshots](docs/screenshots) klasörüne bak.

## Özellikler

- **Antrenman:** çoklu spor, hazır programlar, süper set, RPE, 1RM, çevrimdışı kayıt, GPS rotası, sesli komut, vücut ölçüsü grafikleri.
- **İlerleme:** XP, 9 stat, puan dağıtma, rekorlar, yorgunluk, kas haritası, haftalık plan ve rapor.
- **Karakter:** antrenmanına göre değişen 3D görünüm, aura, fotoğraf modu, profil vitrini.
- **Ekipman:** eşyalar, setler, sandıklar, güçlendirme, yoldaşlar, iksirler, market, koleksiyon.
- **Savaş:** 3B arenada oynayan savaş tekrarı, sınıflı zindanlar, haftalık boss, rütbe sınavı (E'den S'ye), uyanış ve sınıflar, yetenekler, unvanlar.
- **Görevler:** günlük ve haftalık görevler, seri, gizli görevler, başarımlar, hedefler.
- **Sosyal:** arkadaşlar, QR ve davet kodu, sohbet, akış, lonca, liderlik tabloları, PvP, paylaşım kartı.
- **Yönetim:** denge ayarları, içerik, duyurular, toplu gönderim, moderasyon, denetim kaydı.

Herkes E rütbesinde başlar ve rütbe sadece sınavla yükselir. Kapılar gerçek antrenmanla açılır, bugün çalışmadan
zindana giremezsin.

## Mimari

```mermaid
flowchart LR
    W[Tarayıcı / PWA] --> API
    A[Android APK] --> API
    subgraph API[AwakenFit.Api]
        C[Controller'lar] --> S[Uygulama servisleri] --> D[Domain kuralları]
        S --> I[EF Core, Identity, JWT]
    end
    I --> DB[(PostgreSQL)]
    W <-. SignalR .-> API
```

Backend ASP.NET Core 8 (Domain, Application, Infrastructure, Api), frontend React 19 + TypeScript + Vite + Tailwind,
3D için three.js. Gerçek zamanlı kısım SignalR, mobil kısım Capacitor. Render üzerinde Docker olarak yayınlanır
(`render.yaml`). Ayrıntılar: [mimari](docs/ARCHITECTURE.md), [oyun tasarımı](docs/GAME_DESIGN.md).

```text
src/backend/     API, uygulama, domain ve altyapı katmanları
src/frontend/    React arayüzü ve Android kabuğu
tests/           birim ve entegrasyon testleri
docs/            proje belgeleri
```

Proje belgeleri: [PRD](docs/01_PRD.md), [mimari özeti ve kararlar](docs/02_ARCHITECTURE.md),
[YZ kullanımı](docs/03_AI_WORKFLOW.md), [test raporu](docs/04_TEST_REPORT.md).

## Kurulum ve Çalıştırma

Gerekenler: .NET 8 SDK, Node.js 24, PostgreSQL 16. Docker varsa tek komutla da çalışır.

```bash
cp .env.example .env     # şifreleri ve JWT anahtarını düzenle
docker compose up --build    # http://localhost:8080
```

Geliştirme ortamında:

```bash
createuser -P awakenfit && createdb -O awakenfit awakenfit

cd src/backend/AwakenFit.Api
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)"
dotnet user-secrets set "Seed:AdminPassword" "Admin12345"
dotnet run                   # http://localhost:5080

cd src/frontend && npm install && npm run dev    # http://localhost:5173
```

Testler: `dotnet test` (395) ve `cd src/frontend && npm test` (143). Ayrıntı: [test raporu](docs/04_TEST_REPORT.md).

Demo modu, veritabanı yedekleri ve Android APK için: [docs/OPERATIONS.md](docs/OPERATIONS.md).

## Yol haritası

14 aşamanın hepsi tamamlandı: altyapı, antrenman kaydı, XP ve statlar, görevler, arayüz, 3D karakter, ekipman, savaş,
sosyal, rekabet, gelişmiş antrenman, sezonlar, yönetim, son cila. Sonrasında eklenenler: haftalık plan, sınıflı zindanlar,
eşya ve canavar çizimleri, gerçekçi karakter ve kostümler, koleksiyon, rütbe amblemleri, açılış animasyonu.

Son eklenenler: gerçek ayakkabı ve eldiven modelleri, kostümle ekipmanın birlikte görünmesi, savaş sesleri ve müzik, savaşta 3B arena ve animasyonlu canavar modelleri.

## Ekip ve Sorumluluklar

Kodun ilk sürümü Claude Code ile, Muhammet'in GitHub hesabından geliştirildi. Yapay zeka kullanımının ayrıntısı:
[docs/03_AI_WORKFLOW.md](docs/03_AI_WORKFLOW.md).

Tablo, bundan sonraki geliştirmelerde kimin hangi alandan sorumlu olduğunu gösterir.

| Üye | Alan | Kapsam |
| --- | --- | --- |
| [Muhammet Oruçoğlu](https://github.com/highlvmami) | Mimari ve backend | Katmanlar, veritabanı, giriş ve oturum, şifreleme, yönetim paneli |
| [Şahin Temel](https://github.com/shaintemel) | Oyun kuralları | XP ve stat formülleri, görevler, zindan ve savaş motoru, market, hile kontrolü |
| [Mirat Yıldırım](https://github.com/miratyldrm) | Arayüz ve mobil | React ekranları, 3D karakter, çevrimdışı kayıt, Android APK |
| [Ebubekir Ömer Yeniçağ](https://github.com/OmerEbubekir) | Test, yayın ve sosyal | Testler, Docker, CI/CD, Render, sohbet ve bildirimler (SignalR) |
yapay zeka desteği ile yaptık, commit ve merge hatalarının olmaması için tek hesaptan push atıldı böyle daha kolay oldu.
## Güvenlik

Şifreler hash'lenir, giriş denemeleri sınırlandırılır, loglara şifre ve token yazılmaz. Fotoğraflardaki konum bilgisi silinir.
Sohbet mesajları sunucuda şifreli saklanır, yöneticiler yalnızca gerekçe yazarak açabilir ve bu denetim kaydına geçer.
İlerleme fotoğraflarını yalnızca sahibi görür.

AwakenFit tıbbi tavsiye vermez. Ağrı veya rahatsızlık hissedersen antrenmanı bırak.

## Lisans

Projenin kodu [MIT lisansı](LICENSE) ile paylaşılır. 3D modeller [Quaternius](https://quaternius.com) paketlerinden alındı;
modeller ve üçüncü taraf paketler MIT kapsamında değildir, kendi lisansları geçerlidir.
