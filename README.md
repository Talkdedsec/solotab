<div align="center">

<img src="assets/solotab.png" width="112" alt="SoloTab logo: a green window with a single tab">

# SoloTab

**Turn any website into a Windows program.**<br>
Type its address. It gets its own window, its own icon and a place in the Start menu.

[![Build](https://github.com/Talkdedsec/solotab/actions/workflows/build.yml/badge.svg)](https://github.com/Talkdedsec/solotab/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/Talkdedsec/solotab?label=release&color=b6ff00&labelColor=141414)](https://github.com/Talkdedsec/solotab/releases/latest)
![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-b6ff00?labelColor=141414)
[![MIT license](https://img.shields.io/badge/license-MIT-b6ff00?labelColor=141414)](LICENSE)

[**Download**](https://github.com/Talkdedsec/solotab/releases/latest) · [**Website**](https://talkdedsec.github.io/solotab/) · [What it cannot do](#what-it-cannot-do) · [FAQ](#faq) · [Türkçe](README.tr.md)

<img src="docs/img/window.png" width="860" alt="The SoloTab window: six sites as coloured cards on the left, the settings of one program on the right">

</div>

## Why SoloTab

- **Nothing to install.** One 1.2 MB file. No Node, no Rust, no command line.
- **It looks like a real program.** SoloTab takes the name and icon from the site itself, and Windows gives each one its own taskbar button.
- **Two accounts, two programs.** Every program keeps its own sign-in, so you can add the same site twice.
- **Links go where they belong.** Links to other sites open in your normal browser. Sign-in windows stay inside.
- **Several sites, one engine.** Your programs share one web engine instead of starting one each, which saves memory.

## Get started

1. Download `SoloTab.exe` from the [latest release](https://github.com/Talkdedsec/solotab/releases/latest) and open it. It does not need admin rights.
2. Type an address such as `youtube.com` and choose **Add**.
3. Change the name, icon or settings if you like, then choose **Create program**.

The site opens in its own window. From then on you can start it from the Start menu, the desktop or the taskbar.

> [!NOTE]
> The file is not code-signed yet, so Windows SmartScreen may warn about it. Every release lists the file's SHA-256, and you can always [build it yourself](#build-it-yourself).

<img src="docs/img/site.png" width="760" alt="Wikipedia in its own window, with no address bar or tabs">

## Settings for each program

| Setting | What it does | At first |
|---|---|---|
| **Block ads** | Downloads [uBlock Origin Lite](https://github.com/uBlockOrigin/uBOL-home) from its own releases and uses it in this program | Off |
| **Open other sites in the browser** | Only this site stays in the window | On |
| **Keep running when closed** | The program stays next to the clock | Off |
| **Sleep when minimised** | Pauses the page after a minute. Sites with notifications, an unread count or sound stay awake | Off |
| **Start with Windows** | Ready when the computer starts | Off |
| **Shortcut on the desktop** | The Start menu always has one | On |

## In the window

| Do this | To |
|---|---|
| Right-click the title bar | Keep on top, mute, open in browser, settings |
| <kbd>Ctrl</kbd>+<kbd>F</kbd> | Find in the page |
| <kbd>Ctrl</kbd>+<kbd>+</kbd> / <kbd>-</kbd> | Zoom. It is remembered |
| <kbd>F11</kbd> | Full screen |
| <kbd>Alt</kbd>+<kbd>Home</kbd> | Back to the first page |

If a site puts its unread count in the page title, SoloTab shows it on the taskbar button.

## What it cannot do

- **Google may refuse to sign you in** inside programs like this one. That is Google's decision and SoloTab does not try to get around it.
- **Ad blocking is not perfect.** It was tested with ad scripts on a test page, not with video ads on YouTube.
- **It is not lighter than a browser tab.** One site used about 550 MB in our test, nearly all of it the page and the web engine.
- **It has been tested on Windows 11 only.** Windows 10 has the parts it needs but has not been tried.

## FAQ

<details>
<summary><b>What does it use to show the pages?</b></summary>

Microsoft Edge WebView2, which comes with Windows 11 and is kept up to date by Windows. If it is missing, SoloTab offers to open Microsoft's download page.
</details>

<details>
<summary><b>Does it collect anything?</b></summary>

No. There is no account and no telemetry. SoloTab asks the site itself for its name and icon, not an icon service. With ad blocking on, it also checks GitHub for a new version of uBlock Origin Lite, at most once a week. The web component is Microsoft's and follows Microsoft's own privacy terms.
</details>

<details>
<summary><b>How much memory does it save?</b></summary>

With GitHub, Wikipedia and YouTube open, sharing one engine used about 1,200 MB in 14 processes, against 1,530 MB in 24 processes with one engine each. With a single site there is no saving.
</details>

<details>
<summary><b>How do I update it?</b></summary>

Close SoloTab, download the new `SoloTab.exe` from the [latest release](https://github.com/Talkdedsec/solotab/releases/latest) and open it. Your programs and sign-ins stay. A program that is open uses the new version the next time it starts; if it keeps running next to the clock, choose **Exit** there first.
</details>

<details>
<summary><b>How do I remove a program?</b></summary>

Open its settings in SoloTab and choose **Remove**, or uninstall it from Windows Settings like any other program. Its sign-in and data are deleted too.
</details>

<details>
<summary><b>How do I remove SoloTab itself?</b></summary>

Remove your programs first, close SoloTab, then delete `SoloTab.exe` and the `%LOCALAPPDATA%\SoloTab` folder.
</details>

<details>
<summary><b>How is it different from Pake and nativefier?</b></summary>

[Pake](https://github.com/tw93/Pake) builds separate programs that you can hand out, also for macOS and Linux. [nativefier](https://github.com/nativefier/nativefier) did that with Electron and is no longer maintained. SoloTab is for your own Windows computer: no building, a window instead of commands, and settings you can change later. It contains no code from either.
</details>

Something does not work? [Open an issue](https://github.com/Talkdedsec/solotab/issues) with the site's address and your Windows version. For a security problem, follow [SECURITY.md](SECURITY.md) instead.

## Build it yourself

You need the .NET 10 SDK. The result runs on the .NET Framework 4.8 that is part of Windows.

```powershell
dotnet build -c Release
```

The program is `bin\Release\net48\SoloTab.exe`. To run its checks without touching your own programs, give it an empty folder:

```powershell
$env:SOLOTAB_HOME = "$env:TEMP\solotab-test"
Start-Process bin\Release\net48\SoloTab.exe '--selftest report.txt' -Wait   # add --net to use real sites too
Get-Content report.txt
Remove-Item Env:SOLOTAB_HOME
```

## Credits

SoloTab contains the [WebView2 SDK](https://www.nuget.org/packages/Microsoft.Web.WebView2) libraries; see [THIRD-PARTY.txt](THIRD-PARTY.txt). uBlock Origin Lite is a separate GPL-3.0 project and is not part of SoloTab. Site names and logos belong to their owners, who have no connection with SoloTab.

The second picture shows [“Aurora” on Wikipedia](https://en.wikipedia.org/wiki/Aurora), [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/). The four photos in the picture are by [AstroAnthony](https://commons.wikimedia.org/wiki/File:Flames_in_the_sky.jpg) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)), [W.carter](https://commons.wikimedia.org/wiki/File:G5_aurora_over_Tuntorp,_Lysekil_Municipality_15.jpg) ([CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/)), the US Air Force and NASA (public domain).

---

<div align="center">

<a href="https://talkdedsec.com"><img src="docs/img/talkdedsec.png" width="72" alt="Talkdedsec"></a>

Made by **Talkdedsec**<br>
[talkdedsec.com](https://talkdedsec.com) · [github.com/Talkdedsec](https://github.com/Talkdedsec) · [MIT License](LICENSE)

</div>
