# GRAVEMOSH

Gotik rock temalı, üçüncü şahıs kamerayla oynanan 2'ye 2 takım kapışması (brawler). Bir katedral arenasında iki takım leş yarışına girer: 12 leşe ilk ulaşan takım kazanır. Oyun varsayılan olarak İngilizcedir; **Settings → Language** ile Türkçeye geçilir.

## Oyna

`Build\Gravemosh.exe` dosyasını çalıştır.

- **QUICK MATCH (BOTS):** İnternetsiz, botlara karşı oynarsın.
- **HOST GAME:** Kendi bilgisayarında sunucu açarsın. Arkadaşların lobide görünen IP ile katılır. Varsayılan port UDP 7777'dir.
- **JOIN GAME:** Sunucu kuran kişinin IP adresini yazıp bağlanırsın.
- **PROFILE & LEAGUE:** Seviye, lig rütbesi, istatistikler, kahraman ustalığı, son maçlar ve unvanlar.
- **LOCKER:** Görünümler (skin) ve kafa/sırt aksesuarları.

Boş kalan yerleri botlar doldurur. Sonradan gelen oyuncu bir botun yerine geçer. Oyundan düşen oyuncunun yerine bot devam eder.

> İnternet üzerinden oynamak için sunucuyu kuran kişinin modemde UDP 7777 portunu yönlendirmesi gerekir. Windows ilk sunucu açılışında güvenlik duvarı izni isteyebilir; izin vermezsen yalnızca aynı bilgisayardan bağlanılabilir.

### Steam ile oynamak

Steam açıkken **HOST GAME → STEAM İLE KUR** sunucuyu Steam üzerinden açar. IP ya da port gerekmez; bağlantı Valve'ın sunucuları üzerinden kurulur.

- Lobide **DAVET ET (STEAM)** Steam'in davet penceresini açar. Arkadaşın daveti kabul edince oyun kendiliğinden bağlanır; arkadaşının da Steam'i ve oyunu açık olmalı.
- Davet penceresi açılmazsa lobideki **LOBİ KODU**na tıkla (kopyalanır) ve kodu arkadaşına gönder. Arkadaşın **JOIN GAME → STEAM LOBİ KODU** alanına yapıştırıp **KATIL**'a basar.
- Lobi arkadaşlara özel: yalnızca Steam arkadaşların katılabilir. En fazla 4 oyuncu.
- Şimdilik Valve'ın test kimliği (App ID 480, "Spacewar") kullanılıyor; Steam'de "Spacewar oynuyor" görünürsün. Oyunun kendi App ID'si gelince `Core/GameDefs.cs` içindeki `GameConst.SteamAppId` değiştirilir; build `steam_appid.txt` dosyasını kendisi yazar.
- Kod: `Core/SteamNet.cs` (lobi, davet, katılma) ve `Core/SteamTransport.cs` (Netcode için Steam bağlantısı).

### Kontroller

| Tuş | Eylem |
|---|---|
| WASD | Hareket |
| Fare | Nişan / kamera |
| Sol tık | Temel saldırı serisi. Tek tık ikili vuruş yapar; basılı tutunca ara vermeden vurmaya devam eder |
| Sağ tık | Yetenek (kısa bekleme, havada da çalışır) |
| R | Özel saldırı: dolar ve kendiliğinden çıkar. Dolarken vurulursan kesilir, yuvarlanırsan iptal olur |
| Shift + yön | Yuvarlan (her yöne): başlangıcı her şeyi savuşturur ve sersemlemeyi kırar. Havada da bir kez atılabilirsin |
| Shift, hemen ardından Space | Atılma zıplayışı (Deadlock gibi): yuvarlanmanın hızı havada korunur, uzağa uçarsın |
| Ctrl basılı | Koş: dayanıklılık harcar, bitince durur. Koşarken zıplarsan hızını korursun |
| Space | Zıpla; herkes havada bir kez daha zıplayabilir (havada sol tık: çevreye dönen vuruş, zıplama başına bir kez) |
| Ctrl ile koşarken sol tık | Koşu vuruşu: kısa bir atılma ve rakibi havaya kaldıran vuruş. Vuruş çıkınca zıplama, sağ tık ya da sol tık serisi hemen bağlanır |
| Yuvarlanma biterken sol tık | Kahramanın kendi atağı: seriye girmez (Tokmak omuz daldırır, Voltaj diz kayması yapar, Siren home-run ile uzağa fırlatır) |
| Vuruştan hemen sonra S (ya da A/D) + sol tık | Seriyi baştan başlat: fırlatan son vuruşu atlayıp rakibi yeniden kilitlersin. Zamanlaması dar |
| E | Arena eşyası: sandık/fıçı kaldır ya da bırak, amfiyi patlat, mangalı devir |
| Tab | Skor tablosu |
| Esc | Menü |

