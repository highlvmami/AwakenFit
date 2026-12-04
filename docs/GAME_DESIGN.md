# AwakenFit — Oyun Tasarımı ve Denge Tabloları

> Bu belge tüm formüllerin ve denge sayılarının tek referansıdır. **Kural:** sayılar koda dağıtılmaz; Domain katmanında
> tek yerde tanımlanır, veritabanından/yapılandırmadan okunur ve admin panelinden ayarlanır.
>
> Durum: **Aşama 2** — antrenman kuralları, 1RM ve stat ağırlıkları kodlandı; XP/stat hesapları Aşama 3'te. Aşağıdaki değerler şartnameden alınan **başlangıç değerleridir**;
> ilgili aşamada Domain'e (`GameBalance` yapılandırması) taşınıp testlenecek ve bu belge güncellenecektir.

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

```
İsabet olasılığı = clamp(Saldıran.HitRate − Savunan.DodgeRate, %5, %95)
Taban hasar      = Saldıran.FizikselHasar × rastgele(0.9, 1.1)
Kritik ise       × Saldıran.KritikHasar
Nihai hasar      = max(1, Taban × (1 − Savunan.HasarAzaltma) − Savunan.Savunma × 0.5)
```
Savaş sunucuda, tohumlu (seed) rastgelelikle hesaplanır; tekrar oynatılabilir.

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
