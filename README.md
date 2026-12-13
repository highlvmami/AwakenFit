<h1 align="center">Herkes E rütbesinde başlar.<br/>Orada kalıp kalmamak senin elinde.</h1>

<p align="center"><i>Sistem seni bekliyor, Avcı. Her set bir adım, her antrenman bir seviye.</i></p>

<p align="center">
  <a href="https://awakenfit.onrender.com">Canlı demo</a> ·
  <a href="#ekran-görüntüleri">Ekran görüntüleri</a> ·
  <a href="#mimari">Mimari</a> ·
  <a href="#yol-haritası">Yol haritası</a> ·
  <a href="#kurulum">Kurulum</a>
</p>

---

## AwakenFit nedir?

AwakenFit, gerçek antrenmanlarını bir RPG karakterinin gelişimine çeviren bir spor uygulaması.

Fitness, koşu, bisiklet, halı saha gibi bir antrenmanı kaydettiğinde XP kazanırsın ve seviye atlarsın. Yaptığın hareketler
karakterinin statlarını büyütür. Ağır squat Gücü (STR), uzun koşu Dayanıklılığı (END), esneme Esnekliği (FLX) artırır. Stat
yükseldikçe bir sonraki puan zorlaşır, yani gerçekten çalışmadan güçlenmek mümkün değil.

Uygulama web'de çalışır, Android'de de aynı arayüzü açan bir APK olarak kurulur. Siteye çıkan her güncelleme telefondaki
uygulamaya da kendiliğinden gelir.

Bütün hesaplar sunucuda yapılır. İstemcinin gönderdiği XP'ye güvenilmez, şüpheli kayıtlar incelemeye düşer. Oyun
dengesindeki her sayı yönetim panelinden değiştirilebilir ve her değişiklik denetim kaydına yazılır.

**Canlı sürüm:** https://awakenfit.onrender.com
(Ücretsiz sunucu bir süre kullanılmazsa uyur, ilk açılış 30-50 saniye sürebilir.)

---

## Ekran görüntüleri

<img src="docs/screenshots/home.png" alt="Ana sayfa" />

Bilgisayarda solda avcı paneli durur: canlı 3D karakterin, seviyen, rütben, cüzdanın ve menü. Ana sayfada günün görevleri,
seri, haftanın boss'u, arkadaşların ve son bildirimler bir arada. Uygulama her oturumun başında kısa bir "SİSTEM"
açılış ekranı gösterir, dokununca geçilir.

### Karakter

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/character-editor.png" alt="Karakter düzenleyici" /></td>
    <td width="50%"><img src="docs/screenshots/profile-showcase.png" alt="Profildeki karakter" /></td>
  </tr>
  <tr>
    <td>Vücut tipi, boy, omuz, ten, yüz, saç, sakal, dövme ve yara izleri, kıyafet ve aksesuarlar. Karakter sürükleyerek döner, tekerlekle ya da iki parmakla yakınlaşır.</td>
    <td>Profilde karakter seçtiğin arka plan ve çerçeveyle durur. Etrafındaki aura rütbenin rengindedir.</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/character-outfit.png" alt="Kıyafetler" /></td>
    <td><img src="docs/screenshots/photo-mode.png" alt="Fotoğraf modu" /></td>
  </tr>
  <tr>
    <td>Bazı parçalar kilitli gelir. Seviye, rütbe ya da başarımla açılır, kilidin nasıl açılacağı düğmenin altında yazar.</td>
    <td>Fotoğraf modunda poz, ifade, kamera açısı ve arka plan seçilip paylaşmaya hazır bir görsel alınır.</td>
  </tr>
</table>

<p>
  <img src="docs/screenshots/mobile-onboarding-character.png" alt="İlk girişte karakter" width="24%" />
  <img src="docs/screenshots/mobile-character-editor.png" alt="Mobil düzenleyici" width="24%" />
  <img src="docs/screenshots/mobile-profile-showcase.png" alt="Mobil profil" width="24%" />
</p>

Karakterin görünüşünü antrenman belirler. Güç arttıkça kaslar belirginleşir, dayanıklılık vücuda parıltı verir, çeviklik
hareket ederken hız çizgileri bırakır, zeka ve irade gözleri parlatır. Antrenmandan sonra karakter bir süre terler, rekor
kırınca sevinir, çok yorgunsan omuzları düşer. Bunlar elle ayarlanmaz.

