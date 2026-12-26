# Yapay Zeka Kodlama Asistanı Kuralları

AwakenFit: antrenmanları RPG ilerlemesine çeviren uygulama. ASP.NET Core 8, React 19 + TypeScript, PostgreSQL 16.

## Klasörler

- `src/backend/AwakenFit.Domain`: varlıklar ve oyun kuralları. Saf C#, dış paket eklenmez.
- `src/backend/AwakenFit.Application`: servisler, DTO'lar, arayüzler.
- `src/backend/AwakenFit.Infrastructure`: EF Core, Identity, şifreleme, tohum verisi.
- `src/backend/AwakenFit.Api`: controller, middleware, SignalR hub.
- `src/frontend`: React arayüzü ve `android/` altında Capacitor kabuğu.
- `tests/AwakenFit.Tests`: backend testleri. Arayüz testleri sınadıkları dosyanın yanında `*.test.ts(x)` olarak durur.

## Kurallar

1. Oyun formülleri ve denge sayıları yalnızca Domain katmanında tanımlanır, yönetim panelinden değiştirilebilir olur.
2. XP, ödül ve savaş sonucu sunucuda hesaplanır. İstemciden gelen sonuca güvenilmez.
3. Her yeni uç nokta ya da kural için en az bir test yazılır. Hata düzeltmesi, hatayı yakalayan testle gelir.
4. Model değişince migration eklenir. Var olan tabloya eklenen JSON kolonunun varsayılanı `"[]"` ya da `"{}"` olur, `""` olmaz.
5. Şifre ve anahtarlar koda yazılmaz, ortam değişkeninden okunur. Yeni değişken `.env.example` dosyasına eklenir.
6. Arayüz metinleri `src/frontend/src/i18n` altındaki `tr.json` ve `en.json` dosyalarına birlikte eklenir.
7. Kullanıcı adı ve lonca adı karşılaştırmalarında Türkçe `ı/İ` harfleri dikkate alınır.
8. Arayüz değişince `src/frontend/package.json` sürümü artırılır. Yoksa açık istemciler güncellenmez.
9. Yönetici işlemleri denetim kaydına yazılır. Loglara şifre, token ve mesaj içeriği yazılmaz.
10. Yeni paket ancak gerekliyse eklenir, gerekçesi `docs/ARCHITECTURE.md` tablosuna yazılır.

## Göndermeden önce

```bash
dotnet test AwakenFit.sln
cd src/frontend && npm run lint && npm test && npm run build
```

Yeni iş `feature/...` dalında yapılır ve CI yeşil olunca pull request ile `main` dalına alınır.
