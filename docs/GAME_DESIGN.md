# AwakenFit — Oyun Tasarımı ve Denge Tabloları

> Bu belge tüm formüllerin ve denge sayılarının tek referansıdır. **Kural:** sayılar koda dağıtılmaz; Domain katmanında
> tek yerde tanımlanır, veritabanından/yapılandırmadan okunur ve admin panelinden ayarlanır.
>
> Durum: **Aşama 7** — 1–7. aşamaların sayıları kodda (Domain) ve yönetim panelinde. Savaş değerleri (bölüm 4) Aşama 8'de kesinleşecek.

## Aşama 1'de yürürlükte olan yapılandırılabilir değerler

| Ayar | Varsayılan | Nerede |
|---|---|---|
| Access token ömrü | 15 dk | `Jwt:AccessTokenMinutes` |
| Refresh token ömrü | 30 gün | `Jwt:RefreshTokenDays` |
| Hatalı giriş limiti / kilit süresi | 5 deneme / 15 dk | `Auth:MaxFailedAccessAttempts`, `Auth:LockoutMinutes` |
| Auth / refresh / hata raporu hız limiti | 10 / 30 / 20 istek/dk/IP | `RateLimits:*` |
| Sürüm yeniden kontrol aralığı | 30 dk | `frontend/src/app/config.ts` |
| Sürüm kuralları | web: sunucu > istemci → yeniden başlat; native: `< min` zorunlu, `< latest` isteğe bağlı | `Domain/Versioning/UpdatePolicy.cs` |
| Özellik bayrağı kademeli açılış | FNV-1a(anahtar:kullanıcı) mod 100 < yüzde | `Domain/FeatureFlags/FeatureFlag.cs` |

## Aşama 2 — Antrenman kuralları (`WorkoutRules`, admin → Antrenman kuralları)

Veritabanında `SystemSettings["workout-rules"]` olarak saklanır, değiştirilince denetim kaydına yazılır.

| Kural | Varsayılan | Aralık |
|---|---|---|
| Maks. antrenman süresi | 600 dk | 10-1440 |
| Antrenman başına egzersiz / egzersiz başına set | 40 / 50 | 1-200 |
| Set başına tekrar / ağırlık / mesafe | 1000 / 600 kg / 300 km | — |
| Geçmiş tarihli kayıt (I8) | 7 gün | 0-60 |
| Günlük fotoğraflı (halı saha) kayıt | 2 | 1-20 (kullanıcının saat dilimindeki güne göre) |
| Bu süreden uzun fotoğraflı seans incelemeye düşer | 240 dk | 10-1440 |
| Fotoğraf boyutu / en uzun kenar / JPEG kalitesi | 12 MB / 1920 px / 80 | — |
| Benzer fotoğraf eşiği (aHash Hamming mesafesi, 0-64) | ≤ 6 | 0-32 |
| Silineni geri yükleme penceresi (M6, arayüz 10 sn sunar) | 24 sa | 1-720 |
| 24 saatte fotoğraf yükleme sınırı | günlük limit × 3 | — |

### Formüller

```
Epley 1RM    = w × (1 + r/30)          (r = 1 ise w)
Brzycki 1RM  = w × 36 / (37 − r)       (r < 37)
Tahmini 1RM  = r ≤ 12 ise iki formülün ortalaması, r > 12 ise yalnız Epley (grafikte antrenman başına en iyi set)
Plakalar     = (hedef − bar) / 2 → büyükten küçüğe açgözlü seçim, kalan fark gösterilir
aHash        = 8×8 gri tonlama, ortalamadan büyük piksel = 1 → 64 bit; mesafe = popcount(a XOR b)
```

## Aşama 2 — Tohum spor ve egzersiz stat ağırlıkları

Ağırlıkların toplamı 1'dir; Aşama 3'te antrenman XP'si bu oranlarda statlara dağıtılır. Hepsi admin panelinden düzenlenir.

| Spor | Ağırlıklar | Spor | Ağırlıklar |
|---|---|---|---|
| Koşu | END 0.7, AGI 0.3 | Yürüyüş | END 0.8, WIL 0.2 |
| Bisiklet | END 0.7, STR 0.2, AGI 0.1 | Yüzme | END 0.6, STR 0.2, FLX 0.2 |
| Yoga | FLX 0.8, WIL 0.2 | HIIT | END 0.5, AGI 0.3, WIL 0.2 |
| İp atlama | END 0.5, AGI 0.4, PRE 0.1 | Futbol / Halı saha 📷 | END 0.4, AGI 0.4, PRE 0.1, CHA 0.1 |
| Basketbol | AGI 0.4, END 0.3, PRE 0.2, CHA 0.1 | Voleybol | AGI 0.4, PRE 0.3, END 0.2, CHA 0.1 |
| Tenis | AGI 0.4, PRE 0.3, END 0.3 | Masa tenisi | PRE 0.5, AGI 0.4, INT 0.1 |
| Boks | STR 0.3, AGI 0.3, END 0.3, WIL 0.1 | Fitness | egzersizlerden gelir |

| Egzersiz | Ağırlıklar | Egzersiz | Ağırlıklar |
|---|---|---|---|
| Bench press, eğimli dumbbell press, dips, barbell row, barfiks, leg press, hip thrust | STR 0.8, END 0.2 | Omuz press, squat | STR 0.8, END 0.1, WIL 0.1 |
| Deadlift | STR 0.9, WIL 0.1 | Romanian deadlift | STR 0.7, FLX 0.3 |
| Şınav, triceps pushdown, lat pulldown, dumbbell curl | STR 0.7, END 0.3 | Yana açış, baldır kaldırma | STR 0.6, END 0.4 |
| Face pull | STR 0.5, END 0.3, FLX 0.2 | Lunge | STR 0.5, AGI 0.3, END 0.2 |
| Goblet squat, kalça köprüsü | STR 0.6, FLX 0.2, END 0.2 | Vücut ağırlığı squat | STR 0.4, END 0.4, FLX 0.2 |
| Plank | END 0.5, STR 0.3, WIL 0.2 | Mekik | STR 0.5, END 0.5 |
| Asılı bacak kaldırma | STR 0.6, END 0.2, WIL 0.2 | Burpee | END 0.6, AGI 0.3, WIL 0.1 |
| Mountain climber | END 0.5, AGI 0.5 | Kürek makinesi | END 0.8, STR 0.2 |

## 1. Statlar (Aşama 3)

| Kod | Stat | 1 puan başına etki |
|---|---|---|
| STR | Güç | +2 fiziksel hasar, +1 max HP |
| END | Dayanıklılık | +10 max HP, +%0,3 hasar azaltma |
| AGI | Çeviklik | +%0,3 dodge, +%0,5 saldırı hızı |
| PRE | İsabet | +%0,4 hit rate, +%1 kritik hasar |
| FLX | Esneklik | +0,5 HP yenilenme/tur, +%1 debuff direnci |
| INT | Zeka | +5 max MP, +1,5 yetenek hasarı |
| WIL | İrade | +1 MP yenilenme/tur, +%1 seri koruma şansı |
| CHA | Karizma | +%0,5 market indirimi, +%1 görev ödülü |
| LUK | Şans | +%0,2 kritik şansı, +%0,5 ganimet şansı |

**Üst sınırlar:** dodge %60, kritik şansı %75, market indirimi %30, hasar azaltma %70, hit rate %99.

## 2. Türetilmiş değerler (Aşama 3)

```
MaxHP         = 100 + END×10 + STR×1 + Seviye×5 + ekipman
MaxMP         = 50  + INT×5 + Seviye×2 + ekipman
FizikselHasar = 10  + STR×2 + silah hasarı
YetenekHasarı = INT×1.5 + yetenek taban hasarı
Savunma       = END×0.5 + zırh
HitRate       = %85 + PRE×%0.4      (üst sınır %99)
DodgeRate     = %5  + AGI×%0.3      (üst sınır %60)
KritikŞans    = %5  + LUK×%0.2      (üst sınır %75)
KritikHasar   = %150 + PRE×%1
SaldırıHızı   = 1.0 + AGI×0.005
```