### Dövüş ritmi (ZombiRock / Brawl Busters gibi)

- **Vuruşlar ikişer gelir.** Tek sol tık bir ikili çıkarır: ilk vuruş rakibi kilitler (o sürede yuvarlanamaz), ikincisi kendiliğinden ve kesin gelir.
- **İkilinin arasında kaçış penceresi var.** İkinci vuruştan sonra rakip yuvarlanıp çıkabilir. Kaçmazsa sıradaki vuruş(lar) gelir.
- **Basılı tut, vurmaya devam et.** Sol tık basılıyken seri baştan başlayıp sonsuza kadar sürer; yetenekten, sersemlemeden ya da yuvarlanmadan sonra da kendiliğinden devam eder.
- **Açıcı vuruş her zaman kilitler.** İkilinin ilk vuruşu sersemletme azalmasından etkilenmez, ikinci vuruş her seferinde garanti gelir. Kaçış penceresi ikililerin arasındadır.
- **Okunur vuruşlar.** Her savuruş, silahın gittiği yönde kalın, parlak bir yay bırakır; isabetlerde büyük kıvılcım patlaması çıkar. Art arda isabetlerin sayısı nişangahın sağında görünür (2, 3, 4… VURUŞ).
- **Boşa vurmak da aynıdır.** Kimseye değmese de seri aynen devam eder; ceza yok.
- **Sıyrılma ve kontra.** Bir saldırının içinden tam zamanında yuvarlanırsan "SIYRILDI!" çıkar, biraz dayanıklılık geri gelir. Hemen sol tık: kahramanın kendi atağı, daha hızlı ve ağır **KONTRA** olarak.
- **Çatışma.** İki temel saldırı aynı anda çarpışırsa silahlar birbirine çarpar ("ÇATIŞMA!"): kimse hasar almaz, ikiniz de geri savrulursunuz.
- **Şarj kesme.** Özel saldırısını dolduran rakibe vurursan şarjı iptal olur ("KESİLDİ!"). Dolum sırasında yerde, saldırının düşeceği yeri gösteren bir halka çıkar. Herkes görür, kaçabilir.
- **Kimin ne yaptığı görünür.** Bir rakip yetenek kullanınca ya da özel saldırı doldururken o yeteneğin ikonu kafasının üstünde belirir.
- **Havadaki rakip.** Fırlatılan rakip yere düşene kadar vurulabilir; her vuruş onu biraz daha havaya kaldırır (en çok 3 kez, sonra "KOMBO BİTTİ" ve düşer). Yere düşünce kalkana kadar yalnızca yere çakan saldırılar (Tokmak'ın Yer Sarsıntısı) değer. Kalkarken yuvarlanabilir.
- **Sonsuz zincir yok.** Bir kombo rakibi en çok 3 kez kilitleyebilir; dördüncü açıcı vuruş kilitlemez ("KOMBO BİTTİ") ve rakip yuvarlanıp çıkabilir. Diğer art arda sersemletmeler kısalır (%100 → %55 → %30), sonra hedef kısa süre bağışık olur.

### Kombolar

Brawl Busters'taki gibi, iyi oynayınca rakibe hiç oynama fırsatı vermeyen ama sonsuz da olmayan zincirler:

- **Koşu açılışı:** Ctrl ile koş → sol tık (kısa atılıp havaya kaldırır) → Space → havada sol tık (havada vurur, yeniden kaldırır) → yere in → sol tık serisi.
- **Seri yeniden başlatma:** ikili → S + sol tık → ikili → S + sol tık → ikili. Fırlatan vuruşu atlayıp rakibi yakında tutarsın; üçüncü kilitten sonra kombo biter.
- **Fırlat ve kovala:** fırlatan vuruş (Voltaj'ın 4., Siren'in 2. vuruşu) → koşu vuruşu ya da zıplayıp hava vuruşu → yere inince seri.
- **Tokmak:** koşu vuruşu → sağ tık (zıplayıp yere çakar, havadakine de değer) → ikili.
- **Voltaj:** 1-2-3-4 (iki kilit) → Ctrl + sol tık → havada sol tık.
- **Siren:** 1-2 fırlatır → Ctrl + sol tık ile kovala → Space + sol tık.

### Kahramanlar

| Kahraman | Can / Hız / Zırh | Sol tık | Sağ tık | Shift / koşu sonrası sol tık | R (özel) |
|---|---|---|---|---|---|
| **TOKMAK**, Davulcu (Forvet / Blitzer gibi) | 1150 / 6.3 / %10 | 3 vuruş, 75–100 hasar. Sağ baget kilitler, sol kesin gelir; rakip kaçmazsa yavaş tepeden vuruş: kısa sersemletir, devamını garantilemez | Yer Sarsıntısı (2.2 sn): öne sıçrayıp çakar, 3.8 m çevreyi 0.6 sn sersemletir, sarsıntı 6.5 m ilerler, yerdekine ×1.8 | Omuz Daldırma: yolundakileri fırlatır | Son Davul (1 sn dolum, 7 sn): ileri atılıp çakar, 3.8 m içini fırlatır |
| **VOLTAJ**, Gitarist (Rocker gibi) | 880 / 6.9 / %5 | İkişer ikişer 4 geniş vuruş, 40–75 hasar. Sağ kilitler, sol kesin gelir; rakip kaçmazsa sağ kilitler, dönen 4. fırlatır | Yıldırım Solosu (2.2 sn): önüne 6.5 m geniş şimşek, 0.9 sn sersemletir | Diz Kayması: kayıp gitarla havaya kaldırır | Sonik Patlama (1.1 sn dolum, 6.5 sn): 5.2 m içindekileri savurur |
| **SIREN**, Beyzbolcu (Slugger gibi) | 720 / 5.8 / %0 | Tek tıkla 2 savuruş, 55–90 hasar. Sağdan kilitler, soldan gelen kesin gelir ve uçurur | Üçlü Top (2 sn): 3 güdümlü top, 28 m | Home Run: dönerek savurur, çok uzağa fırlatır | Büyük Vuruş (0.85 sn dolum, 8 sn): dev güdümlü top, 4 m patlama |

Lobide her yetenek, ne yaptığı ve sayılarıyla (bekleme, dolum, hasar, sersemletme, menzil, fırlatma) birlikte listelenir.

### Arena eşyaları (E)

- **Sandık / barut fıçısı:** Kaldır, sol tıkla fırlat.
- **Amfi yığını:** Yanındaki rakipleri savuran ses patlaması (25 sn bekleme).
- **Mangal:** Devrilince önüne yanan kor saçar; alan hasar verir ve yavaşlatır (30 sn bekleme).

### Profil ve lig (yerel)

- **Lig:** Mezar → Kemik → Demir → Gümüş → Altın → Obsidyen (her biri III, II, I kümeleri; küme başına 100 RP) → Kızıl Taç.
- **Puan:** Galibiyet +25, mağlubiyet −18, beraberlik +3, MVP bonusu. Botlara karşı kolayda ×0.5, zorda ×1.3.
- **Seviye ve ustalık:** Her maç XP verir. Kahraman ustalığı o kahramanla oynadıkça artar.
- **Unvanlar:** Galibiyet, nakavt, MVP, seri ve rütbe hedefleriyle açılır. Lobide diğer oyuncular seviyeni ve rütbeni görür.
- Kayıt dosyası: `%USERPROFILE%\AppData\LocalLow\Gravemosh\GRAVEMOSH\profile.json`.

### Moda (Locker)

- Her kahramana 4 görünüm. İkisi seviyeyle, en gösterişlisi Gümüş ligde açılır.
- Kafa: Keçi Boynuzu, Mezarcı Şapkası, Diken Taç, Kırık Hale (Altın lig).
- Sırt: Yol Tabutu, Yarasa Kanatları, Kemikhane Kanatları (Obsidyen lig).
- Botlar da rastgele giyinir.
- Karakteri fareyle sürükleyerek ya da A/D ile her yönden döndürebilirsin.

## Proje

- **Motor:** Unity 6000.0.42f1 (URP), Netcode for GameObjects (sunucu yetkili), AI Navigation (bot yol bulma).
- **Unity projesi:** depoyu klonladığın klasör (`git clone https://github.com/alperyayla1/gravemosh.git`). Unity Hub'da "Add project from disk" ile açılır.
- **Sahne ve derleme:** Unity menüsünde **RUCKUS → 1) Kur** sahneyi, malzemeleri, prefabları ve NavMesh'i yeniden üretir. **RUCKUS → 2) Kur ve Windows için derle** bunlara ek olarak `Build\Gravemosh.exe` dosyasını derler.
- **Kodlar:** `Assets/Ruckus/Scripts/`
  - `Core`: oyun açılışı, ayarlar, girdi, dil (`Loc.cs`), profil ve lig (`Profile.cs`)
  - `Gameplay`: dövüşçü, kahraman kitleri, maç yönetimi, arena eşyaları, mermiler ve alanlar
  - `AI`: bot beyni
  - `Net`: oyuncu bağlantısı
  - `Visual`: animasyon, efektler, kamera, kozmetik (`Cosmetics.cs`)
  - `UI`: menü, lobi, HUD, skor, profil ve dolap ekranları
  - `Editor`: kurulum ve derleme
