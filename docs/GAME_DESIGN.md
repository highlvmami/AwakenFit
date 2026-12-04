# AwakenFit — Oyun Tasarımı ve Denge Tabloları

> Bu belge tüm formüllerin ve denge sayılarının tek referansıdır. **Kural:** sayılar koda dağıtılmaz; Domain katmanında
> tek yerde tanımlanır, veritabanından/yapılandırmadan okunur ve admin panelinden ayarlanır.
>
> Durum: **Aşama 1** — oyun sistemleri henüz kodlanmadı. Aşağıdaki değerler şartnameden alınan **başlangıç değerleridir**;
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

* Stat +1 maliyeti: `Maliyet(n) = 10 × 1.08^n` (n = statın mevcut değeri).
* Seviye için XP: `100 × Seviye^1.5`; günlük XP üst sınırı var (değer Aşama 3'te belirlenecek).
* Her seviyede +5 serbest stat puanı; antrenman statları ve dağıtılan statlar ayrı tutulur.
* Yorgunluk çarpanı (B6): `çarpan = 1 − yorgunluk/200`.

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

* Koşuda > 25 km/sa hız şüpheli sayılır.
* Hareket başına günlük üst sınırlar ve anormal artış eşikleri yapılandırmadan okunur.