## 3. İlerleme (Aşama 3)

Bütün katsayılar `GameBalance` ayarında durur ve **Yönetim → Oyun dengesi** ekranından değiştirilir. Aşağıdakiler
varsayılan değerlerdir.

### Seviye ve XP

```
XpToNext(L)   = 100 × L^1.5          (Seviye 1→2: 100 XP, 4→5: 800 XP)
XP            = antrenman puanı × 5, günlük üst sınır 1500 XP
Seviye başına +5 serbest stat puanı
```

Günlük sınır aşılırsa stat ilerlemesi de aynı oranda kısılır. Böylece tek günde aşırı yüklenmek ödüllendirilmez.

### Antrenman puanı

| Kaynak | Formül |
|---|---|
| Ağırlıklı set | `1 + tekrar × 0.1 + kg × tekrar × 0.001` |
| Vücut ağırlığı seti | `1 + tekrar × 0.12` |
| Süreli set | `1 + saniye / 30` |
| Mesafe + süre seti | `1 + dakika × 0.8 + km × 0.5` |
| Isınma seti | yukarıdakinin × 0.3 |
| RPE çarpanı | `0.8 + 0.04 × RPE` (RPE yoksa 1) |
| Seans (koşu, halı saha vb.) | `dakika × yoğunluk + km × 0.5`, yoğunluk: Kolay 0.6, Orta 1.0, Zor 1.4 |

Puan, hareketin stat ağırlıklarına göre statlara dağıtılır (bkz. §5). Statın kendisi ilerleme biriktikçe artar:

```
Maliyet(n) = 10 × 1.08^n     (n = statın antrenmandan gelen değeri, üst sınır 999)
```

### Bonuslar

| Bonus | Değer |
|---|---|
| Isınma yapıldı / soğuma yapıldı | her biri +10 XP ve INT, FLX'e +2 ilerleme |
| Kişisel rekor (B5) | rekor başına +25 XP, antrenman başına en fazla 3. İlk kayıt rekor değil, başlangıç değeridir |
| Dinlenme sonrası | en az bir gün ara verip 3 gün içinde dönersen XP × 1.1 |
| Seri (Aşama 4) | XP × (1 + min(0.20, (seri − 1) × 0.02)), serinin her gününün ilk antrenmanı WIL'e +0.5 |
| Şafak / gece (I12) | 06:00'dan önce veya 23:00'ten sonra başlayan antrenman +10 XP ve WIL'e +1 |
| Durum etkileri (J3) | Dinlenmiş × 1.05, Yorgun × 0.95 (bkz. §7) |

Aşama 4 ile XP formülü: `puan × 5 × yorgunluk × dinlenme × seri × etkiler + bonuslar`, sonra günlük sınır.

Takip edilen rekorlar: en ağır kilo, tahmini 1RM, en çok tekrar, en uzun süre, en uzun mesafe, en hızlı tempo, en uzun seans.

### Yorgunluk (B6)

```
Kas yorgunluğu   += puan × 3 (yardımcı kaslar × 0.5, seans sporları × 1.5)
Yarılanma ömrü    = 24 saat, son 7 gün hesaba katılır
XP çarpanı        = 1 − yorgunluk / 200     (0.5 ile 1 arasında)
```

Aynı kası üst üste çalıştırmak daha az XP verir, dinlenen kas tam XP verir. Kas haritası bu değerleri gösterir.

### Puan dağıtma ve sıfırlama

* Serbest puanlar onaylanana kadar önizlenir ve geri alınabilir, onaydan sonra kalıcıdır.
* Antrenmandan gelen statlar ile dağıtılan statlar ayrı tutulur.
* Kullanıcı ilerlemesini sıfırlayabilir: yalnızca oyun ilerlemesi (geçmiş kalır) veya her şey.
* Bir antrenman düzenlenir, silinir, geri yüklenir veya incelemeden dönerse o günden itibaren ödüller yeniden hesaplanır.

## 4. Savaş (Aşama 8)

Formüller için bkz. §11. Kısa özet:

```
İsabet olasılığı = clamp(Saldıran.HitRate − Savunan.DodgeRate, MinHit %5, MaxHit %95)
Taban hasar      = Saldıran.FizikselHasar × rastgele(0.9, 1.1)
Kritik ise       × Saldıran.KritikHasar
Nihai hasar      = max(1, Taban × (1 − Savunan.HasarAzaltma) − Savunan.Savunma × 0.5)
```

## 5. Örnek egzersiz → stat ağırlıkları (Aşama 2–3, admin panelinden düzenlenir)

| Egzersiz | Ağırlıklar |
|---|---|
| Şınav | STR 0.7, END 0.3 |
| Koşu | END 0.7, AGI 0.3 |
| Yoga | FLX 0.8, WIL 0.2 |
| Halı saha | END 0.4, AGI 0.4, PRE 0.1, CHA 0.1 |

## 6. Hile önleme limitleri (Aşama 3, B7)

Şüpheli bir antrenman reddedilmez, **incelemeye düşer** ve XP'si onaylanana kadar bekler.

| Kontrol | Varsayılan | Sebep kodu |
|---|---|---|
| Spora göre azami hız | koşu 25, yürüyüş 10, bisiklet 70, yüzme 8, futbol/halı saha 36 km/sa (tanımsızsa 40) | `impossible-speed` |
| Hareket başına günlük sınır | 2000 tekrar veya 60 set | `daily-limit` |
| Ani sıçrama | önceki en iyi değerin 1.5 katı (en az 3 geçmiş seans varsa) | `sudden-jump` |

Sporların azami hızı **Yönetim → Sporlar**, diğer eşikler **Yönetim → Oyun dengesi** ekranından değiştirilir.

## 7. Görevler ve motivasyon (Aşama 4)

Sayılar `MotivationBalance` ayarındadır (**Yönetim → Motivasyon dengesi**). Görev, başarım, zincir, kombo, sistem mesajı
ve seviye kilidi tanımları ise veridir (**Yönetim → Görev içeriği**). Kod değiştirmeden eklenip kapatılabilir.

### Görev ölçütleri

Her görev, başarım ve zincir adımı bir ölçüt ve isteğe bağlı bir filtreyle tanımlanır.

* **Ölçütler:** Workouts, Minutes, Reps, Sets, VolumeKg, DistanceKm, DistinctSports, Routines, Xp, DawnWorkouts,
  NightWorkouts, Records, BestSetReps, BestDistanceKm, BestWeightKg, ActiveDays, CurrentStreak, LongestStreak, Level,
  PenaltiesCleared, QuestsCompleted, CombosDone.
* **Filtre:** spor, egzersiz, kas veya kategori.

Sayılan antrenmanlar dikkate alınır. İncelemede bekleyen ya da reddedilen antrenmanlar sayılmaz.

### Günlük ve haftalık görevler (A1)

* Her gün 3 günlük görev seçilir. Seviye 2'den itibaren her hafta (pazartesi başlar) 3 haftalık görev seçilir. Seçim,
  kullanıcı ve güne bağlı sabit bir rastgelelikle `weight` ağırlığına göre yapılır. Aynı gün hep aynı görevler gelir.
* Belli bir egzersize veya spora bağlı görev, normalde yalnızca son 30 günde o egzersizi yapan kullanıcıya çıkar.
  `alwaysOffered` işaretli görevler herkese çıkar. Şınav görevi böyledir ve ağırlığı 25'tir, yani sık gelir. Barfiks
  görevi barfiks barı gerektirdiği için varsayılan olarak kapalıdır. Yönetim panelinden açılabilir.
* Hedef şöyle hesaplanır: `clamp(baseTarget + targetPerLevel × (seviye − 1), minTarget, maxTarget) × zorluk`. 10 ve
  üzeri hedefler 5'in katına yuvarlanır.
* Hedef, görev oluşurken dondurulur. Görev, dönemi bitene kadar geri alınabilir. Örneğin antrenman silinirse tamamlanma
  da geri gider. Dönem kapanınca sonuç kalıcıdır.

### Dinamik zorluk (H10)

Her gün sonunda dünkü günlük görevlere bakılır:

| Durum | Değişim |
|---|---|
| Tamamlama oranı ≥ 0.8 ve ortalama RPE < 8.5 | zorluk + 0.05 |
| Tamamlama oranı < 0.34 | zorluk − 0.10 |
| Sınırlar | 0.5 – 2.0 |

### Ceza zindanı (A2)

* **Kural** (varsayılan, yönetimden değişir): Bir gün hiçbir günlük görev tamamlanmazsa ertesi gün ceza zindanı açılır.
  Diğer seçenekler "bir görev bile eksikse" ve "hiç antrenman yoksa".
* **Dinlenme günü:** Haftada 1 dinlenme günü ilan edilebilir. O gün ceza açılmaz ve seri bozulmaz.
* **Görev:** `15 × (1 + 0.02 × (seviye − 1))` dakika antrenman, 5'e yuvarlanır. Görev en fazla 3 gün açık kalır.
* **Bedel:** Açık kaldığı sürece bütün statlar × 0.95 olur. Temizleyince +40 XP ve WIL +3 verilir.

### Seri (C3)

* **Seri:** Arka arkaya sayılan antrenman yapılan yerel günlerin sayısıdır. Dinlenme günü seriyi korur ama uzatmaz.
* **Koruma:** WIL'in "seri koruma" şansı kaçırılan bir günü kurtarabilir.
* **Kilometre taşları:** 7, 30 ve 100 gün (ödüller ayarda).

### Günlük giriş ödülü

7 günlük takvim. Bir gün kaçırılırsa 1. günden başlar. Varsayılan değerler +20…+80 XP, 20…120 altın, LUK +1…+3 ve 7.
günde 3 elmastır.

### Gizli görevler (A10)

Koşulları gizlidir, sadece bir ipucu gösterilir. Örnekler: şafak antrenmanı, gece antrenmanı, bir günde 10+ km,
100 şınav, uzun seri. Pencereleri gün, hafta veya tüm zamandır. Tamamlanınca adı ve ödülü açılır.

### Başarımlar (H6)

* Her başarımın Bronz, Gümüş ve Altın kademesi vardır, eşikler artan sıradadır. Varsayılan ödüller kabaca 50 XP,
  200 XP + 2 elmas ve 600 XP + 10 elmas + 1 bonus puandır.
* Gizli başarımlar kazanılana kadar "???" görünür.
* Seviye tabanlı başarımlar, kazanılan XP yeni bir seviye açabildiği için en fazla 3 turda değerlendirilir.

### Görev zincirleri (H8)

Spora özel adımlardır ve sırayla açılır. Her adımın ödülü bir kez verilir. Örnekler: Koşucu Yolu (3 → 5 → 10 → 21 km),
Barfiks Yolu, Şınav Yolu, Bisikletçi Yolu, Saha Efsanesi. Zincirler seviye 2'de açılır.

### Kişisel hedefler (F5)

* Aynı anda en fazla 3 aktif hedef olabilir, son tarih en fazla 365 gün sonrası olabilir.
* Her aktif hedef için haftalık bir yardımcı görev oluşur. Hedef: kalan miktar ÷ kalan hafta.
* Hedef tamamlanınca ödül verilir, süresi dolarsa "Süresi doldu" olarak kapanır.

### Kombolar (J1)

Aynı gün belirli sayıda farklı spor veya belirli kategoriler yapılırsa kombo ödülü verilir. Örnek: kuvvet ve kardiyo
aynı gün. Her kombo günde bir kez verilir.

### Durum etkileri (J3)

| Etki | Koşul | Etki |
|---|---|---|
| Dinlenmiş | dün gece ≥ 7 saat uyku | XP × 1.05 (o gün) |
| Yorgun | < 5 saat uyku | XP × 0.95 (o gün) |
| Bitkin | ortalama kas yorgunluğu ≥ 60 | hasar × 0.9 (Aşama 8 savaşında) |
| Ceza | ceza zindanı açık | statlar × 0.95 |
| Seri ateşi | seri ≥ 7 gün | seri XP bonusu gösterilir |

### Sistem mesajı (H4) ve seviye kilitleri (J8)

* **Sistem mesajı:** Her gün ağırlıklı rastgele bir "[SİSTEM]" mesajı gösterilir. Tarihli mesajlar sadece o gün çıkar.
* **Seviye kilitleri:**

| Özellik | Açıldığı seviye |
|---|---|
| Haftalık görevler, zincirler | 2 |
| Gizli görevler | 3 |
| Market | 5 |
| Lonca | 8 |
| Kapılar | 10 |
| PvP | 15 |
| Uyanış | 20 |

### Para birimleri (E1)

Altın ve elmas Aşama 4'ten itibaren görev ve başarım ödüllerinden birikir. Harcama market ile birlikte Aşama 7'de açılır.

## 8. Arayüz varsayılanları (Aşama 5)

**Yönetim → Arayüz** ekranından değişir. Kullanıcı kendi seçimini yaptıysa onunki geçerlidir.

| Ayar | Varsayılan | Seçenekler |
|---|---|---|
| Tema | Sistem (mavi) | Sistem, Kızıl Kapı, Gölge, Zümrüt |
| Yazı boyutu | Normal | Normal, Büyük (%112,5), Çok büyük (%125) |
| Renk paleti | Varsayılan | Varsayılan, renk körlüğü dostu |
| Animasyonlar | Cihaz ayarına uy | Cihaza uy, azalt, tam |
| Ses efektleri | Açık, %60 | 0-100 |
| Arka plan müziği | Kapalı, %30 | 0-100 |
| İlk giriş tanıtımı | Açık | Açık, kapalı (sağlık uyarısı her durumda gösterilir) |

Ses efektleri: tıklama, pencere açılışı, bildirim, başarı, uyarı, tehlike, görev tamamlama, rekor ve seviye atlama.
Müzik dört akorluk (Am, F, G, E) yavaş bir döngüdür, her akor 8 saniye sürer.

## 9. Karakter (Aşama 6)

### Statlara göre görünüm (H2)

Görünüş hesabı sunucuda yapılır, istemci sadece çizer. Her değer 0 ile 1 arasındadır. Eşikler **Yönetim → Karakter**
ekranından değişir.

| Görsel | Kaynak | Tam değer |
|---|---|---|
| Kas belirginliği | STR | 60 STR'de tam |
| Vücut parıltısı | END | 60 END'de tam |
| Hız çizgileri | AGI | 10 AGI'de başlar, 60'ta tam |
| Göz parlaması | INT + WIL | toplam 80'de tam |

### Ruh hali ve animasyonlar (K1)

| Durum | Ne zaman | Görünüş |
|---|---|---|
| Sevinç | Son 6 saatte rekor kırıldıysa | Kollar havada, zıplama |
| Yorgun | En yorgun kas grubu %70 ve üstündeyse | Omuzlar düşük, öne eğik, yavaş nefes |
| Ter | Antrenman bittikten sonra 2 saat | Alından damlayan ter |
| Bekleme | Diğer durumlar | Hafif nefes ve sallanma |

### Rütbe aurası (K2)

Rütbe sınavları Aşama 8'de gelene kadar rütbe seviyeden hesaplanır.

| Rütbe | Seviye | Aura |
|---|---|---|
| E | 1 | Gri `#9ca3af` |
| D | 10 | Yeşil `#22c55e` |
| C | 20 | Mavi `#3b82f6` |
| B | 35 | Mor `#a855f7` |
| A | 50 | Kırmızı `#ef4444` |
| S | 70 | Mor-siyah `#4c1d95`, içinde koyu çekirdek |

### Parçalar ve kilitler

Saç, sakal, göz, kaş, burun, ağız, dövme ve yara izleri, baş, gövde, eller, bacaklar, ayaklar, aksesuarlar, pozlar,
ifadeler, profil arka planları (K7) ve çerçeveler (K7) aynı içerik sistemiyle tanımlanır (**Görev içeriği → Karakter
parçaları**). Bir parçanın kilidi şunlardan biri olabilir:

