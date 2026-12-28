# Security

## Reporting

Please do not open a public issue for a vulnerability. Use **Security → Report a vulnerability** on this repository.

## What to know

- SoloTab runs without admin rights and writes only to `%LOCALAPPDATA%\SoloTab`, your own Start menu and desktop, and your own part of the registry.
- Pages are shown by Microsoft Edge WebView2, which Windows keeps up to date. A page has the same limits as in Edge.
- Sign-ins and saved passwords are kept by WebView2 in `%LOCALAPPDATA%\SoloTab\web`, in a separate profile for each program. Anyone who can use your Windows account can use them, as with any browser.
- A page can hand only `http`, `https`, `mailto` and `tel` addresses to Windows through SoloTab.
- uBlock Origin Lite is downloaded from its own GitHub releases when you turn on ad blocking, and its SHA-256 is compared with the one GitHub gives.
- SoloTab has no address bar. Before you type a password, check where you are: right-click the page and choose **Copy page link**.

---

# Güvenlik

Açığı herkese açık bir issue olarak yazma; bu deponun **Security → Report a vulnerability** bölümünü kullan.

- SoloTab yönetici yetkisi istemez. Yalnız `%LOCALAPPDATA%\SoloTab` klasörüne, senin Başlat menüne ve masaüstüne, kayıt defterinin sana ait bölümüne yazar.
- Sayfaları, Windows'un güncel tuttuğu Microsoft Edge WebView2 gösterir. Bir sayfanın yetkisi Edge'dekiyle aynıdır.
- Oturumları ve kayıtlı şifreleri WebView2, `%LOCALAPPDATA%\SoloTab\web` içinde her program için ayrı profilde tutar. Windows hesabını kullanabilen biri, her tarayıcıda olduğu gibi bunları da kullanabilir.
- Bir sayfa, SoloTab üzerinden Windows'a yalnız `http`, `https`, `mailto` ve `tel` adresi açtırabilir.
- uBlock Origin Lite, reklam engellemeyi açınca kendi GitHub sayfasından indirilir ve SHA-256 özeti GitHub'ın verdiğiyle karşılaştırılır.
- SoloTab'da adres çubuğu yoktur. Şifre yazmadan önce nerede olduğuna bak: sayfaya sağ tıkla, **Sayfa bağlantısını kopyala**'yı seç.
