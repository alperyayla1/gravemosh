# GRAVEMOSH

Geliştirme aşamasında. Oyun varsayılan olarak İngilizcedir; **Settings → Language** ile Türkçeye geçilir.

## Oyna

Unity'de derledikten sonra `Build\Gravemosh.exe` dosyasını çalıştır.

- **HOST GAME:** Kendi bilgisayarında sunucu açarsın. Arkadaşların lobide görünen IP ile katılır. Varsayılan port UDP 7777'dir.
- **JOIN GAME:** Sunucu kuran kişinin IP adresini yazıp bağlanırsın.

> İnternet üzerinden IP ile oynamak için sunucuyu kuran kişinin modemde UDP 7777 portunu yönlendirmesi gerekir. Windows ilk sunucu açılışında güvenlik duvarı izni isteyebilir; izin vermezsen yalnızca aynı bilgisayardan bağlanılabilir.

### Steam ile oynamak

Steam açıkken **HOST GAME → STEAM İLE KUR** sunucuyu Steam üzerinden açar. IP ya da port gerekmez; bağlantı Valve'ın sunucuları üzerinden kurulur.

- Lobide **DAVET ET (STEAM)** Steam'in davet penceresini açar. Arkadaşın daveti kabul edince oyun kendiliğinden bağlanır; arkadaşının da Steam'i ve oyunu açık olmalı.
- Davet penceresi açılmazsa lobideki **LOBİ KODU**na tıkla (kopyalanır) ve kodu arkadaşına gönder. Arkadaşın **JOIN GAME → STEAM LOBİ KODU** alanına yapıştırıp **KATIL**'a basar.
- Lobi arkadaşlara özel: yalnızca Steam arkadaşların katılabilir.
- Şimdilik Valve'ın test kimliği (App ID 480, "Spacewar") kullanılıyor; Steam'de "Spacewar oynuyor" görünürsün. Oyunun kendi App ID'si gelince `Core/GameDefs.cs` içindeki `GameConst.SteamAppId` değiştirilir; build `steam_appid.txt` dosyasını kendisi yazar.
- Kod: `Core/SteamNet.cs` (lobi, davet, katılma) ve `Core/SteamTransport.cs` (Netcode için Steam bağlantısı).

## Proje

- **Motor:** Unity 6000.0.42f1 (URP), Netcode for GameObjects, AI Navigation.
- **Unity projesi:** depoyu klonladığın klasör (`git clone https://github.com/alperyayla1/gravemosh.git`). Unity Hub'da "Add project from disk" ile açılır.
- **Sahne ve derleme:** Unity menüsünde **RUCKUS → 1) Kur** sahneyi ve gereken her şeyi yeniden üretir. **RUCKUS → 2) Kur ve Windows için derle** bunlara ek olarak `Build\Gravemosh.exe` dosyasını derler.
- **Kodlar:** `Assets/Ruckus/Scripts/` (`Core`, `Gameplay`, `AI`, `Net`, `Visual`, `UI`, `Editor`).
- **Grafikler:** `Art/` klasöründeki Blender ve Python betikleriyle üretilir. Betikleri değiştirdikten sonra Unity'de **RUCKUS → 1) Kur** çalıştırılır.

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
- **Ses efektleri:** Kendi ürettiğimiz sesler ve Kenney (CC0) kayıtları.
- **Yazı tipleri:** Pirata One ve Barlow Condensed (SIL Open Font License).
- **Steam:** Steamworks.NET (Riley Labrecque, MIT lisansı) ve Valve'ın steam_api kütüphanesi.