- **Grafikler:** Modeller, kahraman portreleri ve aksesuarlar Blender betikleriyle üretildi (`Art/Blender`). Logo ve lig amblemleri `Art/gen_ui.py`, yetenek ikonları ve arayüz simgeleri `Art/gen_icons.py` ile üretildi.

### Grafikleri yeniden üretmek

Blender 4.5 gerekir:

```
blender -b --factory-startup -P Art/Blender/heroes.py -- render   # kahraman modelleri + portreler
blender -b --factory-startup -P Art/Blender/arena.py -- all       # arena + eşyalar
blender -b --factory-startup -P Art/Blender/cosmetics.py          # kozmetik aksesuarlar
python Art/gen_ui.py Assets/Ruckus/Resources/UI Assets/Ruckus/Resources/Fonts/PirataOne-Regular.ttf   # logo + lig amblemleri
python Art/gen_icons.py                                           # yetenek ikonları + profil/dolap simgeleri
```

Ardından Unity'de **RUCKUS → 1) Kur** çalıştırılır.

### Test için komut satırı

```
Gravemosh.exe -autotest -windowed -shots <klasör>             # otomatik maç + ekran görüntüleri
Gravemosh.exe -autohost 2 -port 7777                          # sunucu kur, 1 oyuncu gelince maçı başlat
Gravemosh.exe -autojoin 127.0.0.1 -port 7777                  # sunucuya otomatik katıl
Gravemosh.exe -lang tr                                        # Türkçe başlat
Gravemosh.exe -steamhost -mute -windowed                      # Steam'de sunucu + lobi aç, sonucu log'a yaz
```

## Lisanslar ve katkılar

- **Müzik:** nene (CC0): "Boss Battle #9 [Metal]", "Fight for Better Future", "Short Theme". Zander Noriega (CC-BY 3.0): "Dragged Through Hellfire", "Ironbound", "Fight Them Until We Can't". Hepsi OpenGameArt.org'dan.
- **Ses efektleri:** `Art/gen_audio_v3.py` ile tamamen sentezlendi, dışarıdan ses kullanılmadı. Tokmak'ın vuruşları davul, Voltaj'ınkiler distorsiyonlu gitar, Siren'inkiler çivili tahta sopa sesi. Voltaj'ın R sesi Kenney (CC0) "forceField" kaydı. (Eski Kenney CC0 sesleri `Art/gen_audio_v2.py` ile üretilmişti.)
- **Yazı tipleri:** Pirata One ve Barlow Condensed (SIL Open Font License).
- **Steam:** Steamworks.NET (Riley Labrecque, MIT lisansı) ve Valve'ın steam_api kütüphanesi.