Karakter gerçekçi bir gövde modeliyle çizilir. Erkek ya da kadın gövdesi seçilir, kıyafet ve zırh vücuda oturur, silah ve miğfer
kemiklere takılır. Hazır kostümler (maceracı, çiftçi, takım elbise, kral gibi) seviye ve rütbeyle açılır. Model
yüklenemezse eski basit karakter yedek olarak çalışır.

Üç görünüm kaydedilebilir, telefonda daha hafif bir çizim modu otomatik açılır. Parçaların hepsi yönetim panelinden
eklenip değiştirilebilir.

### Ekipman ve market

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/inventory.png" alt="Envanter" /></td>
    <td width="50%"><img src="docs/screenshots/market.png" alt="Market" /></td>
  </tr>
  <tr>
    <td>Envanterde silah, baş, gövde, eller, bacaklar, ayaklar, yüzük ve kolye yuvaları var. Takılan eşya karakterin
    üstünde görünür, statları ve setleri sayılır. Kozmetikler sadece görünüşü değiştirir. Yoldaş karakterin yanında durur
    ve seninle birlikte seviye atlar.</td>
    <td>Markette her gün yenilenen indirimli bir vitrin ve kalıcı raflar var. Altın antrenmandan, elmas görev ve
    başarımlardan gelir. Gerçek parayla satın alma yok.</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/chest-reveal.png" alt="Sandık açma" /></td>
    <td><img src="docs/screenshots/try-on.png" alt="Deneme" /></td>
  </tr>
  <tr>
    <td>Sandıkların düşme olasılıkları açılmadan önce görünür. Açılırken en iyi düşüşün renginde patlar; nadir eşyada ses ve
    titreşim de büyür. Şans statı nadir düşüş ihtimalini artırır.</td>
    <td>Bir eşyayı almadan önce karakterin üstünde denenip statların nasıl değişeceği görülebilir.</td>
  </tr>
</table>

<p>
  <img src="docs/screenshots/mobile-inventory.png" alt="Mobil envanter" width="24%" />
  <img src="docs/screenshots/mobile-market.png" alt="Mobil market" width="24%" />
</p>

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/collection.png" alt="Koleksiyon" /></td>
    <td width="50%"><img src="docs/screenshots/plan.png" alt="Haftalık plan" /></td>
  </tr>
  <tr>
    <td>Koleksiyon: oyundaki bütün eşyalar, kostümler ve görünüm parçaları. Açtıkların renkli, açmadıkların gri.</td>
    <td>Haftalık plan: antrenman günü sayına göre program önerisi (tüm vücut, üst/alt, 5 günlük split).</td>
  </tr>
</table>

Her eşyanın kendi çizimi vardır. Çizimler koddan üretilir, silah, zırh, yüzük gibi türe ve nadirliğe göre renklenir.

Ekipman +10'a kadar güçlendirilir. Her seviyenin başarı şansı ve maliyeti yazar; başarısız deneme eşyayı bozmaz, sadece
altın ve taş harcar. XP iksiri, seri kalkanı ve toparlanma tonu gibi iksirlerden aynı anda en fazla üçü etkin olabilir.

### Savaş

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/combat.png" alt="Kapılar" /></td>
    <td width="50%"><img src="docs/screenshots/battle-replay.png" alt="Savaş" /></td>
  </tr>
  <tr>
    <td>Kapılar, haftalık boss ve rütbe sınavı</td>
    <td>Savaş sunucuda hesaplanır, burada adım adım oynatılır</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/classes.png" alt="Sınıflar" /></td>
    <td><img src="docs/screenshots/skills.png" alt="Yetenekler" /></td>
  </tr>
  <tr>
    <td>20. seviyede uyanış ve sınıf seçimi</td>
    <td>Yetenek ağacı</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/titles.png" alt="Unvanlar" /></td>
    <td><img src="docs/screenshots/codex.png" alt="Kodeks" /></td>
  </tr>
  <tr>
    <td>Unvanlar</td>
    <td>Kodeks: görülen canavarlar ve toplanan eşyalar</td>
  </tr>
</table>