| Kilit | Örnek |
|---|---|
| Yok | Varsayılan kıyafetler |
| Seviye | Mohikan saç (5), Zırh (15) |
| Başarım | Demir eldiven (Demir Yiyen), Zafer pozu (Rekor Kırıcı), Altın çerçeve (Çok Yönlü) |
| Rütbe | Avcı miğferi (C), Gölge pelerini (A), Taht arka planı (S) |
| Prestij | Aşama 12 |
| Etkinlik | Aşama 12'ye kadar kapalı |

Kilit sunucuda kontrol edilir. Kullanıcının zaten giydiği bir parça sonradan kilitlenirse üstünde kalır.
Dövme/yara ve aksesuar için en fazla 3'er parça seçilir. Kayıtlı görünüm yuvası varsayılan 3'tür (yönetimden 3-10).

## 10. Ekipman ve ekonomi (Aşama 7)

Bütün sayılar `EconomyBalance` (Yönetim → Ekonomi) ve içerik tablolarında (Görev içeriği → Eşyalar / Setler / Market
teklifleri) durur.

### Para birimleri (E1)

| Birim | Nereden gelir | Nereye gider |
|---|---|---|
| Altın 🪙 | Antrenman (son XP × `GoldPerXp`, varsayılan 0,2), görevler, sandıklar, eşya satışı | Market, güçlendirme |
| Elmas 💎 | Başarımlar, zincirler, seri ödülleri, nadir sandıklar | Nadir market teklifleri |

Gerçek parayla satın alma yoktur. Cüzdan bir kayıt defteridir: ödüller + antrenman altını + harcama ve satış satırları.
Yönetici düzeltmeleri de defterde ayrı satır olarak durur ve denetim kaydına yazılır.

### Eşyalar (C1, C4, C5)

| Tür | Not |
|---|---|
| Ekipman | Silah, baş, gövde, eller, bacaklar, ayaklar, yüzük, kolye. Stat ve bonusları sadece takılıyken sayılır. |
| Kozmetik | Aynı yuvaların görünüşünü değiştirir, stat vermez. Altındaki ekipman stat vermeye devam eder. |
| Tüketilebilir | XP iksiri, seri kalkanı, toparlanma tonu (+ savaşta kullanılacak HP/MP iksirleri). |
| Malzeme | Güçlendirme taşı. |
| Sandık | Düşüş tablosu olan eşya (C2). |
| Yoldaş | Karakterin yanında durur, alındığı andan sonra kazanılan XP ile seviye atlar. |

Nadirlik: Sıradan, Nadir, Epik, Efsanevi, Mitik. Renkleri sırasıyla gri, mavi, mor, turuncu, kırmızı (J9).

Yoldaş bonusu: `min(MaxBonus, floor(seviye × PerLevel))`. Varsayılan `PerLevel` 0,2.

### Setler (K3)

Aynı setten giyilen parça sayısı bir kademeye ulaşınca o kademenin bonusu açılır (örnek Çırak seti: 2 parça Maks. HP +20,
4 parça Güç +2 ve Dayanıklılık +2). Kozmetikler set sayısına girmez.

### Güçlendirme (C3)

| Hedef | +1 | +2 | +3 | +4 | +5 | +6 | +7 | +8 | +9 | +10 |
|---|---|---|---|---|---|---|---|---|---|---|
| Şans % | 100 | 100 | 95 | 90 | 80 | 70 | 60 | 50 | 40 | 30 |
| Taş | 1 | 1 | 1 | 2 | 2 | 3 | 3 | 4 | 5 | 6 |

* Altın = `EnhanceGoldBase (50) × nadirlik çarpanı × hedef seviye`. Nadirlik çarpanları 1 / 1,5 / 2,5 / 4 / 6.
* Her seviye eşyanın kendi stat ve bonuslarını %10 artırır (stat yukarı yuvarlanır).
* Başarısız deneme eşyayı bozmaz ve seviyesini düşürmez; altın ve taş harcanır. Şans oyuncuya aynen gösterilir.

### Sandıklar (C2)

Her çekilişte bir eşya ağırlığa göre seçilir. Şans statından gelen `lootChance` nadir eşyaların ağırlığını artırır:

`ağırlık × (1 + lootChance% / 100 × nadirlik sırası × LuckRarityFactor)`

Sıradan eşyaların ağırlığı değişmez (sıra 0), mitik eşyalar en çok kazanır. Olasılıklar sandık açılmadan önce bu
formülle hesaplanıp gösterilir. Varsayılan sandıklar: Tahta (1 çekiliş, 20–60 altın), Demir (2 çekiliş, 60–150 altın,
0–2 elmas), Altın (3 çekiliş, 150–400 altın, 2–6 elmas). Seri ödülleri 7/30/100. günde tahta/demir/altın sandık,
giriş ödülünün 7. günü demir sandık verir.

### Market (E2)

* Fiyat = `taban × PriceMultiplier × (vitrindeyse 1 − RotationDiscount) × (1 − karizma indirimi)`, en az 1.
* Günün vitrini: `Rotation` teklifleri arasından tarihe göre sabit bir tohumla ağırlıklı seçilir, `RotationSize` (4)
  tane, %25 indirimli. Vitrin kullanıcının saat diliminde gece yarısı yenilenir. Vitrin tekliflerinin günlük limiti 1'dir.
* Satış fiyatı = `floor(değer × SellRatio (0,3)) × adet`.
* Fiyat çarpanı enflasyon kontrolü içindir: ekonomi panelindeki haftalık altın artışı %25'i geçerse uyarı çıkar.

### İksirler ve etkiler (J4)

| Eşya | Etki | Süre |
|---|---|---|
| Küçük XP iksiri | XP ×1,25 | 4 saat |
| XP iksiri | XP ×1,5 | 6 saat |
| Seri kalkanı | Kullanıldığı günün bir öncesinden süre sonuna kadarki ilk kaçırılan günü kurtarır | 72 saat |
| Toparlanma tonu | Biriken kas yorgunluğunu %40 azaltır | Anında |
| HP / MP iksiri | Savaşta canı veya manası azalınca otomatik içilir | Anında |

Aynı anda en fazla `MaxActiveEffects` (3) süreli etki olabilir, aynı türden ikinci bir etki üst üste binmez. XP iksiri
yalnızca etki penceresi içinde başlayan antrenmanlara uygulanır.

## 11. Savaş ve Solo Leveling sistemleri (Aşama 8)

Bütün sayılar `CombatBalance` (Yönetim → Savaş) ve içerik tablolarında (Görev içeriği → Canavar / Kapı / Boss / Sınıf /
Yetenek / Unvan / Olay) durur.

### Savaş motoru

* Savaş tamamen sunucuda ve otomatik oynanır. Her tikte herkesin hamle göstergesi saldırı hızı kadar dolar, dolan hamle
  yapar.
