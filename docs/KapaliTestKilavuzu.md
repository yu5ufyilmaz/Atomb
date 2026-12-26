# Senzora Kapalı Test Kılavuzu (taslak, 2026-12-10)

Bu dosyada üç şey var: testçiye gidecek mesaj, Discord düzeni ve oturum sonu anketi. Key göndermeden önce bunlar hazır olmalı.

## 1. Testçiye gidecek mesaj (Steam key ile birlikte)

> Senzora kapalı testine hoş geldin, katıldığın için teşekkürler.
>
> **Kurulum:** Steam'de *Oyun Ekle > Steam'de Ürün Etkinleştir* adımına git ve key'i gir.
>
> **Ne istiyoruz:** Oyunu ilk kez oynayan biri gibi oyna, kimseden yardım alma. Takıldığın, sıkıldığın ya da kafanın karıştığı her yer bizim için değerli.
>
> **İlk oturumunu kaydedebilirsen çok iyi olur.** OBS ya da Windows'ta `Win+Alt+R` ile kayıt alabilirsin. Mikrofon açıksa düşündüklerini sesli söyle.
>
> **Hata bulursan:**
> 1. Oyunda *Ayarlar > Destek > Rapor hazırla* düğmesine bas. Masaüstü'ne `Senzora-rapor-....zip` dosyası kaydedilir.
> 2. Bu dosyayı Discord'da `#bug-reports` kanalına sürükle. Ne yaptığını ve ne olduğunu bir iki cümleyle yaz.
> 3. Mümkünse ekran görüntüsü de ekle. Steam'de F12 ile alabilirsin.
>
> **Oyun çöktüyse:** Oyunu yeniden aç ve hemen *Rapor hazırla*'ya bas. Önceki oturumun logu ve çökme dosyası rapora otomatik eklenir. Oyun hiç açılmıyorsa şu iki klasörü zip'leyip gönder:
> - `%USERPROFILE%\AppData\LocalLow\Modiac\Senzora\`
> - `%TEMP%\Modiac\Senzora\Crashes\`
>
> **Bitirince:** Anketi doldur (link Discord'da `#announcements` kanalında). Yaklaşık 5 dakika sürer.
>
> **Bilinen sorunlar:** (her build'den önce buraya yaz)
>
> Oyun sürümünü *Ayarlar > Destek* ekranında görebilirsin. Lütfen her raporuna ekle.
> Lütfen oyunu, görüntüleri ve videoları test bitene kadar paylaşma.

## 2. Discord düzeni

Sunucu kuruldu (2026-12-10): **Senzora**, davet linki `https://discord.gg/9jMJ7fVWhv`. Linkin süresi dolmaz ve oyunda *Ayarlar > Destek > Discord'a katıl* düğmesinde kullanılıyor. Herkese açık kanal `#welcome`. `CLOSED TEST` kategorisi özel, yalnız `Tester` ve `Team` rolleri görebilir. Key sahibine `Tester` rolünü elle ver.

Key isteme akışı (2026-12-10):
- Sunucuya giren herkes Carl-bot'tan otomatik `Applicant` rolü alır (`/autorole add`). Bu rol hiçbir kanal açmaz, yalnız etiket.
- `#request-a-key` salt okunur. İçinde Ticket Tool'un **Request a Playtest Key** paneli ve *Create ticket* düğmesi var.
- Düğme `TICKETS` kategorisinde `ticket-0001` gibi özel bir kanal açar. Kanalı yalnız açan kişi, `Team` ve bot görür. Konuşma kaydı (transcript) kapalı, key'ler bir yerde birikmez.
- Key'i ticket'a yaz, kişiye `Tester` rolünü ver, sonra ticket'ı *Close* ya da `/delete` ile kapat.
- `carl-bot` ve `Ticket Tool` rolleri, rol listesinde `Tester` ve `Applicant`'ın üstünde durmalı. Yoksa rol veremezler.
- Panel ayarı `/setup` > *Edit & Manage Panels* menüsünden değişir.

| Kanal | Amaç |
|---|---|
| `#announcements` | Yalnız biz yazarız: yeni build, bilinen sorunlar, anket linki |
| `#bug-reports` | Rapor zip'i ve kısa açıklama. Sabitlenmiş mesajda aşağıdaki şablon olur |
| `#feedback` | Fikirler, beğenilen ve beğenilmeyen şeyler |
| `#videos` | Oynanış kayıtları (büyük dosyalar için Drive/YouTube liste dışı linki) |

Sabitlenecek hata şablonu:
```
Sürüm: (Ayarlar > Destek)
Ne yapıyordum:
Ne oldu:
Ne bekliyordum:
Tekrar oluyor mu: Her zaman / Bazen / Bir kez
Rapor zip'i: (ekle)
```

Her bildirime bir tepki koy, gördüğümüzü bilsinler: 👀 bakıldı, ✅ düzeldi.

## 3. Oturum sonu anketi (Google Form)

**Sistem**
1. Ekran kartı / işlemci / RAM. Rapor zip'i gönderdiysen bu soruyu boş bırakabilirsin.
2. Oyun akıcı mıydı? Akıcı / Ara ara takıldı / Sürekli kasıyordu
3. Kaç dakika oynadın?

**Deneyim (1–5 arası puan)**
4. Tutorial ne yapacağını anlatmada ne kadar açıktı?
5. Bulmacalar ne kadar zordu? (1 çok kolay, 5 çok zor)
6. Atmosfer ve gerilim
7. Düşmanla karşılaşmalar adil miydi?
8. Ses ve seslendirme

**Açık uçlu**
9. En çok nerede takıldın ya da ne yapacağını bilemedin?
10. En çok neyi sevdin?
11. Seni en çok ne rahatsız etti?
12. Oyunu bıraktıysan neden bıraktın?
13. Bu oyunu bir arkadaşına nasıl anlatırdın? (bir cümle)

**Karar**
14. Çıktığında bu oyunu alır mıydın? Kesinlikle / Muhtemelen / Emin değilim / Hayır
15. Hangi fiyata adil derdin? (serbest)
16. Bir sonraki testte de olmak ister misin? Evet / Hayır

## 4. Bizim tarafta yapılacaklar

- Her yüklemeden önce `PlayerSettings.bundleVersion` sürümünü artır. Destek ekranı bu sürümü gösterir.
- Bir rapor gelince `Player.log` içinde `[MILESTONE]` satırlarına bak. Her olayın oturum saati ve adı orada; oyuncunun nerede ne kadar kaldığını buradan okursun. Hatalar `Exception` ile aranır.
- Gelen hataları tek bir listede topla: sürüm, kimden, tekrar ediyor mu, düzeldi mi.
- Testi bir hafta sonra kapat, anket sonuçlarına göre bir sonraki build'i planla.
