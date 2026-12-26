# Test ve Kalite Güvencesi Raporu

## Test Stratejisi

| Seviye | Araç | Neyi sınar | Yer |
| --- | --- | --- | --- |
| Birim | xUnit | XP eğrisi, stat maliyeti, hasar, görev ve hile kuralları | `tests/AwakenFit.Tests/Domain` |
| Entegrasyon | xUnit, `WebApplicationFactory` | Gerçek HTTP istekleriyle API: giriş, antrenman, savaş, market, lonca | `tests/AwakenFit.Tests/Api` |
| Arayüz | Vitest, Testing Library | Çevrimdışı kuyruk, sürüm kontrolü, oturum yenileme, hesap mantığı | `src/frontend/src/**/*.test.ts(x)` |
| Uçtan uca | Docker Compose, bash | Üretim imajı ve gerçek PostgreSQL ile temel akışlar | `scripts/smoke-test.sh` |
| Lint | oxlint | React ve TypeScript kuralları | `src/frontend` |

Önce oyunun adil kalmasını sağlayan kurallar test edildi: XP hesabı, günlük sınır, aynı kaydın iki kez gelmesi ve hile
kontrolü.

Çakışma örneği: Duman testi aynı antrenmanı iki paralel istekle gönderir. Biri `201`, diğeri `200` döner ve veritabanında
tek kayıt kalır.

Arayüz testleri sınadıkları dosyanın yanında durur. Vitest ve TypeScript ayarları `src/frontend` içindeki paketlere bağlı
olduğu için bu testler `tests/` altına taşınmadı.

## Çalıştırma Komutları

```bash
# Backend: birim ve entegrasyon
dotnet test AwakenFit.sln

# Arayüz
cd src/frontend
npm ci
npm run lint
npm test

# Uçtan uca (önce .env dosyasını hazırla)
docker compose up -d --build --wait db api
ADMIN_PASSWORD='.env içindeki şifre' bash scripts/smoke-test.sh
```

## Test Sonuçları

26 Aralık 2026, sürüm 0.27.0:

| Takım | Geçen | Kalan |
| --- | ---: | ---: |
| Backend (xUnit) | 395 | 0 |
| Arayüz (Vitest, 20 dosya) | 143 | 0 |
| **Toplam** | **538** | **0** |

oxlint hata vermiyor, uyarılar var (çoğu effect içinde `setState` ve Fast Refresh önerisi). Güncel sonuçlar
[GitHub Actions](https://github.com/highlvmami/AwakenFit/actions/workflows/ci.yml) sayfasındadır.

## Bilinen Kısıtlar

- Entegrasyon testleri bellek içi veritabanı kullanır. Migration ve sorgu çevirisi yalnızca duman testinde sınanır.
- Tarayıcıda tıklayarak gezen otomatik bir arayüz testi yok. 3D sahneler ve sesler elle denendi.
- Yük testi yapılmadı. Ücretsiz sunucu boşta uyur, ilk istek 30-60 saniye sürebilir.
- Kod kapsamı ölçülmüyor.
