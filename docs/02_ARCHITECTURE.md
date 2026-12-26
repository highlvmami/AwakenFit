# Sistem Mimarisi ve Tasarım

Bu belge özettir. Bütün modüllerin ayrıntısı [ARCHITECTURE.md](ARCHITECTURE.md), formüller
[GAME_DESIGN.md](GAME_DESIGN.md) dosyasındadır.

## Sistem Mimarisi

```mermaid
flowchart LR
    W[Tarayıcı / PWA] -->|HTTPS| API
    A[Android APK<br/>Capacitor] -->|HTTPS| API
    subgraph Render[Render - Docker konteyneri]
        API[AwakenFit.Api<br/>REST, SignalR, statik web] --> APP[AwakenFit.Application<br/>kullanım senaryoları]
        APP --> DOM[AwakenFit.Domain<br/>oyun kuralları]
        API --> INF[AwakenFit.Infrastructure<br/>EF Core, Identity, şifreleme]
        INF --> APP
    end
    INF --> DB[(PostgreSQL 16)]
    API -. SignalR .-> W
```

| Katman | Klasör | Görev |
| --- | --- | --- |
| Domain | `src/backend/AwakenFit.Domain` | Varlıklar ve saf kurallar, dış paket yok |
| Application | `src/backend/AwakenFit.Application` | Servisler, DTO'lar, arayüzler |
| Infrastructure | `src/backend/AwakenFit.Infrastructure` | Veritabanı, kimlik, şifreleme, dosya saklama |
| Api | `src/backend/AwakenFit.Api` | Controller, middleware, SignalR hub, `/health` |
| Frontend | `src/frontend` | React arayüzü ve Android kabuğu |
| Testler | `tests/AwakenFit.Tests` | Birim ve entegrasyon testleri |

## Veritabanı Şeması (ERD)

Şemada 70'ten fazla tablo var. Aşağıda temel akışın tabloları gösterilir.

```mermaid
erDiagram
    USERS ||--o{ USER_SESSIONS : "oturum açar"
    USERS ||--|| USER_PROGRESS : "ilerlemesi"
    USERS ||--o{ WORKOUTS : "kaydeder"
    SPORTS ||--o{ WORKOUTS : "türü"
    WORKOUTS ||--o{ WORKOUT_EXERCISES : "içerir"
    EXERCISES ||--o{ WORKOUT_EXERCISES : "hareketi"
    WORKOUT_EXERCISES ||--o{ WORKOUT_SETS : "içerir"
    WORKOUTS ||--o| WORKOUT_REWARDS : "kazandırır"
    USERS ||--o{ USER_QUESTS : "alır"
    USERS ||--o{ REWARD_GRANTS : "kazanır"
    USERS ||--o{ INVENTORY_ITEMS : "sahiptir"
    USERS ||--o{ BATTLES : "savaşır"
    GUILDS ||--o{ GUILD_MEMBERS : "üyeleri"
    USERS ||--o| GUILD_MEMBERS : "katılır"

    WORKOUTS {
        uuid Id PK
        uuid UserId FK
        string ClientId "UserId ile benzersiz"
        uuid SportId FK
        timestamp StartedAt
        int DurationSeconds
    }
    USER_SESSIONS {
        uuid Id PK
        uuid UserId FK
        string RefreshTokenHash
        string PreviousRefreshTokenHash
    }
    GUILD_MEMBERS {
        uuid UserId PK "bir kişi tek loncada"
        uuid GuildId FK
    }
```

## API Özeti

Tam liste çalışan sunucuda `/swagger` adresindedir.

| Uç nokta | Görev |
| --- | --- |
| `GET /health` | Sunucu ve veritabanı durumu |
| `GET /api/version` | Sürüm kontrolü |
| `POST /api/auth/register`, `/login`, `/refresh`, `/logout` | Hesap ve oturum |
| `GET, POST /api/workouts` | Antrenman listesi ve kaydı (yeni kayıt 201, tekrar 200) |
| `GET /api/me/progress` | Seviye, XP, statlar |
| `GET /api/motivation/today` | Günün görevleri |
| `POST /api/combat/gates/{key}/enter` | Zindan savaşı |
| `GET /api/market`, `POST /api/market/{offerKey}/buy` | Market |
| `/api/guilds`, `/api/chat`, `/api/feed` | Sosyal |
| `/api/admin/*` | Yönetim (rol gerekir) |
| `/hubs/app` | SignalR bağlantısı |

## Mimari Kararlar (ADR)

### ADR-01: XP ve savaş sonucu yalnızca sunucuda hesaplanır

- **Bağlam:** İstemci kodu kullanıcının elindedir, gönderilen her değer değiştirilebilir.
- **Karar:** İstemci yalnızca yaptığı antrenmanı gönderir. XP, ödül ve savaş sonucunu sunucu hesaplar.
- **Gerekçe:** Lider tablosu ve PvP ancak böyle adil olur. Bedeli, çevrimdışıyken kazancın hemen görünmemesidir.

### ADR-02: SQLite yerine PostgreSQL

- **Bağlam:** Çevrimdışı kuyruk aynı kaydı aynı anda iki kez gönderebilir. Tanımların bir kısmı JSON olarak saklanır.
- **Karar:** PostgreSQL ve `(UserId, ClientId)` benzersiz indeksi.
- **Gerekçe:** Eşzamanlı yazmada çakışmayı veritabanı kesin olarak çözer. İkinci istek hata almaz, var olan kaydı geri alır.

### ADR-03: Ayrı mobil uygulama yerine Capacitor

- **Bağlam:** Dört kişilik ekip hem web hem Android sürümü istiyor.
- **Karar:** Android uygulaması aynı web arayüzünü açan bir kabuktur.
- **Gerekçe:** Tek kod tabanı yeter, web güncellemesi APK'ya kendiliğinden yansır. Bedeli, ağır 3D sahnelerde yerel
  uygulama kadar hızlı olmamasıdır.

### ADR-04: Ödüller silinmez bir deftere yazılır, toplamlar oradan hesaplanır

- **Bağlam:** Antrenman sonradan düzenlenebilir, silinebilir ya da reddedilebilir.
- **Karar:** Her ödül ayrı satırdır. Değişiklikte o günden sonrası yeniden hesaplanır.
- **Gerekçe:** Silinen antrenmanın XP'si de geri gider ve toplam her zaman doğrulanabilir.