<p>
  <img src="docs/screenshots/mobile-combat.png" alt="Mobil savaş" width="24%" />
  <img src="docs/screenshots/event-alert.png" alt="Sistem uyarısı" width="48%" />
</p>

<img src="docs/screenshots/dungeons.png" alt="Zindanlar" />

Zindanlar F'den S'ye sınıflara ayrılır. Her zindanda üç dalga ve bir boss var, sınıf başına günlük giriş hakkı sınırlıdır.
Her zindanın kendi sahne çizimi, her canavarın türüne göre çizimi ve rütbe renginde bir ışıltısı vardır. Rütbe amblemleri
yükseldikçe süslenir: C'den kanat, A'dan taç, S'de ışınlar.

Kapılar gerçek antrenmanla açılır: bugün 20 dakika çalışmadan mahzene giremezsin. İçeride savaş otomatik geçer, sonucu
avcının statları, sınıfı, yetenekleri ve yanına aldığı iksirler belirler. Girmeden önce kazanma şansı gösterilir.

Herkes E rütbesinde başlar ve rütbe sadece sınavla yükselir. Sınava girmek için seviye yetmez, son bir haftada düzenli
antrenman da gerekir. Gün içinde ara sıra bir "SİSTEM" uyarısı çıkar: birkaç saat içinde antrenman yaparsan ödül alırsın.

### Sosyal

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/feed.png" alt="Akış" /></td>
    <td width="50%"><img src="docs/screenshots/friends.png" alt="Arkadaşlar" /></td>
  </tr>
  <tr>
    <td>Akış: arkadaşların antrenmanları, rekorları ve başarımları</td>
    <td>Arkadaşlar, davet kodu ve profil QR kodu</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/chat.png" alt="Sohbet" /></td>
    <td><img src="docs/screenshots/compare.png" alt="Karşılaştırma" /></td>
  </tr>
  <tr>
    <td>Sohbet: "yazıyor..." ve "Görüldü" anlık gelir</td>
    <td>Bir arkadaşla stat ve rekor karşılaştırması</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/share-card.png" alt="Paylaşım kartı" /></td>
    <td><img src="docs/screenshots/notification-settings.png" alt="Bildirim ayarları" /></td>
  </tr>
  <tr>
    <td>Seviye, rekor ve rütbe için 1080×1920 paylaşım kartı</td>
    <td>Bildirim türleri, sessiz saatler ve akıllı hatırlatma</td>
  </tr>
</table>

<p>
  <img src="docs/screenshots/mobile-chat.png" alt="Mobil sohbet" width="24%" />
  <img src="docs/screenshots/mobile-feed.png" alt="Mobil akış" width="24%" />
</p>

Arkadaşını kullanıcı adıyla bulabilir, QR kodunu okutabilir ya da davet kodunu gönderebilirsin. Davetle gelen arkadaşın
5. seviyeye ulaşınca ikiniz de ödül alırsınız. Arkadaşların çevrimiçi mi, şu an antrenmanda mı, listede görünür.

Mesajlar sunucuda şifreli saklanır; güvenlik ve moderasyon amacıyla yöneticiler tarafından görüntülenebilir. Bu, kayıt
ekranında ve sohbet ekranında açıkça yazar. Bir yönetici sohbeti ancak gerekçe yazarak açabilir ve bu denetim kaydına geçer.

Bildirimler sistem diliyle gelir: "[UYARI] Serin tehlikede". Akıllı hatırlatma, genelde antrenman yaptığın saatten bir
saat önce gelir. Sessiz saatlerde bildirim gelmez, sabah toplu gelir.

### İlk giriş ve görünüm

<p>
  <img src="docs/screenshots/mobile-onboarding-awaken.png" alt="Uyanış" width="24%" />
  <img src="docs/screenshots/mobile-onboarding-hunter.png" alt="Avcı kaydı" width="24%" />
  <img src="docs/screenshots/mobile-onboarding-system.png" alt="Sistem nasıl çalışır" width="24%" />
  <img src="docs/screenshots/mobile-empty-history.png" alt="Boş geçmiş" width="24%" />
</p>

