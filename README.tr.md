<div align="center">

<img src="assets/solotab.png" width="112" alt="SoloTab logosu: içinde tek sekme olan yeşil pencere">

# SoloTab

**İstediğin siteyi Windows programına çevir.**<br>
Adresini yaz. Kendi penceresi, kendi simgesi ve Başlat menüsünde yeri olsun.

[![Derleme](https://github.com/Talkdedsec/solotab/actions/workflows/build.yml/badge.svg)](https://github.com/Talkdedsec/solotab/actions/workflows/build.yml)
[![Sürüm](https://img.shields.io/github/v/release/Talkdedsec/solotab?label=s%C3%BCr%C3%BCm&color=b6ff00&labelColor=141414)](https://github.com/Talkdedsec/solotab/releases/latest)
![Windows 10 ve 11](https://img.shields.io/badge/Windows-10%20%7C%2011-b6ff00?labelColor=141414)
[![MIT lisansı](https://img.shields.io/badge/lisans-MIT-b6ff00?labelColor=141414)](LICENSE)

[**İndir**](https://github.com/Talkdedsec/solotab/releases/latest) · [**Site**](https://talkdedsec.github.io/solotab/) · [Neyi yapamaz](#neyi-yapamaz) · [Sık sorulanlar](#sık-sorulanlar) · [English](README.md)

<img src="docs/img/window.tr.png" width="860" alt="SoloTab penceresi: solda renkli kartlar halinde altı site, sağda bir programın ayarları">

</div>

## Neden SoloTab

- **Kurulum yok.** 1,2 MB'lık tek dosya. Node, Rust veya komut satırı gerekmez.
- **Gerçek program gibi görünür.** Adı ve simgeyi sitenin kendisinden alır, Windows her birine ayrı görev çubuğu düğmesi verir.
- **İki hesap, iki program.** Her programın oturumu ayrıdır, aynı siteyi iki kez ekleyebilirsin.
- **Bağlantılar doğru yerde açılır.** Başka sitelerin bağlantıları normal tarayıcına gider. Giriş pencereleri içeride kalır.
- **Çok site, tek motor.** Programların ayrı ayrı web motoru başlatmaz, birini paylaşır. Böylece bellek daha az dolar.

## Başlarken

1. [Son sürümden](https://github.com/Talkdedsec/solotab/releases/latest) `SoloTab.exe` dosyasını indirip aç. Yönetici izni istemez.
2. `youtube.com` gibi bir adres yaz, **Ekle**'ye bas.
3. İstersen adını, simgesini veya ayarlarını değiştir, sonra **Programı oluştur**'a bas.

Site kendi penceresinde açılır. Bundan sonra Başlat menüsünden, masaüstünden veya görev çubuğundan başlatabilirsin.

> [!NOTE]
> Dosya henüz imzalı değil, bu yüzden Windows SmartScreen uyarı gösterebilir. Her sürümde dosyanın SHA-256 özeti yazar, istersen [kendin de derleyebilirsin](#kendin-derle).

<img src="docs/img/site.tr.png" width="760" alt="Vikipedi kendi penceresinde, adres çubuğu ve sekmeler olmadan">

## Her programın ayarları

| Ayar | Ne yapar | Başta |
|---|---|---|
| **Reklamları engelle** | [uBlock Origin Lite](https://github.com/uBlockOrigin/uBOL-home) eklentisini kendi yayın sayfasından indirir ve bu programda kullanır | Kapalı |
| **Başka siteleri tarayıcıda aç** | Pencerede yalnız bu site kalır | Açık |
| **Kapatınca arka planda çalışsın** | Program saatin yanında durur | Kapalı |
| **Küçültünce uyusun** | Sayfayı bir dakika sonra durdurur. Bildirimi, okunmamış sayısı veya sesi olan siteler uyumaz | Kapalı |
| **Windows ile başlat** | Bilgisayar açılınca hazır olur | Kapalı |
| **Masaüstüne kısayol koy** | Başlat menüsünde her zaman bulunur | Açık |

## Pencerede

| Bunu yap | Şu olur |
|---|---|
| Pencere başlığına sağ tıkla | Hep üstte tut, sesi kapat, tarayıcıda aç, ayarlar |
| <kbd>Ctrl</kbd>+<kbd>F</kbd> | Sayfada ara |
| <kbd>Ctrl</kbd>+<kbd>+</kbd> / <kbd>-</kbd> | Yakınlaştır, uzaklaştır. Hatırlanır |
| <kbd>F11</kbd> | Tam ekran |
| <kbd>Alt</kbd>+<kbd>Home</kbd> | İlk sayfaya dön |

Site okunmamış sayısını sayfa başlığına yazıyorsa SoloTab bunu görev çubuğu düğmesinde gösterir.

## Neyi yapamaz

- **Google, girişi reddedebilir.** Bu tür programlarda girişe izin verip vermemek Google'ın kararıdır, SoloTab bunu aşmaya çalışmaz.
- **Reklam engelleme kusursuz değildir.** Bir deneme sayfasındaki reklam dosyalarıyla denendi, YouTube'daki video reklamlarla denenmedi.
- **Tarayıcı sekmesinden hafif değildir.** Denememizde tek site yaklaşık 550 MB kullandı; bunun neredeyse tamamı sayfa ve web motoru.
- **Yalnız Windows 11'de denendi.** Gereken parçalar Windows 10'da da var ama orada denenmedi.

## Sık sorulanlar

<details>
<summary><b>Sayfaları ne ile gösteriyor?</b></summary>

Windows 11 ile gelen ve Windows'un güncel tuttuğu Microsoft Edge WebView2 ile. Bilgisayarda yoksa SoloTab, Microsoft'un indirme sayfasını açmayı önerir.
</details>

<details>
<summary><b>Veri topluyor mu?</b></summary>

Hayır. Hesap ve kullanım takibi yok. Adı ve simgeyi bir simge hizmetinden değil, sitenin kendisinden ister. Reklam engelleme açıksa en çok haftada bir, uBlock Origin Lite'ın yeni sürümü var mı diye GitHub'a bakar. Web bileşeni Microsoft'undur ve Microsoft'un kendi gizlilik koşullarına uyar.
</details>

<details>
<summary><b>Ne kadar bellek kazandırıyor?</b></summary>

GitHub, Wikipedia ve YouTube açıkken ortak motor 14 işlemde yaklaşık 1.200 MB kullandı; her siteye ayrı motorla bu 24 işlemde 1.530 MB'tı. Tek site açıkken kazanç yok.
</details>

<details>
<summary><b>Nasıl güncellerim?</b></summary>

SoloTab'ı kapat, [son sürümden](https://github.com/Talkdedsec/solotab/releases/latest) yeni `SoloTab.exe` dosyasını indirip aç. Programların ve oturumların kalır. Açık olan program, yeni sürümü bir sonraki açılışında kullanır; saatin yanında çalışıyorsa önce oradaki simgesinden **Çıkış**'ı seç.
</details>

<details>
<summary><b>Bir programı nasıl silerim?</b></summary>

SoloTab'da ayarlarını açıp **Sil**'e bas ya da Windows Ayarları'ndan herhangi bir program gibi kaldır. Oturumu ve verileri de silinir.
</details>

<details>
<summary><b>SoloTab'ın kendisini nasıl silerim?</b></summary>

Önce programlarını sil, SoloTab'ı kapat, sonra `SoloTab.exe` dosyasını ve `%LOCALAPPDATA%\SoloTab` klasörünü sil.
</details>

<details>
<summary><b>Pake ve nativefier'dan farkı ne?</b></summary>

[Pake](https://github.com/tw93/Pake), macOS ve Linux dahil, başkalarına dağıtabileceğin ayrı programlar üretir. [nativefier](https://github.com/nativefier/nativefier) bunu Electron ile yapıyordu, artık geliştirilmiyor. SoloTab kendi Windows bilgisayarın içindir: derleme yok, komut yerine pencere var, ayarları sonradan değiştirebilirsin. İkisinden de kod içermez.
</details>

Çalışmayan bir şey mi var? Sitenin adresi ve Windows sürümünle birlikte [bir issue aç](https://github.com/Talkdedsec/solotab/issues). Güvenlik sorunu için [SECURITY.md](SECURITY.md) dosyasını izle.

## Kendin derle

.NET 10 SDK gerekir. Çıkan program, Windows'un parçası olan .NET Framework 4.8 ile çalışır.

```powershell
dotnet build -c Release
```

Program `bin\Release\net48\SoloTab.exe` olur. Kendi programlarına dokunmadan denetlemek için boş bir klasör ver:

```powershell
$env:SOLOTAB_HOME = "$env:TEMP\solotab-test"
Start-Process bin\Release\net48\SoloTab.exe '--selftest report.txt' -Wait   # gerçek siteler için --net ekle
Get-Content report.txt
Remove-Item Env:SOLOTAB_HOME
```

## Kaynaklar

SoloTab, [WebView2 SDK](https://www.nuget.org/packages/Microsoft.Web.WebView2) kitaplıklarını içerir; bkz. [THIRD-PARTY.txt](THIRD-PARTY.txt). uBlock Origin Lite ayrı bir GPL-3.0 projesidir ve SoloTab'ın parçası değildir. Site adları ve logoları sahiplerinindir, SoloTab ile bağlantıları yoktur.

İkinci görselde [Vikipedi'nin “Kapadokya” sayfası](https://tr.wikipedia.org/wiki/Kapadokya) görünüyor, [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). O sayfadaki haritanın Türkçesini [Hedda Gabler](https://commons.wikimedia.org/wiki/File:Map_Anatolia_ancient_regions-tr.svg) hazırladı ([CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/)), [aslı](https://commons.wikimedia.org/wiki/File:Map_Anatolia_ancient_regions-en.svg) MinisterForBadTimes, Emok ve Roke'un ([CC BY-SA 3.0](https://creativecommons.org/licenses/by-sa/3.0/)).

---

<div align="center">

<a href="https://talkdedsec.com"><img src="docs/img/talkdedsec.png" width="72" alt="Talkdedsec"></a>

**Talkdedsec** yaptı<br>
[talkdedsec.com](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec) · [MIT Lisansı](LICENSE)

</div>
