# Ürün Gereksinim Dokümanı (PRD)

## Problem

Spora başlayanların çoğu birkaç hafta sonra bırakıyor. Antrenman kaydı tutan uygulamalar sayı gösteriyor ama devam etmek
için bir sebep vermiyor. İlerleme yavaş olduğu için kullanıcı emeğinin karşılığını göremiyor.

AwakenFit gerçek antrenmanı bir RPG karakterinin gelişimine çevirir. Kullanıcı ne çalıştıysa karakterinin o özelliği
güçlenir, emeğin karşılığı aynı gün görünür.

## Hedef Kitle

- Spora yeni başlayan ve motivasyonunu korumakta zorlanan 16-35 yaş arası kişiler
- Fitness, koşu, bisiklet ya da takım sporu yapan ve antrenmanını kaydetmek isteyenler
- Arkadaşlarıyla yarışarak çalışmayı seven oyuncular

## Kullanıcı Hikayeleri

- Bir sporcu olarak, antrenmanımı set, tekrar ve ağırlıkla kaydetmek istiyorum; böylece gelişimimi takip ederim.
- Bir sporcu olarak, internetim yokken de kayıt yapmak istiyorum; böylece salonda çekmeyen telefon beni durdurmaz.
- Bir oyuncu olarak, yaptığım harekete göre statlarımın artmasını istiyorum; böylece ne çalıştığımın farkına varırım.
- Bir oyuncu olarak, günlük görev almak istiyorum; böylece her gün küçük bir hedefim olur.
- Bir oyuncu olarak, zindana girmek için önce antrenman yapmam gereksin istiyorum; böylece oyun sporun yerine geçmez.
- Bir kullanıcı olarak, arkadaşlarımla lonca kurup birlikte boss kesmek istiyorum; böylece birbirimizi motive ederiz.
- Bir kullanıcı olarak, verimi indirip hesabımı silebilmek istiyorum; böylece kişisel verim bende kalır.
- Bir yönetici olarak, şüpheli kayıtları incelemek ve oyun dengesini koda dokunmadan değiştirmek istiyorum; böylece
  oyun adil kalır.

## MVP Kapsamı

Temel akış: kayıt ol → antrenman kaydet → XP ve stat kazan → görevi tamamla → zindana gir → ödül al.

| Özellik | Kabul ölçütü |
| --- | --- |
| Hesap | Kayıt, giriş, çıkış, cihaz oturumlarını kapatma |
| Antrenman kaydı | Set/tekrar/ağırlık ya da süre/mesafe; aynı kayıt iki kez gönderilirse tek kayıt oluşur |
| Çevrimdışı kayıt | Bağlantı gelince kendiliğinden gönderilir |
| XP ve statlar | Sunucuda hesaplanır; günlük sınır 1500 XP |
| Hile kontrolü | İmkânsız hız ya da ani sıçrama incelemeye düşer, XP'si bekler |
| Görevler | Günlük ve haftalık görev, seri |
| Savaş | Gün içinde antrenman yoksa zindana girilemez |
| Yönetim | Denge ayarı, inceleme kuyruğu, denetim kaydı |

MVP sonrasında eklenenler: 3D karakter, ekipman ve market, sosyal özellikler, lonca, sezonlar, Android kabuğu.

## Kapsam Dışı

- Gerçek parayla satın alma
- iOS uygulaması ve mağaza yayını
- E-posta doğrulama ve e-postayla şifre sıfırlama
- Akıllı saat ve sağlık uygulaması bağlantısı
- Tıbbi tavsiye ya da kişiye özel beslenme programı