İlk girişte Sistem seni "Oyuncu" olarak seçer. Sağlık uyarısını onaylarsın, favori sporlarını, birimini ve rengini
seçersin, sonra ilk görevin gelir. Tanıtım istenirse atlanabilir, Görünüm sayfasından tekrar izlenebilir.

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/appearance.png" alt="Görünüm ayarları" /></td>
    <td width="50%"><img src="docs/screenshots/theme-crimson.png" alt="Kızıl Kapı teması" /></td>
  </tr>
  <tr>
    <td>Tema, yazı boyutu, renk körlüğü dostu palet, animasyon, ses ve müzik</td>
    <td>Kızıl Kapı teması</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/theme-shadow.png" alt="Gölge teması" /></td>
    <td><img src="docs/screenshots/skeleton.png" alt="Yükleniyor" /></td>
  </tr>
  <tr>
    <td>Gölge teması</td>
    <td>Veri gelirken iskelet görünüm</td>
  </tr>
</table>

Telefonda sayfayı aşağı çekince yenilenir, geçmişteki bir antrenmanı sola kaydırınca silme açılır (geri alınabilir).

### Görevler ve motivasyon

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/quests.png" alt="Görevler" /></td>
    <td width="50%"><img src="docs/screenshots/daily-bonus.png" alt="Günlük giriş ödülü" /></td>
  </tr>
  <tr>
    <td>Günlük ve haftalık görevler, seri, gizli görevler, dinlenme günü ve uyku</td>
    <td>7 günlük giriş ödülü</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/achievements.png" alt="Başarımlar" /></td>
    <td><img src="docs/screenshots/chains.png" alt="Zincirler" /></td>
  </tr>
  <tr>
    <td>Rozet duvarı: bronz, gümüş, altın madalyalar ve gizli başarımlar</td>
    <td>Spora özel görev zincirleri</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/report.png" alt="Haftalık rapor" /></td>
    <td><img src="docs/screenshots/goals.png" alt="Hedefler" /></td>
  </tr>
  <tr>
    <td>Haftalık rapor ve aktivite takvimi</td>
    <td>Kişisel hedefler ve haftalık yardımcı görevler</td>
  </tr>
</table>

### Profil ve statlar

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/profile.png" alt="Avcı profili" /></td>
    <td width="50%"><img src="docs/screenshots/levelup.png" alt="Seviye atlama" /></td>
  </tr>
  <tr>
    <td>Avcı profili: seviye, HP/MP, 9 stat, detaylı değerler ve stat radarı</td>
    <td>Seviye atlayınca açılan sahne</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/allocate.png" alt="Puan dağıtma" /></td>
    <td><img src="docs/screenshots/stat-detail.png" alt="Stat inceleme" /></td>
  </tr>
  <tr>
    <td>Puan dağıtma: onaylamadan önce etkisini gör, istersen geri al</td>
    <td>İncele: bir statın kaynakları, 30 günlük geçmişi ve +1 puanın etkisi</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/muscle-map.png" alt="Kas haritası" /></td>
    <td><img src="docs/screenshots/workout-reward.png" alt="Antrenman kazanımı" /></td>
  </tr>
  <tr>
    <td>Kas haritası: haftalık yük ve yorgunluk</td>
    <td>Her antrenmanın kazandırdığı XP, stat ilerlemesi ve kırılan rekorlar</td>
  </tr>
</table>

### Antrenman

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/logger.png" alt="Antrenman kaydı" /></td>
    <td width="50%"><img src="docs/screenshots/train.png" alt="Antrenman başlat" /></td>
  </tr>
  <tr>
    <td>Set, tekrar, ağırlık, RPE ve süper setlerle antrenman kaydı</td>
    <td>Spor seçimi, hazır programlar ve son antrenmanı tekrarla</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/history.png" alt="Geçmiş" /></td>
    <td><img src="docs/screenshots/library.png" alt="Hareket kütüphanesi" /></td>
  </tr>
  <tr>
    <td>Geçmiş, silme ve 10 saniyelik geri alma</td>
    <td>Hareket kütüphanesi ve kas grupları</td>
  </tr>
</table>

### Telefonda

<p>
  <img src="docs/screenshots/mobile-quests.png" alt="Mobil görevler" width="24%" />
  <img src="docs/screenshots/mobile-profile.png" alt="Mobil profil" width="24%" />
  <img src="docs/screenshots/mobile-body.png" alt="Mobil kas haritası" width="24%" />
  <img src="docs/screenshots/mobile-train.png" alt="Mobil antrenman" width="24%" />
