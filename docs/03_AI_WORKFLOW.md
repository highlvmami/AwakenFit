# Yapay Zeka Kullanım ve Hata Günlüğü

## Kullanılan YZ Araçları

| Araç | Kullanım |
| --- | --- |
| Claude (Claude Code) | Kod yazma, test yazma, hata ayıklama, dokümantasyon ve yayın adımları |
| ChatGPT | Fikir alma |

Kod Claude ile yazıldı, ChatGPT'den fikir alındı. Şartname, aşama onayları ve canlı denemelerden gelen geri bildirim
insan tarafından verildi.

Çalışma biçimi: Önce ayrıntılı bir şartname yazıldı ve iş 14 aşamaya bölündü. Araç her aşamanın sonunda durdu, yapılanı
özetledi. Aşama canlı sitede denendi, onay verilince sıradakine geçildi.

**Hız kazandıran yerler:** tekrar eden CRUD uçları, test iskeletleri, migration'lar, çeviri dosyaları.

## Başarılı Prompt Örnekleri

**1. Kuralların yerini baştan belirlemek**

> Tüm oyun formülleri ve denge sayıları (XP eğrisi, stat maliyetleri, hasar formülleri, egzersiz → stat ağırlıkları,
> limitler) Domain katmanında tek yerde ve veritabanından/yapılandırmadan okunabilir olmalı ki admin panelinden
> ayarlanabilsin. Sabit sayıları koda dağıtma.

Sonuç: Formüller `AwakenFit.Domain` altında toplandı. Veritabanı olmadan test edilebiliyorlar ve denge yönetim
panelinden değişiyor.

**2. Hata durumunu isteğin içine yazmak**

> Kullanıcının çevrimdışı kuyruğundaki veri asla kaybolmamalı; yeniden yüklemeden önce kuyruğu korumayı garanti et.

Sonuç: Güncelleyici, sayfayı yenilemeden önce `ensurePersisted()` ile bekleyen yazmaların bitmesini bekliyor. Bu
davranışın testi `src/frontend/src/offline/queue.test.ts` dosyasında.

**3. Bağımlılıkları sınırlamak**

> Gereksiz kütüphane ekleme; eklediğin her bağımlılığın nedenini kısaca belirt. Daha uygun bir alternatif önereceksen
> önce bana sor.

Sonuç: Her paketin gerekçesi [ARCHITECTURE.md](ARCHITECTURE.md) sonundaki tabloda duruyor.

## YZ Hataları ve İnsan Müdahalesi

### Vaka 1: Yeni JSON kolonunun varsayılanı eski kullanıcıları bozacaktı

- **Hata:** Üretilen migration, `Prestiges` JSON kolonuna varsayılan olarak boş metin (`""`) yazdı. Boş metin geçerli
  JSON değildir, var olan kullanıcıların kaydı okunurken hata çıkardı.
- **Neden testte görünmedi:** Testler bellek içi veritabanı kullanıyor ve migration çalıştırmıyor.
- **Düzeltme:** Varsayılan `"[]"` yapıldı (commit `3af916c`). Üretim imajını gerçek PostgreSQL ile çalıştıran duman testi
  de CI'da çalışıyor (`c5a1e97`).

### Vaka 2: Türkçe harflerde büyük/küçük harf karşılaştırması

- **Hata:** Lonca adları `ToUpperInvariant()` ile karşılaştırılıyordu. "Avcıları" ile "AVCILARI" farklı ad sayılıyordu.
- **Tespit:** Lonca testleri başarısız oldu.
- **Düzeltme:** `ı` ve `İ` harfleri karşılaştırmadan önce eşitlendi (`4fe321c`, `Guild.Normalize`).

### Vaka 3: Tarayıcı eski sürümde kaldı

- **Hata:** Yeni aşama yayınlandı ama web sürüm numarası artırılmadı. İstemci güncelleme olduğunu anlamadı ve eski
  arayüzü göstermeye devam etti.
- **Tespit:** Canlı sitede denerken fark edildi.
- **Düzeltme:** Sunucu artık derlemenin ürettiği `version.json` dosyasını okuyup sürümü kendisi duyuruyor (`15c121e`).
  Sürümü her yayında artırmak kural oldu (bkz. `AGENTS.md`).

### Vaka 4: Kullanıcıya uymayan görev

- **Hata:** Günlük görev olarak barfiks öneriliyordu. Barfiks barı olmayan kullanıcı görevi yapamıyordu.
- **Tespit:** Uygulamayı kullanırken fark edildi.
- **Düzeltme:** Şınav görevi öne alındı, barfiks varsayılan olarak kapatıldı (`3f12b61`).

**Çıkardığımız ders:** Testlerin geçmesi yetmiyor. Vaka 1 gerçek veritabanı, Vaka 3 ve 4 ise uygulamayı elle kullanmak
sayesinde görüldü.
