# İşletme notları

Demo modu, yedekler ve Android APK.

## Demo modu

Giriş ekranındaki "Demoyu dene" düğmesi, hazır verili bir demo hesabına tek dokunuşla girer: altı haftalık antrenman
geçmişi, dağıtılmış statlar, kuşanılmış ekipman, sınıf, kapı savaşları, başarımlar, üç arkadaş ve bir lonca. Hesap ilk
kullanımda (birkaç saniyede) oyunun kendi kurallarıyla üretilir; internete ihtiyaç duymaz, yerel sunucuda da çalışır.

* Açmak için: Yönetim → Özellik bayrakları → `auth.demo`, ya da sunucuda `Demo__Enabled=true` (`.env` içinde `DEMO_ENABLED=true`).
* Sıfırlamak için: Yönetim → Demo → "Sıfırla", ya da tek komut:

```bash
docker compose run --rm api --reset-demo        # Docker
dotnet run --project src/backend/AwakenFit.Api -- --reset-demo   # geliştirme ortamı
```

Demo hesabında şifre değiştirme, Google bağlama, veri dışa aktarma ve hesap silme kapalıdır.

## Yedekler

Veritabanı her gün yedeklenir ve son 14 gün saklanır (O3). Yönetim panelindeki "Yedekler" ekranı son yedeğin
zamanını gösterir (`GET /api/admin/backups`).

**Docker ile:** `docker compose up` ile gelen `backup` servisi her gün `BACKUP_TIME` saatinde (varsayılan 03:00)
`./backups` klasörüne `awakenfit-<tarih>.dump` yazar. 14 günden eski dosyaları kendisi siler (`BACKUP_KEEP_DAYS`).
Elle yedek almak için:

```bash
docker compose run --rm backup /usr/local/bin/backup.sh
```

**Render gibi barındırılan veritabanlarında:** [Database backup](../.github/workflows/db-backup.yml) iş akışı her gece
çalışır. Repo ayarlarında iki sır gerekir: `DATABASE_URL` (veritabanının dış bağlantı adresi) ve `BACKUP_PASSPHRASE`
(en az 20 karakter). Yedek bu parolayla şifrelenip 14 gün saklanan bir artifact olarak yüklenir.

**Geri yükleme** (mevcut verinin yerine geçer):

```bash
# Docker
docker compose stop api
docker compose run --rm -v "$PWD/scripts:/scripts" --entrypoint bash backup \
  /scripts/restore.sh /backups/awakenfit-2026-12-07T03-00-00Z.dump
docker compose start api

# GitHub Actions yedeği: artifact'ı indir, aç, şifreyi çöz, sonra hedef veritabanına yükle
gpg --decrypt awakenfit-….dump.gpg > yedek.dump
DATABASE_URL="postgres://…" scripts/restore.sh yedek.dump
```

Geri yüklemeden sonra API açılışta eksik migration'ları kendisi uygular. Geri yüklemeyi ara sıra boş bir
veritabanında denemek, yedeğin gerçekten işe yaradığını görmenin tek yolu.

## Android APK

APK, GitHub Actions'ta otomatik derlenir:
[Actions → Android APK](https://github.com/highlvmami/AwakenFit/actions/workflows/android-apk.yml) → son başarılı
çalıştırma → Artifacts → `AwakenFit-<sürüm>-apk`.

Uygulamanın açacağı adres `src/frontend/app.config.json` içindeki `serverUrl` alanından gelir. İmzalı sürüm için
`ANDROID_KEYSTORE_*` sırlarını ekleyip `apk-v<sürüm>` etiketi göndermek yeterli. Android, kullanıcı onayı olmadan APK
kurulmasına izin vermediği için güncellemede "Yükle" düğmesine bir kez dokunmak gerekiyor.