* Avcının hamle sırası: canı düşükse önce HP iksiri, sonra iyileştirme yeteneği; MP hiçbir yeteneğe yetmiyorsa MP
  iksiri; sonra hazır (bekleme süresi bitmiş, MP'si yeten) en güçlü saldırı yeteneği; hiçbiri yoksa normal saldırı.
* Yetenek gücü = `taban + seviye başı artış × (seviye − 1) + yetenek hasarı × SkillScale + fiziksel hasar × PhysicalScale`.
  Can emen yetenekler verdiği hasarın yarısı kadar can doldurur.
* Avcının her hamlesinden sonra HP ve MP yenilenir (FLX ve WIL'den gelir).
* Canı `EnrageBelow` (varsayılan %30) altına düşen boss öfkelenir, hasarı `EnrageMultiplier` ile çarpılır.
* "Canı düşük" = `PotionBelow` (%35) altı. En güçlü iksirler önce içilir, savaş başına en çok
  `MaxPotionsPerBattle` (3). Sadece içilen iksirler envanterden düşer (J4).
* Tohum (seed) savaş kaydında saklanır, aynı tohumla savaş aynen tekrar oynatılır. `MaxTurns` (300) aşılırsa yenilgi.

### Kapılar (A3)

| Kapı | Rütbe | Min. seviye | Açılma koşulu | Ödül |
|---|---|---|---|---|
| Goblin mağarası | E | 1 | Bugün 1 antrenman | 40 XP, 60 altın (günde 2 kez) |
| Unutulmuş mahzen | E | 5 | Bugün 20 dk | 60 XP, 90 altın, HP iksiri |
| Sisli bataklık | D | 10 | Bugün 1 antrenman | 100 XP, 150 altın, tahta sandık |
| Buzul geçidi | C | 20 | Bugün 30 dk | 180 XP, 260 altın, 2 güçlendirme taşı |
| Ork kalesi | C | 28 | Son 2 günde 2 antrenman | 240 XP, 320 altın, demir sandık |
| Batık tapınak | B | 35 | Bugün 45 dk | 350 XP, 500 altın, demir sandık |
| Karınca kovanı | A | 50 | Bugün 60 dk | 600 XP, 900 altın, altın sandık |
| Uçurum kapısı | S | 70 | Bugün 75 dk | 1000 XP, 1500 altın, 5 elmas, altın sandık |

* Kapıya girmek için rütbe ve seviye yetmeli, antrenman koşulu sağlanmış olmalı. Kapı dalgalardan oluşur.
* Ödül günde `DailyClears` kez alınır. Kaybedince günde `GateExtraAttempts` (2) ek deneme hakkı vardır.
* Kazanma olasılığı girmeden önce gösterilir (aynı avcıyla 40 savaşlık simülasyon).

### Haftalık boss (A4)

* Her hafta havuzdan (ork savaş lordu, buz devi, bataklık hidrası, gölge şövalye) hafta numarasına göre biri seçilir.
* Her boss'un kendi rütbesi ve en düşük seviyesi var. Bu hafta en az bir antrenman gerekir (`BossNeedsWorkoutThisWeek`).
* Günde `BossAttemptsPerDay` (3) deneme. Haftada bir kez yenilir, yenince ödül + `SkillPointsPerBossWin` (1) yetenek puanı.

### Rütbe sınavı (A5)

Herkes E rütbesinde başlar. Rütbe seviyeyle değil, sınavla yükselir.

| Sınav | Min. seviye | Son 7 günde | Ödül |
|---|---|---|---|
| D | 10 | 3 antrenman | 200 XP, 300 altın, 5 elmas |
| C | 20 | 4 antrenman | 400 XP, 600 altın, 10 elmas |
| B | 35 | 240 dk | 600 XP, 1200 altın, 20 elmas |
| A | 50 | 5 antrenman | 800 XP, 2500 altın, 40 elmas |
| S | 70 | 420 dk | 1000 XP, 5000 altın, 80 elmas |

Koşullar sağlanınca sınav muhafızıyla savaşılır, günde `ExamAttemptsPerDay` (1) deneme. Geçince rütbe bir yükselir ve
`SkillPointsPerRank` (2) yetenek puanı gelir. Rütbe karakterin aura rengini de belirler.

### Uyanış ve sınıflar (A6)

`AwakeningLevel` (20) seviyesinde sınıf seçilir. Statlarına en uygun sınıf "Önerilen" diye işaretlenir (uyum =
sınıfın ana statlarının ortalaması). Sınıf değiştirmek `ClassChangeDiamonds` (50) elmas tutar ve eski sınıfın
yeteneklerini sıfırlar (puanlar geri gelir).

| Sınıf | Stat | Bonus |
|---|---|---|
| Savaşçı | STR +5, END +3 | Fiziksel hasar +5, Maks. HP +30 |
| Tank | END +6, STR +2 | Savunma +5, Hasar azaltma +5, Maks. HP +80 |
| Suikastçı | AGI +5, PRE +3, LUK +2 | Kritik şansı +5, Kaçınma +3, Saldırı hızı +0,1 |
| Büyücü | INT +6, WIL +2 | Yetenek hasarı +10, Maks. MP +40, MP yenilenme +2 |
| Nişancı | PRE +5, AGI +3 | İsabet +5, Kritik hasar +20 |
| Şifacı | WIL +4, FLX +4 | HP yenilenme +4, Maks. HP +40, MP yenilenme +1 |

Sınıf statları ve bonusları her yerde geçerlidir (profil statlarında "Sınıf" kaynağı olarak görünür).

### Yetenek ağacı (A7)

* Yetenek puanı: her `LevelsPerSkillPoint` (2) seviyede 1 + her rütbe için 2 + her boss zaferi için 1.
* 22 yetenek: genel ve sınıfa özel, aktif (hasar / iyileştirme) ve pasif (stat veya bonus). Her yeteneğin kademesi,
  ön koşulu, en yüksek seviyesi ve seviye başına artışı vardır.
* En çok `MaxEquippedSkills` (4) aktif yetenek takılır, sırası savaşta deneme sırasıdır.

### Unvanlar (A9)

14 unvan. Rütbe unvanları (D–S avcı), "Uyanmış", "Boss avcısı", "Koleksiyoncu" ve antrenmandan açılanlar (sabah kuşu,
gece kuşu, şınav kralı, yol koşucusu, kırılmaz, raid gazisi). Aynı anda bir unvan takılır, unvanın stat ve bonusu
her yerde geçerlidir.

### Kodeks (J6)

Savaşta görülen canavarlar ve elde edilen eşyalar kodekse yazılır. Toplamın %25, %50, %75 ve %100'üne ulaşınca
`CodexReward` (200 altın, 5 elmas) verilir.

### Rastgele olaylar (J2)

* Her gün `EventChancePerDay` (%40) olasılıkla, `EventFromHour`–`EventUntilHour` (08–21) arasında bir olay başlar.
  Olay başlamadan istemciye gösterilmez.
* Olaylar: acil görev (3 saatte antrenman, XP ×2), kırmızı kapı, çift XP saati, gezgin tüccar. Hepsinin süresi, koşulu,
  XP çarpanı ve ödülü içerik olarak düzenlenir.
* Başlayınca ana sayfada "SİSTEM" uyarısı açılır. Koşul süresi içinde sağlanırsa ödül verilir.

### Denge kontrolü

Ortalama statı seviyesinin 0,8 katı olan bir avcıyla 200'er savaşlık simülasyon sonuçları (Yönetim → Savaş → Denge testi):
kapılar en düşük seviyelerinde %88–100, sınavlar %48–97 kazanılıyor. Boss'lar bilerek zor: sınıf, yetenek ve iksir
olmadan 20. seviyede kazanmak düşük olasılıklı.


## 12. Sosyal ve bildirimler (Aşama 9)

Hepsi Yönetim → Sosyal ve bildirimler sayfasından değiştirilir.

| Ayar | Değer |
|---|---|
| Arkadaş sınırı | 300 |
| Aynı anda bekleyen giden istek | 50 |
| Davet ödülü için arkadaşın ulaşması gereken seviye | 5 |
| Davet edene ödül | 300 altın, 10 elmas, +6 CHA |
| Davet edilene ödül | 200 altın, 5 elmas |
| Ödül alınabilecek en fazla davet | 20 |
| Mesaj uzunluğu | 1000 karakter |
| Dakikada en fazla mesaj | 30 |
| Akış tepkileri | tebrikler, ateş, güçlü, alkış |

* Davet ödülü yapışkan bir ödül olarak yazılır (yeniden hesaplamada kaybolmaz). CHA'nın şimdilik tek kaynağı budur.
* Sadece arkadaşlar mesajlaşabilir. Engelleme arkadaşlığı bitirir, iki taraf da mesaj gönderemez, engellenen kişi
  profili göremez.

### Bildirim zamanları (kullanıcının yerel saati)

| Bildirim | Ne zaman |
|---|---|
| Seri tehlikede | Serin en az 2 gün ve o gün antrenman yoksa 20:00 sonrası. Sessiz saatlerde de gelir |
| Akıllı hatırlatma | Alışkanlık saatinden 1 saat önce (son 30 günde en az 3 antrenman). Yoksa 18:00 |
| Haftalık rapor | Pazar 19:00 |
| Yeni boss | Pazartesi 09:00 |
| Ceza görevi, olaylar | Başladığında |
| Sessiz saatler (varsayılan) | 23:00 – 08:00 |

Bildirim metinleri sistem dilindedir ("[UYARI] Serin tehlikede") ve yönetim panelinden dil başına değiştirilebilir.

## 13. Rekabet (Aşama 10)

Bütün sayılar Yönetim → Rekabet sayfasından (`competition` ayarı) değiştirilir. Bu bölümdeki her puan ilerleme
defterinden okunur: sadece **sayılan** antrenmanlar (inceleme bekleyen, reddedilen veya sıfırlamadan önceki kayıtlar hariç)
ve hâlâ silinmemiş olanlar. Pencereli sistemlerde (raid, dünya bossu, meydan okuma) antrenman hem pencere içinde
**başlamış** hem de pencere açıldıktan sonra **kaydedilmiş** olmalı; eski bir antrenmanı geriye tarihleyip savaşa sokmak
işe yaramaz. Bir antrenman silinir ya da reddedilirse puanı da geri alınır (bitmiş savaşlar donmuştur).

### Lonca (D2)

| Ayar | Değer |
|---|---|
| Kurmak için seviye / maliyet | 5 / 500 altın |
| Üye sınırı | 30 + her lonca seviyesinde 2 |
| Yardımcı (officer) sınırı | 4 |
| Ayrıldıktan sonra yeni loncaya katılma beklemesi | 24 saat (atılan üyeye uygulanmaz) |
| Lonca seviyesi n için toplam XP | `Σ (k = 2..n) 2000 × (k−1)^1.4` (seviye 2: 2.000, seviye 3: ~7.280, seviye 5: ~30.500) |
| En yüksek lonca seviyesi | 30 |

* Lonca XP'si = üyelerin loncadayken antrenmanla kazandığı XP. Ayrılan üyenin katkısı loncada kalır (arşiv XP).
* Roller: lider her şeyi yapar; yardımcı başvuru onaylar, üye atar (sadece üyeleri), raid başlatır, mesaj sabitler.
  Lider ayrılırsa en kıdemli yardımcı, yoksa en kıdemli üye lider olur. Son üye ayrılırsa lonca kapanır.
* Lonca adı büyük/küçük harf fark etmeden tekildir; ad ve etiket küfür filtresinden geçer (O7).

**Haftalık lonca görevleri** (hedef üye sayısıyla büyür, hafta pazartesi 00:00 UTC başlar):

| Görev | Hedef | Ödül (katkı veren her üyeye) |
|---|---|---|
| Ortak antrenman | üye başına 3 antrenman | 120 XP, 150 altın, +4 CHA |
| Ter dökülen dakikalar | üye başına 120 dakika | 150 XP, 200 altın, +4 CHA, +2 END |

Hafta içinde en az bir sayılan antrenmanı olan her üye, hedef dolduğunda ödülü alır. CHA'nın "lonca katkısı" kaynağı budur.

### Raid (D5)

* Lider veya yardımcı boss seçer. Boss'un canı = `üye başına can × başladığı andaki üye sayısı`.
* Hasar = antrenman XP'si × 1 (`raid.damagePerXp`). Süre dolmadan can biterse zafer.
* Ödül: her katkıcıya `boss ödülü × pay`, `pay = clamp(kendi hasarı / katkıcıların ortalama hasarı, 0.5, 2)`. Eşit çalışan
  1×, raid'i sırtlayan en fazla 2×, az katkı veren en az 0.5× alır. Raid bitmeden ayrılan ödül almaz.
* Raid bitince (kazansa da kaybetse de) lonca 24 saat dinlenir.

| Boss | Lonca seviyesi | Üye başına can | Süre | Taban ödül |
|---|---|---|---|---|
| Taş Golem | 1 | 1.200 | 72 saat | 300 XP, 400 altın, 5 elmas, +4 STR, +3 CHA |
| Buz Ejderi | 3 | 2.200 | 96 saat | 500 XP, 700 altın, 10 elmas, +5 END, +4 CHA |
| Gölge Hükümdarı | 6 | 3.500 | 120 saat | 900 XP, 1.200 altın, 20 elmas, +5 STR, +5 AGI, +5 CHA |

### Dünya bossu (J7)

* Yönetici adı, canı ve süresini belirler (en fazla 31 gün, aynı anda tek boss). Başladığında herkese bildirim gider.
* Herkesin antrenman XP'si ortak hasardır; can barı SignalR ile canlı güncellenir.
* Bitince: hasar veren herkese katılım ödülü (150 XP, 250 altın, +2 WIL), en çok hasar veren 10 kişiye ek ödül (300 XP,
  500 altın, 15 elmas), boss süre bitmeden düştüyse herkese zafer ödülü (200 altın, 5 elmas). Erken durdurulan bossta da
  katılım ve sıralama ödülleri verilir.

### PvP düello (D4)

* Seviye 5'ten itibaren. Günde 5 düello, aynı rakiple günde 1.
* Saldıran, rakibin sunucudaki anlık görüntüsüyle aynı savaş motorunda dövüşür. **Adil olsun diye iki taraf da sadece stat
  ve ekipmanla** dövüşür: yetenek, iksir ve yenilenme yoktur. Böylece çevrimiçi olmak ya da savunmada yeteneklerin
  çalışmaması sonucu belirlemez.
* Tur sınırında iki taraf da ayaktaysa berabere.
* Puan: Elo, K = 32, başlangıç 1000, taban 100. `beklenen = 1 / (1 + 10^((rakip − ben)/400))`,
  `değişim = round(32 × (sonuç − beklenen))`; rakip aynı miktarı ters yönde alır.
* Günün ilk 3 galibiyeti ödüllüdür: 40 XP, 60 altın, +0.5 AGI.
* Önerilen rakipler: puanı ±200 içindeki, seviye şartını sağlayan avcılar (gün boyu aynı yüzler, ertesi gün yenileri).

| Lig | Puan |
|---|---|
| Bronz | 0+ |
| Gümüş | 1100+ |
| Altın | 1250+ |
| Platin | 1400+ |
| Elmas | 1600+ |
| Hükümdar | 1850+ |

### Meydan okuma (D7)

* Sadece arkadaşlar arasında. Ölçüt: XP, antrenman sayısı, dakika, km ya da bir hareketin tekrarı (ör. şınav).
* Süre: 1, 3 veya 7 gün; kabul edildiği anda başlar. Cevaplanmayan meydan okuma 48 saatte düşer. Kişi başı en fazla
  5 açık meydan okuma.
* Kazanan: 120 XP, 150 altın, +2 WIL, +1 CHA. Berabere: ikisine 50 XP, 50 altın. Kaybeden sıfırdan fazla yaptıysa 20 XP.

### Antrenman ortağı (H5)

* İki arkadaşın antrenmanları en az 15 dakika sürmüş ve hem başlangıçları hem bitişleri en fazla 15 dakika farklıysa
  ikisi de ortak bonusu alır: 60 XP, +3 CHA. Kişi başı günde en fazla 2 kez; aynı antrenman çifti bir kez sayılır.
* Halı saha etiketiyle eklenen maç kopyaları sayılmaz (onların takım bonusu var).

### Halı saha etiketleme ve takım bonusu

* Fotoğraflı maçın sahibi arkadaşlarını etiketler (maç başına en fazla 20). Etiketlenen kişi fotoğrafı görebilir.
* Onaylarsa maç onun geçmişine de eklenir (aynı saat, süre, yoğunluk ve fotoğraf; düzenlenemez, silinebilir). Asıl maç
  incelemedeyse kopya da incelemeye düşer. Günlük fotoğraflı antrenman sınırı kopyalar için de geçerlidir.
* Takım bonusu: 40 XP, +3 CHA. Maç sahibine maç başına bir kez (kaç kişi onaylarsa onaylasın), onaylayan her arkadaşa bir
  kez. Kişi sayısıyla büyümez. Cevaplanmayan etiket 7 günde düşer.

### Liderlik tabloları (D3) ve ligler (L6)

* Kategoriler: XP, km, şınav (ısınma setleri hariç), PvP puanı. Dönem: bu hafta (pazartesi 00:00 UTC), bu ay, tüm zamanlar.
  PvP puanının dönemi yoktur.
* Kapsam: herkes, arkadaşlar, lonca, okul, şehir. Okul ve şehir listesi yönetim panelinden girilir; kullanıcı profilinden
  seçer.
* Sıralama 1, 2, 2, 4 şeklindedir; değeri sıfır olan listelenmez. İlk 100 kişi ve senin sıran gösterilir.
* Gizli profiller "herkes / okul / şehir" tablolarında, arkadaşları dışındakilere görünmez. Engellenenler birbirini görmez.
* Lonca tablosu: toplam lonca XP'si.

## 14. Gelişmiş antrenman (Aşama 11)

Sayılar Yönetim → Gelişmiş antrenman sayfasından (`advanced-training` ayarı) değiştirilir.

### GPS rotası (B1)

* Koşu, bisiklet gibi mesafe tutan sporlarda uygulama rotayı (enlem, boylam, zaman, yükseklik, doğruluk) gönderir. Rotanın
  mesafesi elle yazılan mesafenin yerine geçer.
* Doğruluğu 50 m'den kötü noktalar atılır. Rota, antrenmanın başlangıcından 15 dakika önce ile bitişinden 15 dakika sonra
  arasında olmalıdır. En fazla 10.000 nokta.
* Hareket süresi: 1,5 km/sa üstündeki parçalar. En yüksek hız en az 2 saniyelik parçalardan hesaplanır (tek saniyelik GPS
  sıçramaları sayılmaz). Tırmanış 3 m'den küçük iniş çıkışları gürültü sayar.
* Hile önleme (B7): sporun hız sınırının (koşu 25 km/sa) 30 saniye boyunca üstünde kalmak veya 10 saniyede 300 m'den fazla
  "ışınlanmak" antrenmanı incelemeye düşürür. Moderatör incelemedeki antrenmanın rotasını açabilir (denetim kaydına yazılır).
* Rota sadece sahibine görünür.

### Hava durumu bonusu (I11)

Açık hava sporlarında antrenmanın orta saatindeki hava Open-Meteo'dan alınır (konum ~1 km'ye yuvarlanır, sorgudan sonra
atılır). Sadece en iyi eşleşen bonus verilir:

| Bonus | Koşul | XP | Stat |
|---|---|---|---|
| Fırtına Avcısı ⛈️ | gök gürültülü fırtına (WMO 95-99) | 40 | +3 WIL |
| Kar Avcısı ❄️ | kar (WMO 71-77, 85-86) | 30 | +2 WIL, +1 END |
| Buz Avcısı 🧊 | 0 °C veya altı | 25 | +2 WIL |
| Yağmur Savaşçısı 🌧️ | yağmur (WMO 51-67, 80-82) veya ≥ 0,5 mm/sa | 20 | +2 WIL |
| Güneş Savaşçısı ☀️ | 30 °C veya üstü | 20 | +2 END |
| Rüzgâr Binicisi 🌬️ | rüzgâr ≥ 40 km/sa | 15 | +1 WIL |

Bonus XP günlük XP sınırının içindedir. Hava servisine ulaşılamazsa antrenman bonussuz kaydedilir.

### Kamerayla tekrar sayma (B2)

* Tarayıcıda MediaPipe Pose ile şınav ve vücut ağırlığıyla squat sayılır; görüntü cihazdan çıkmaz.
* Kameranın saydığı tekrar, ısınma dışı setlerde yazılan tekrara eşit ya da fazlaysa hareket "Doğrulanmış" olur.
* Doğrulanmış hareketin puanı %15 ek XP getirir (`puan × XpPerPoint × yorgunluk × 0,15`) ve hareket başına +0,5 WIL verir.

### Sesli komut (M8)

"Sistem, şınav kaydet, yirmi tekrar", "3 set 12 tekrar bench press 62,5 kilo", "beş kilometre koşu otuz dakika" gibi
komutlar sunucuda çözülür (Türkçe ve İngilizce sayı sözcükleri, "3x12", "buçuk", kg/lb, dakika/saat, km/m/mil). Hiçbir şey
onaysız kaydedilmez: uygulama anlaşılanı gösterir, kullanıcı onaylar.

### Vücut ölçüleri ve ilerleme fotoğrafları (F2)

* Günde bir ölçü kaydı (aynı güne tekrar kaydetmek günceller): kilo 20-400 kg, yağ oranı %2-70, boyun, göğüs, bel, kalça,
  kol, uyluk, baldır (cm). Ölçüler metrik saklanır, gösterimde birim tercihine çevrilir.
* İlerleme fotoğrafları: günde en fazla 6, ön/yan/arka pozu, EXIF silinir, en uzun kenar 1600 px, AES-256-GCM ile şifreli
  saklanır. Sadece sahibi görür; arkadaşlar, akış, yönetici ve "kullanıcı gözünden" modu açamaz.

## 15. Sezonlar, etkinlikler ve prestij (Aşama 12)

Sezonlar ve etkinlikler Yönetim → Sezonlar'dan planlanır; prestij ve sezon kartı sınırları `seasons` ayarındadır.

### Sezon ve ücretsiz sezon kartı (E4)

* Sezon: tarihli bir dönem (en fazla bir yıl, sezonlar çakışmaz). **Sezon XP'si** = sezon içinde başlayan sayılan
  antrenmanların XP'si + sezon içinde kazanılan görev, etkinlik ve rekabet ödüllerinin XP'si (sezon kartı ve prestij
  ödülleri hariç).
* Her `XpPerTier` sezon XP'si bir kademe açar. Kademe ödülleri "Al" ile alınır; son kademeden sonra her ek adım tekrar
  ödülü verir (sezon başına en fazla 20). Biten sezonun ödülleri 14 gün daha alınabilir.
* **Gerçek parayla satın alma yoktur**: tek, ücretsiz bir kart vardır.
* İlk açılışta "Uyanış Sezonu" kurulur: 90 gün, kademe başına 1.000 sezon XP'si, 30 kademe. Her kademe 100 + 10 × kademe
  altın, her 5. kademe 10 elmas, 10/20/30. kademeler +1 serbest puan, 15. kademe "Beyaz kapüşon", 30. kademe "Altın kılıç
  görünümü". Sonrası her 1.000 sezon XP'si 150 altın.

### Etkinlikler (F1)

* Süreli (en fazla 92 gün), isteğe bağlı bir sezona bağlı. Penceresinde başlayan antrenmanların XP'si etkinlik çarpanıyla
  (1-3) artar.
* Etkinlik görevleri: antrenman sayısı, dakika, XP, km, aktif gün, bir hareketin tekrarı ya da bir sporun antrenman sayısı.
  Tamamlanınca ödül kendiliğinden yazılır (bildirimle). Sadece etkinlik başladıktan sonra yapılıp kaydedilen antrenmanlar
  sayılır.
* En az bir etkinlik görevini bitiren "katıldı" sayılır ve o etkinliğe bağlı kozmetikleri açar (parçalarda `Event` kilidi).
* Her etkinliğin kendi liderlik tablosu vardır (pencere içindeki antrenman XP'si).
* Açılış etkinliği "İlk Kapı Açıldı": 14 gün, XP ×1,1; 5 antrenman (150 XP, 200 altın), 7 aktif gün (300 XP, 15 elmas,
  +3 WIL), 100 şınav (120 XP, +2 STR). Katılanlar "İlk Kapı" çerçevesini ve arka planını açar.

### Prestij (J5)

| Ayar | Değer |
|---|---|
| Gereken seviye | en yüksek seviye (100; ayardan değişebilir) |
| En fazla prestij | 10 |
| Kalıcı XP bonusu | her prestij için +%2 (prestijden sonra başlayan antrenmanlara) |
| Her prestijde ödül | 1.000 altın, 50 elmas |

* Prestij seviyeyi 1'e döndürür. Seviyeden gelen serbest puanlar geri alınır (dağıtım sıfırlanır); antrenmandan gelen
  statlar, geçmiş, başarımlar, kozmetikler, envanter ve para korunur. Ömür boyu XP ayrıca gösterilir.
* Açılanlar: "Prestij" çerçevesi ve "Prestij salonu" arka planı (1), "Yükselmiş" çerçevesi (3); "Yeniden Doğan" (1) ve
  "Sınırsız" (5) unvanları.
* Oyun ilerlemesi sıfırlanırsa prestij de sıfırlanır.


## 16. Yönetim ve operasyon (Aşama 13)

Sınırlar `admin-ops` ayarındadır (Yönetim → Ayarlar → Yönetim işlemleri).

### Hedef kitle

Duyurular ve toplu gönderimler aynı filtreleri kullanır; boş bırakılan filtre "herkes" demektir: seviye aralığı (prestij
sonrası normal seviye), okul, şehir, dil (tr/en), son N günde uygulamayı açmış olmak ve elle seçilen kişiler (en fazla
500). Gönderimden önce "Önizle" eşleşen kişi sayısını ve ilk 10 adı gösterir. Kilitli (askıda veya yasaklı) hesaplar ve
iş başladıktan sonra açılan hesaplar dahil edilmez.

### Duyurular (P1)

* Başlık ve metin Türkçe zorunlu, İngilizce isteğe bağlı; herkes kendi dilinde görür. İsteğe bağlı uygulama içi bağlantı.
* Hemen ya da ileri bir tarihte (en fazla bir yıl) gönderilir. Banner, gönderimden sonra `VisibleUntil`'e kadar görünür
  (varsayılan 7 gün, en fazla 90). Kullanıcı banner'ı kapatabilir; bildirim listede kalır.
* Bildirim türü `announcement`. "Push" seçiliyse telefona da gider; kullanıcının push ve sessiz saat tercihleri geçerlidir.
* Zamanlanmış duyuru gönderilmeden önce düzenlenebilir. İptal: zamanlanmışsa hiç gitmez, gönderiliyorsa durur,
  gönderildiyse banner'lar kalkar.

### Toplu gönderim

* Altın (kişi başı en fazla 1.000.000), elmas (en fazla 10.000) ve/veya bir eşya (1-99 adet). Sadece verir, almaz.
  Gerekçe zorunlu ve denetim kaydına girer. İsteğe bağlı "Hediye" bildirimi ve kısa mesaj.
* Kişi başına bir kez ödenir: her kullanıcı için tutulan makbuz ödemeyle aynı kayıtta yazılır; yarıda kalan iş kaldığı
  yerden devam eder, kimseye iki kez ödenmez. İptal edilen işte ödenmiş olanlar ödülünü korur.

### Askıya alma ve yasaklama

| | Kim | Süre |
|---|---|---|
| Askıya alma | Moderatör (en fazla 7 gün) veya Admin (en fazla 365 gün) | bitiş tarihine kadar |
| Yasaklama | Sadece Admin | kaldırılana kadar |

* Gerekçe zorunludur (500 karakter). Kullanıcı her cihazdan hemen çıkarılır; giriş denemesi "hesabın askıda / yasaklı"
  yanıtını gerekçe ve bitiş tarihiyle alır. Yeni yaptırım eskisinin yerine geçer. Yasağı sadece Admin kaldırır.
* Admin ve moderatör hesapları bu yolla cezalandırılamaz (önce rolleri değiştirilir); kimse kendini cezalandıramaz.

### Kullanıcı gözünden bakış (P2)

* Sadece Admin, gerekçe yazarak başlatır; denetim kaydına girer. 15 dakikalık (1-120 ayarlanabilir), yenilenemeyen bir
  erişim anahtarı verilir. Bu anahtar yalnız "User" rolündedir ve admin'in kendi oturumuna bağlıdır.
* Tamamen salt okunur: GET dışındaki her istek reddedilir. İlerleme fotoğrafları (F2), özel sohbet, oturumlar, canlı bağlantı
  ve yönetim API'si okumaya da kapalıdır. Uygulama üstte "… olarak görüntüleniyor" şeridini gösterir (`GET /api/view-as`).

### Destek talepleri (P4)

* Tür: hata, öneri, diğer. Konu (120) ve metin (4.000) zorunlu; isteğe bağlı ekran görüntüsü (8 MB, 1600 px'e küçültülür,
  meta verisi silinir, diskte şifreli durur). Uygulama sürümü, platform ve bulunulan sayfa otomatik eklenir.
* Durumlar: Açık → İnceleniyor → Çözüldü. İlk yetkili yanıtı talebi "İnceleniyor"a alır. Yanıt ve durum değişikliği
  kullanıcıya `support` bildirimi olarak gider. Çözülmüş talebe yazan kullanıcı onu yeniden açar.
* Sınırlar: aynı anda 5 açık talep, günde 5 talep ve 30 mesaj.

### İstatistikler

Toplam kullanıcı, günlük/haftalık/aylık aktif kullanıcı (son görülme), askıdaki ve yasaklı hesaplar, açık talepler;
seçilen dönem (7-90 gün) için günlük yeni kullanıcı, antrenman yapan kişi, antrenman sayısı ve dakika; en popüler 10 spor
(antrenman, kişi, dakika) ve dil dağılımı.

### Yedekleme (O3)

Her gün bir yedek, 14 gün saklanır. Ayrıntılar ve geri yükleme adımları README'de ("Yedekler").

## 17. Hesap, gizlilik ve demo (Aşama 14)

Süreler `admin-ops` ayarındadır.

### Google ile giriş (G7)

* Google hesabı daha önce bağlandıysa doğrudan girilir. Google'ın doğruladığı e-posta mevcut bir hesaba aitse o hesaba
  bağlanır. Doğrulanmamış e-posta mevcut hesabı asla devralmaz: kullanıcı şifresiyle girip ayarlardan Google'ı bağlar.
* İlk girişte yeni hesap açılır: gizlilik metni onayı istenir (onaysız istek e-postayı geri döner, uygulama metni gösterip
  tekrar dener), davet kodu ve dil isteğe bağlıdır. E-postadan üretilen geçici kullanıcı adı bir kez değiştirilebilir.
* Ayarlar: Google bağla / kaldır (kaldırmak için şifre gerekir), Google ile açılan hesaba ilk şifreyi koyma.

### Veri dışa aktarma ve hesap silme (G8, KVKK)

* "Verilerimi indir": hesabın bütün kayıtları tek JSON dosyasında (antrenmanlar hareket ve setleriyle, yazdığı mesajlar
  düz metin olarak). Şifre ve oturum özetleri, şifreli baytlar ve dosya yolları dahil edilmez; fotoğraflar listelenir.
  10 dakikada bir alınabilir.
* "Hesabımı sil": şifreyle (Google hesabında kullanıcı adını yazarak) onaylanır. Silme 7 gün sonra yapılır. Bu sürede
  diğer cihazlardan çıkılır, uygulama üstte geri sayım ve "Vazgeç" düğmesi gösterir.
* Silmede kişinin bütün satırları ve dosyaları (ilerleme ve antrenman fotoğrafları, avatar, destek ekran görüntüleri)
  kaldırılır. Lideri olduğu lonca sıradaki üyeye geçer, kimse kalmadıysa dağıtılır. Davet ettiği kişiler kalır.
  Denetim kaydı (yasal kayıt) ve tarihlerden ibaret silme kaydı saklanır. Son admin hesabını silemez.

### Demo modu (R1)

* Tek dokunuşla `demo` hesabı: 6 haftalık karışık antrenman (fitness, koşu, bisiklet, halı saha, yoga), dağıtılmış
  statlar, seviyesine uygun ekipman (kuşanılmış), sınıf, üç kapı savaşı, 6.000 altın ve 150 elmas, üç arkadaş
  (`demo_ayse`, `demo_mert`, `demo_zeynep`) ve "Uyanmış Avcılar" loncası.
* Veri gerçek kurallarla üretilir (antrenmanlar XP'ye yeniden hesaplanır, savaşlar savaş servisinden geçer), yani
  demo bir gerçek kullanıcının göreceğini gösterir. İnternete ihtiyaç yoktur.
* Şifre, Google, dışa aktarma ve silme demo hesabında kapalıdır. Sıfırlama tek komutla ya da yönetim panelinden yapılır.