</p>
<p>
  <img src="docs/screenshots/mobile-swipe.png" alt="Kaydırarak silme" width="24%" />
</p>

### Yönetim paneli

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/admin-balance.png" alt="Oyun dengesi" /></td>
    <td width="50%"><img src="docs/screenshots/admin-user-progress.png" alt="Kullanıcı ilerlemesi" /></td>
  </tr>
  <tr>
    <td>Oyun dengesi: XP eğrisi, stat maliyeti, yorgunluk, hile limitleri</td>
    <td>Kullanıcı ilerlemesini düzenleme, sıfırlama, geçici şifre</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/admin-content.png" alt="Görev içeriği" /></td>
    <td><img src="docs/screenshots/admin-user-quests.png" alt="Kullanıcı görevleri" /></td>
  </tr>
  <tr>
    <td>Görev, başarım, zincir, kombo, mesaj ve kilitleri kod yazmadan ekleme</td>
    <td>Bir kullanıcının görevleri: cezayı kaldır, yeniden çek, altın/elmas gönder</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/admin-content-form.png" alt="İçerik formu" /></td>
    <td><img src="docs/screenshots/admin-interface.png" alt="Arayüz varsayılanları" /></td>
  </tr>
  <tr>
    <td>İçerik düzenleme formu (istenirse JSON)</td>
    <td>Arayüz varsayılanları: tema, ses, tanıtım ve sağlık uyarısı metni</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/admin-economy.png" alt="Ekonomi paneli" /></td>
    <td><img src="docs/screenshots/admin-item-form.png" alt="Eşya formu" /></td>
  </tr>
  <tr>
    <td>Ekonomi: dolaşımdaki altın ve elmas, günlük akış, fiyat çarpanı, güçlendirme olasılıkları</td>
    <td>Eşya, set ve market teklifi ekleme. Kullanıcıya eşya verme ve cüzdan düzeltme Kullanıcılar sayfasında</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/admin-combat.png" alt="Savaş yönetimi" /></td>
    <td><img src="docs/screenshots/admin-gate-form.png" alt="Kapı formu" /></td>
  </tr>
  <tr>
    <td>Savaş: son 14 günün özeti ve denge testi (bir savaşı sunucuda yüzlerce kez oynatır)</td>
    <td>Canavar, kapı, boss, sınıf, yetenek, unvan ve olay ekleme</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/admin-moderation.png" alt="Moderasyon" /></td>
    <td><img src="docs/screenshots/admin-chat-review.png" alt="Sohbet inceleme" /></td>
  </tr>
  <tr>
    <td>Moderasyon: bildirilen mesajlar ve küfür filtresi</td>
    <td>Sohbet inceleme: gerekçe yazılmadan açılmaz, denetim kaydına geçer</td>
  </tr>
</table>

<details>
<summary>Diğer ekranlar</summary>

| | |
|---|---|
| <img src="docs/screenshots/records.png" alt="Kişisel rekorlar" /> | <img src="docs/screenshots/account.png" alt="Hesap ayarları" /> |
| <img src="docs/screenshots/session.png" alt="Seans" /> | <img src="docs/screenshots/plates.png" alt="Plaka hesaplayıcı" /> |
| <img src="docs/screenshots/warmup.png" alt="Isınma" /> | <img src="docs/screenshots/workout-detail.png" alt="Antrenman detayı" /> |
| <img src="docs/screenshots/admin-reviews.png" alt="İnceleme kuyruğu" /> | <img src="docs/screenshots/admin-rules.png" alt="Antrenman kuralları" /> |
| <img src="docs/screenshots/admin-dashboard.png" alt="Yönetim" /> | <img src="docs/screenshots/admin-audit.png" alt="Denetim kaydı" /> |
| <img src="docs/screenshots/admin-character-visuals.png" alt="Karakter ayarları" /> | <img src="docs/screenshots/admin-content-edit.png" alt="İçerik düzenleme" /> |
| <img src="docs/screenshots/admin-motivation-balance.png" alt="Motivasyon dengesi" /> | <img src="docs/screenshots/achievement-detail.png" alt="Başarım detayı" /> |
| <img src="docs/screenshots/mobile-report.png" alt="Mobil rapor" /> | <img src="docs/screenshots/mobile-login.png" alt="Mobil giriş" /> |
| <img src="docs/screenshots/battle-result.png" alt="Savaş sonucu" /> | <img src="docs/screenshots/home-event.png" alt="Ana sayfada olay" /> |
| <img src="docs/screenshots/user-profile.png" alt="Avcı profili" /> | <img src="docs/screenshots/notifications.png" alt="Bildirimler" /> |
| <img src="docs/screenshots/admin-social.png" alt="Sosyal ayarlar" /> | <img src="docs/screenshots/privacy.png" alt="Gizlilik" /> |

</details>

---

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

- **Backend:** ASP.NET Core 8, katmanlı yapı (Domain, Application, Infrastructure, Api). Formüller saf C# ile yazıldı ve
  birim testleriyle korunuyor.
- **Frontend:** React 19, TypeScript, Vite, Tailwind CSS, Zustand, TanStack Query. 3D karakter three.js ve React Three Fiber ile çiziliyor, sadece karakter ekrandayken yükleniyor. Çevrimdışı kayıt için IndexedDB kuyruğu.
- **Gerçek zamanlı:** SignalR (`/hubs/app`) ile sohbet, okundu bilgisi, "yazıyor..." ve çevrimiçi durumu. Veri değiştiren her
  şey yine REST API'den geçer.
- **Bildirimler:** uygulama içi bildirim merkezi, tarayıcıda Web Push, telefonda yerel bildirim.
- **Mobil:** Capacitor ile Android. APK web arayüzünü sunucudan yükler.
- **Veritabanı:** PostgreSQL 16, Entity Framework Core migration'ları. Model değişip migration eklenmezse CI başarısız olur; commit mesajına `[gen-migration:Ad]` yazılırsa CI migration'ı kendisi üretip dala ekler.
- **Yayın:** Render üzerinde Docker web servisi ve PostgreSQL (`render.yaml`).

İlerleme sistemi bir kayıt defteri gibi çalışır. Her antrenmanın ödülü ayrı bir satırda saklanır, toplam XP ve statlar
bu satırların toplamıdır. Geçmiş bir antrenman düzenlenir, silinir veya incelemeden dönerse o günden sonrası baştan
hesaplanır. Böylece günlük XP sınırı, yorgunluk ve rekorlar hep tutarlı kalır.

Ayrıntılar:
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) (mimari kararlar, akışlar, bağımlılıkların nedenleri) ·
[docs/GAME_DESIGN.md](docs/GAME_DESIGN.md) (formüller ve denge tabloları)

---

## Yol haritası

Proje 14 aşamada geliştiriliyor.

| Aşama | İçerik | Durum |
|:-:|---|---|
| 1 | Temel altyapı: giriş, oturumlar, yönetim paneli, denetim kaydı, sürüm ve güncelleme, APK | Tamamlandı |
| 2 | Antrenman kaydı: çoklu spor, programlar, dinlenme sayacı, süper set, RPE, 1RM, çevrimdışı kayıt | Tamamlandı |
| 3 | XP, statlar ve profil: seviye, puan dağıtma, İncele ve radar, rekorlar, yorgunluk, kas haritası, hile koruması | Tamamlandı |
| 4 | Görevler ve motivasyon: günlük ve haftalık görevler, seri, ceza zindanı, gizli görevler, başarımlar, zincirler, hedefler, haftalık rapor | Tamamlandı |
| 5 | Arayüz cilası: ilk giriş rehberi, boş durumlar, erişilebilirlik, temalar, ses | Tamamlandı |
| 6 | 3D karakter: özelleştirme, statlara göre görünüm, aura, fotoğraf modu, profil vitrini | Tamamlandı |
| 7 | Ekipman ve ekonomi: eşyalar, setler, sandıklar, güçlendirme, yoldaşlar, iksirler, market | Tamamlandı |
| 8 | Savaş: kapılar, haftalık boss, rütbe sınavı, uyanış ve sınıflar, yetenekler, unvanlar, kodeks, rastgele olaylar | Tamamlandı |
| 9 | Sosyal: arkadaşlar, davet kodu, QR, karşılaştırma, sohbet, akış, paylaşım kartı, bildirimler | Tamamlandı |
| 10 | Rekabet: lonca ve lonca sohbeti, liderlik tabloları, okul/şehir ligleri, PvP, raid, dünya bossu, meydan okuma, antrenman ortağı, halı saha etiketleme | Tamamlandı |
| 11 | Gelişmiş antrenman: GPS rotası, hava bonusu, kamerayla doğrulama, sesli komut, vücut ölçüleri ve ilerleme fotoğrafları | Tamamlandı |
| 12 | Sezonlar, ücretsiz sezon kartı, etkinlikler ve prestij | Tamamlandı |
| 13 | Yönetim ve operasyon: hedefli ve zamanlanmış duyurular, toplu altın/elmas/eşya gönderimi, askıya alma ve yasaklama, istatistikler, kullanıcı gözünden salt okunur bakış, destek talepleri, günlük yedekleme | Tamamlandı |
| 14 | Son cila: Android ana ekran widget'ı, Google girişinin tamamlanması, veri dışa aktarma ve hesap silme, demo modu, çoklu dil, performans | Tamamlandı |
| 15 | Ek özellikler: haftalık antrenman planı önerisi, yeni eşya/canavar/boss/kapılar, 11 yeni başarım ve profilde rozet vitrini, haftalık özet paylaşım kartı, ayrıntılı kas ve yüz modeli | Tamamlandı |
| 16 | Zindanlar sınıflara ayrıldı (F-S, üç dalga ve boss, günlük giriş hakkı), yeni canavarlar ve yoldaşlar, daha güçlü ve pahalı ekipman kademeleri, çantada karşılaştırma ve filtre, vücut ölçüsü grafiği, gün sayısına göre program önerisi, savaş hızı seviyeye bağlı, emoji yerine çizgi ikonlar | Tamamlandı |
| 17 | Ekipman çizimleri (her nesne için vektör illüstrasyon) ve gerçekçi 3D karakter: kaslı gövde modeli, saç ve sakal parçaları, vücuda oturan kıyafet ve zırh, kemiklere takılan silah ve miğfer. Model yüklenemezse eski basit karakter yedek olarak çalışır. Karakter editöründe erkek ve kadın gövdesi seçilebilir, 11 hazır kostüm seviye ve rütbeyle açılır. Koleksiyon sayfası oyundaki tüm eşyaları, kostümleri ve görünüm parçalarını gösterir; açılanlar renkli, kalanlar gri. Rütbe amblemleri F-S, canavar ve zindan çizimleri, madalya seti, açılış animasyonu, logo, uygulama ikonu ve paylaşım kartında rütbe amblemi eklendi. | Tamamlandı |

---

## Kurulum

Gerekenler: .NET 8 SDK, Node.js 24, PostgreSQL 16. Docker varsa tek komutla da çalışır.

**Docker ile:**

```bash
cp .env.example .env     # şifreleri ve JWT anahtarını düzenle
docker compose up --build
```

Uygulama http://localhost:8080 adresinde açılır.

**Geliştirme ortamında:**

```bash
# Veritabanı
createuser -P awakenfit          # şifre: awakenfit
createdb -O awakenfit awakenfit

# Backend (http://localhost:5080, migration'lar açılışta uygulanır)
cd backend/AwakenFit.Api
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)"
dotnet user-secrets set "Seed:AdminPassword" "Admin12345"
dotnet run

# Frontend (http://localhost:5173)
cd frontend
npm install
npm run dev
```

Gizli anahtarlar repoya girmez, hepsi ortam değişkeniyle verilir (`Jwt__SigningKey`, `DATABASE_URL`,
`Seed__AdminPassword` gibi). Örnekler [.env.example](.env.example) dosyasında.

### Testler

```bash
dotnet test                      # backend: 387 test
cd frontend && npm test          # frontend: 139 test
```

### Demo modu

Giriş ekranındaki "Demoyu dene" düğmesi, hazır verili bir demo hesabına tek dokunuşla girer: altı haftalık antrenman
geçmişi, dağıtılmış statlar, kuşanılmış ekipman, sınıf, kapı savaşları, başarımlar, üç arkadaş ve bir lonca. Hesap ilk
kullanımda (birkaç saniyede) oyunun kendi kurallarıyla üretilir; internete ihtiyaç duymaz, yerel sunucuda da çalışır.

* Açmak için: Yönetim → Özellik bayrakları → `auth.demo`, ya da sunucuda `Demo__Enabled=true` (`.env` içinde `DEMO_ENABLED=true`).
* Sıfırlamak için: Yönetim → Demo → "Sıfırla", ya da tek komut:

```bash
docker compose run --rm api --reset-demo        # Docker
dotnet run --project backend/AwakenFit.Api -- --reset-demo   # geliştirme ortamı
```

Demo hesabında şifre değiştirme, Google bağlama, veri dışa aktarma ve hesap silme kapalıdır.

### Yedekler

Veritabanı her gün yedeklenir ve son 14 gün saklanır (O3). Yönetim panelindeki "Yedekler" ekranı son yedeğin
zamanını gösterir (`GET /api/admin/backups`).

**Docker ile:** `docker compose up` ile gelen `backup` servisi her gün `BACKUP_TIME` saatinde (varsayılan 03:00)
`./backups` klasörüne `awakenfit-<tarih>.dump` yazar. 14 günden eski dosyaları kendisi siler (`BACKUP_KEEP_DAYS`).
Elle yedek almak için:

```bash
docker compose run --rm backup /usr/local/bin/backup.sh
```

**Render gibi barındırılan veritabanlarında:** [Database backup](.github/workflows/db-backup.yml) iş akışı her gece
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

### Android APK

APK, GitHub Actions'ta otomatik derlenir:
[Actions → Android APK](https://github.com/highlvmami/AwakenFit/actions/workflows/android-apk.yml) → son başarılı
çalıştırma → Artifacts → `AwakenFit-<sürüm>-apk`.

Uygulamanın açacağı adres `frontend/app.config.json` içindeki `serverUrl` alanından gelir. İmzalı sürüm için
`ANDROID_KEYSTORE_*` sırlarını ekleyip `apk-v<sürüm>` etiketi göndermek yeterli. Android, kullanıcı onayı olmadan APK
kurulmasına izin vermediği için güncellemede "Yükle" düğmesine bir kez dokunmak gerekiyor.

---

## Proje yapısı

```
backend/
  AwakenFit.Domain/          kurallar ve formüller (saf C#)
  AwakenFit.Application/     servisler ve veri sözleşmeleri
  AwakenFit.Infrastructure/  veritabanı, kimlik, dosyalar
  AwakenFit.Api/             HTTP uçları ve middleware
  AwakenFit.Tests/           birim ve entegrasyon testleri
frontend/
  src/features/              auth, training, progress, admin ...
  src/i18n/                  Türkçe ve İngilizce metinler
  android/                   Capacitor projesi
docs/                        mimari, oyun tasarımı, ekran görüntüleri
```

## Güvenlik

- Şifreler hash'lenir, refresh token'ların yalnızca özeti saklanır ve her kullanımda yenilenir.
- Giriş denemeleri sınırlandırılır, hesap kilitleme ve güvenlik başlıkları açıktır.
- Loglara şifre, token ve e-posta yazılmaz.
- Antrenman fotoğraflarındaki konum ve EXIF bilgisi silinir.
- Yönetici işlemleri silinemeyen denetim kaydına yazılır.
- Sohbet mesajları AES-256-GCM ile şifrelenip saklanır. Anahtar ortam değişkeninden gelir (`Chat__Keys__1`) ve sürümlüdür,
  yani yeni anahtara geçince eski mesajlar okunmaya devam eder. Yöneticiler mesajları görebilir; her açılış gerekçesiyle
  kayda geçer.
- İlerleme fotoğrafları (F2) diske AES-256-GCM ile şifreli yazılır (`Privacy__Keys__1`), EXIF/konum silinir ve sadece sahibi
  görebilir; yönetici paneli bunları açamaz. Hava durumu sorgusu için gönderilen konum saklanmaz.
- Küfür filtresi mesajlarda, biyografide ve kullanıcı adında çalışır. Kelime listesi yönetim panelinden düzenlenir.

AwakenFit tıbbi tavsiye vermez. Ağrı veya rahatsızlık hissedersen antrenmanı bırak.
