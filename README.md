<p align="center"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/header-night.jpg"><img src="docs/header.jpg" alt="Oasis Play" width="100%"></picture></p>

<p align="center"><b>English</b> · <a href="#عربي">عربي</a></p>

# Oasis Play

One setup that turns a Windows or Linux PC, or a handheld like the Steam Deck, into a game console for your own games.

[![Latest release](https://img.shields.io/github/v/release/SogiKingu/oasis-play?label=release)](https://github.com/SogiKingu/oasis-play/releases/latest)
[![License: GPL-3.0](https://img.shields.io/github/license/SogiKingu/oasis-play)](LICENSE)
[![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6)](#install)
[![Linux](https://img.shields.io/badge/Linux-SteamOS%20%7C%20Bazzite%20%7C%20Mint%20%7C%20CachyOS-FCC624)](#install)

> [!WARNING]
> **Oasis Play is new and still in development.** You may run into problems, and things may change from one version to the next.
> It gets better with every release, and your feedback helps: [open an issue](https://github.com/SogiKingu/oasis-play/issues) or email **[oasisplay.app@gmail.com](mailto:oasisplay.app@gmail.com)**.
> Keep a backup of your saves (Settings › Saves and backup › Backup).
>
> **On Windows 11?** Read [Smart App Control](#windows-smart-app-control) before you install.

**Contents:** [Screenshots](#screenshots) · [Features](#features) · [Install](#install) · [Where your files go](#where-your-files-go) · [Windows: Smart App Control](#windows-smart-app-control) · [For developers](#for-developers) · [Issues and ideas](#issues-and-ideas) · [License and credits](#license-and-credits)

## Screenshots

| The games: row | Grid | Shelves |
|---|---|---|
| <img src="docs/screenshots/games-row-en.jpg" alt="The games in a row" width="280"> | <img src="docs/screenshots/games-grid-en.jpg" alt="The games in a grid" width="280"> | <img src="docs/screenshots/games-shelves-en.jpg" alt="The systems on shelves" width="280"> |
| **A game's page: its own settings** | **Settings: systems and emulators** | **Light look** |
| <img src="docs/screenshots/game-page-en.jpg" alt="A game's page with its settings" width="280"> | <img src="docs/screenshots/settings-en.jpg" alt="Settings, systems and emulators" width="280"> | <img src="docs/screenshots/games-light-en.jpg" alt="The games in the light look" width="280"> |
| **The in-game menu** | **The setup: welcome** | **The setup: your systems** |
| <img src="docs/screenshots/in-game-menu-en.jpg" alt="The in-game menu" width="280"> | <img src="docs/screenshots/setup-welcome-en.jpg" alt="The setup's first step" width="280"> | <img src="docs/screenshots/setup-systems-en.jpg" alt="The setup picks your systems" width="280"> |

## Features

- One setup for 25 systems, from NES to PS3, Wii U and Switch: five short steps, in the same look as the rest
- One program: your games and Settings in one window, open at once
- Three ways to see your games: a row, a grid or shelves; favourites, last played, and games to play with friends
- A page for each game: what it is, its own settings (resolution, 16:9, screen look) and its cheats
- Dark or light, Arabic or English, switched from the top bar in a second; everything is in both languages
- A controller, a keyboard or a mouse on every screen
- Emulators downloaded from their official sources; their updates come in the background, and the update button shows what is new
- Settings picked for your PC, handheld or TV, with no questions
- An in-game menu on any controller, opened with the button you pick (Home by default) or Ctrl+Shift+M: save, load, rewind, cheats, close
- "Who's playing?": players with their own saves, and children's accounts with play time
- Clear messages when something is wrong (no games found, no internet, a game that did not start), with what to do next
- Windows: a PC without Vulkan gets RetroArch games on Direct3D 11 by itself
- Saves on your PC, in OneDrive, Google Drive or Dropbox, or on your server
- Saves from emulators you used before, copied in during the setup
- Games from EmuDeck, RetroDECK, RetroBat, LaunchBox or ES-DE: kept where they are, copied or moved, with a way back
- Patches, cheats and mods for each game, switched on with a tick
- Covers and game info, RetroAchievements, and Oasis Play in Steam
- Updates itself, and repairs itself with one press

Everything above works the same on Windows and Linux, unless it says otherwise.

## Install

**Windows 10 or 11 (64-bit)**

1. Download **OasisPlay-Windows-x.y.z.zip** from the [latest release](https://github.com/SogiKingu/oasis-play/releases/latest).
2. Right-click it › **Extract All**.
3. Open the folder and run **Setup.exe**. If Windows says it is unknown: **More info** › **Run anyway**.
4. Follow the steps and press **Install**.
5. Open **Oasis Play** from the desktop.

Or paste this in PowerShell, which does steps 1 to 3 for you:

```powershell
irm https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.ps1 | iex
```

**Linux (SteamOS, Bazzite, Mint, CachyOS)**

1. Open a terminal. On a Steam Deck: **Desktop Mode** › **Konsole**.
2. Paste this and press Enter:
   ```bash
   curl -fsSL https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.sh | bash
   ```
3. Follow the steps and press **Install**.
4. Open **Oasis Play** from the app menu or the desktop.

## Where your files go

Everything lives in the folder you chose in the setup. If your games are in another folder (or on another drive), the same system folders are made there.
New games show up the next time you open Oasis Play.

```text
Oasis Play folder/
├── Games/
│   ├── PS1/                    .chd  .cue  .pbp  .m3u
│   ├── PS2/                    .iso  .chd  .cso
│   ├── PS3/                    game folders (with PS3_GAME inside) or decrypted .iso
│   ├── PS3 Updates & DLC/      .pkg (PSN games, updates, DLC) and .rap licenses
│   ├── PSP/                    .iso  .cso  .chd
│   ├── Switch/                 .nsp  .xci  .nsz
│   ├── Switch 2/
│   ├── Switch Updates & DLC/   .nsp
│   ├── Wii U/                  game folders (code, content, meta) or .wua  .wud  .wux
│   ├── Wii U Updates & DLC/    update and DLC folders (code, content, meta)
│   ├── Wii/                    .rvz  .iso  .wbfs
│   ├── GameCube/               .rvz  .iso
│   ├── NES/  SNES/  N64/  DS/  3DS/  Game Boy/  Game Boy Color/  GBA/
│   └── Master System/  Game Gear/  Genesis/  Sega 32X/  Sega CD/  Saturn/  Dreamcast/  MSX/
├── BIOS/
│   ├── PS1/                    one PS1 BIOS, like SCPH1001.BIN (512 KB)
│   ├── PS2/                    one PS2 BIOS .bin (about 4 MB)
│   ├── PS3/                    PS3UPDAT.PUP (official PS3 firmware)
│   ├── Switch/
│   │   ├── Keys/               prod.keys  (title.keys optional)
│   │   └── Firmware/           firmware .zip or a folder of .nca files
│   ├── Dreamcast/              dc_boot.bin  dc_flash.bin
│   └── RetroArch/              Sega CD: bios_CD_U.bin / bios_CD_E.bin / bios_CD_J.bin
│       │                       Saturn:  mpr-17933.bin / sega_101.bin
│       └── melonDS DS/         bios7.bin  bios9.bin  firmware.bin (optional)
└── Emulators/
    └── Cemu/                   keys.txt (only for encrypted Wii U games)
```

- **BIOS, firmware and keys:** choose the folder that has them during the setup, and each file goes where it belongs. Each BIOS folder has a README with the file names.
- **More than one disc:** put the discs in a folder with a `.m3u` file that lists them.
- **Translated or modded copies:** name them `<game> - AR` or `<game> - Mod`, next to the game.
- **PS3 and Wii U updates and DLC:** put them in their *Updates & DLC* folder, then press **Install new** on the emulator's page in Settings.

## Windows: Smart App Control

**What it is.** Smart App Control (SAC) is a Windows 11 feature that blocks programs Windows does not recognize.
It blocks many files of Oasis Play and the emulators, because they are not digitally signed.
That is not because they are harmful: free, open-source projects often cannot pay for code signing.
With SAC on, the setup or the games may not open. Oasis Play tells you when it is on.

**How to turn it off**

1. Open **Start** and type **Windows Security**, then open it.
2. Go to **App & browser control**.
3. Under **Smart App Control**, click **Smart App Control settings**.
4. Choose **Off**, and confirm.
5. Run the setup again, or open Oasis Play.

**What turning it off means**

- Microsoft Defender Antivirus keeps protecting your PC. Only the extra check on unknown programs stops.
- **On older Windows 11 versions, you cannot turn SAC back on** without resetting or reinstalling Windows.
- On up-to-date Windows 11, you can turn it back on from the same page later. Oasis Play will not work while it is on.
- Windows 10 does not have SAC: nothing to do there.

We are working on a way to make Oasis Play run with SAC on.

## For developers

**Layout**

- `installer/`: the Windows setup's steps (PowerShell, run hidden by the setup) and `Setup.exe`'s source
- `payload/`: what goes on the player's PC: the game launcher, the in-game menu, the systems and the games screen's pictures
- `linux/OasisPlay/`: Oasis Play itself, Windows and Linux: the games screen, the setup and Settings (C#, .NET 8, Avalonia)
- `.github/workflows/`: the release builds

**Requirements**

- Windows: Windows 10 or 11 with Windows PowerShell 5.1 (built in)
- Both: the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

**Run and build**

- Windows programs (`Setup.exe`, `StartGames.exe`, `GameLauncher.exe`, `oasis-play.exe`): copy `StartGames.exe`, `GameLauncher.exe` and `oasis-play.exe` into `payload/Tools/GameLauncher/` and `Setup.exe` to the top of the repository, then run `Setup.exe`:
  ```powershell
  ./installer/src/Build-Exes.ps1 -Version 0.0.0 -Out built
  ```
- Linux app:
  ```bash
  dotnet publish linux/OasisPlay -c Release -r linux-x64 -o out
  ```
- Releases are built by GitHub Actions from a `vX.Y.Z` tag ([release.yml](.github/workflows/release.yml)).

**Contributing**

See [CONTRIBUTING.md](CONTRIBUTING.md): open an issue first for anything bigger than a small fix, keep Windows and Linux working the same way, and say how you tested. Contributions are under the project's license, GPL-3.0.

## Issues and ideas

Report problems and suggest ideas in [GitHub Issues](https://github.com/SogiKingu/oasis-play/issues).
For anything else (permissions, credits, press), email **[oasisplay.app@gmail.com](mailto:oasisplay.app@gmail.com)**.
Include your Oasis Play version (shown in Settings), your system (Windows or Linux, and the device), and the steps that lead to the problem.

Please do not ask for games, BIOS files, firmware or keys.

## License and credits

**License.** Oasis Play's own code is under the [GNU General Public License v3.0](LICENSE).
The name "Oasis Play" and its logo are not part of the license: a shared, changed copy must use another name.

**No games or BIOS included.** Oasis Play does not include or download any games, BIOS, firmware or keys.
You are responsible for getting them legally, for example by dumping them from consoles and games you own, as the law in your country allows.

Oasis Play is an independent project, not affiliated with Sony, Nintendo, Sega, Microsoft, Valve or any emulator's team.
All trademarks belong to their owners. See also [PRIVACY.md](PRIVACY.md).

**Contributors.** Thanks to [Muhammad Alfaifi](https://github.com/Alfaifi) for his fixes to the setup and the saves page. The full list is in [CONTRIBUTING.md](CONTRIBUTING.md#contributors).

**Emulators** (downloaded from their makers during the setup)

- [RetroArch](https://www.retroarch.com) · GPL-3.0
- [DuckStation](https://github.com/stenzek/duckstation) · CC BY-NC-ND 4.0
- [PCSX2](https://pcsx2.net) · GPL-3.0
- [RPCS3](https://rpcs3.net) · GPL-2.0
- [Dolphin](https://dolphin-emu.org) · GPL-2.0-or-later
- [Cemu](https://cemu.info) · MPL-2.0
- [Lichii](https://github.com/zortos293/Lichii) · GPL-3.0
- [Fritchii](https://github.com/Frizti/Fritchii) · GPL-3.0
- [PPSSPP](https://www.ppsspp.org) · GPL-2.0-or-later
- [melonDS](https://melonds.kuribo64.net) · GPL-3.0
- [Flycast](https://github.com/flyinghead/flycast) · GPL-2.0

**RetroArch cores**

- [Mesen](https://github.com/SourMesen/Mesen2) · GPL-3.0
- [Snes9x](https://github.com/libretro/snes9x) · Snes9x license (non-commercial)
- [Mupen64Plus-Next](https://github.com/libretro/mupen64plus-libretro-nx) · GPL-2.0
- [Genesis Plus GX](https://github.com/libretro/Genesis-Plus-GX) · Genesis Plus GX license (non-commercial)
- [PicoDrive](https://github.com/libretro/picodrive) · PicoDrive license (non-commercial)
- [Beetle Saturn](https://github.com/libretro/beetle-saturn-libretro) · GPL-2.0
- [blueMSX](https://github.com/libretro/blueMSX-libretro) · blueMSX license (non-commercial)
- [mGBA](https://mgba.io) · MPL-2.0
- [Gearsystem](https://github.com/drhelius/Gearsystem) · GPL-3.0
- [melonDS DS](https://github.com/JesseTG/melonds-ds) · GPL-3.0
- [Azahar](https://azahar-emu.org) · GPL-3.0

**Front end, tools and libraries**

- [Linear ES-DE theme](https://es-de.org) · MIT (its pictures, with our changes, in the games screen)
- [PresentMon](https://github.com/GameTechDev/PresentMon) · MIT (FPS counter, included)
- [SDL](https://www.libsdl.org) · zlib (controllers, included)
- [7-Zip](https://www.7-zip.org) · LGPL-2.1 with unRAR restriction (included)
- [rclone](https://rclone.org) · MIT (cloud saves, downloaded)
- [Avalonia](https://avaloniaui.net) · MIT (Linux app)
- [.NET](https://dotnet.microsoft.com) · MIT (Linux app)
- [IBM Plex Sans Arabic](https://github.com/IBM/plex) · SIL OFL 1.1 (font, included)
- [Font Awesome Free](https://fontawesome.com) · icons CC BY 4.0, font SIL OFL 1.1 (included)
- [Kenney Input Prompts](https://kenney.nl/assets/input-prompts) · CC0 (button pictures, included)

**Data and services**

- [libretro-thumbnails](https://github.com/libretro-thumbnails) and [LaunchBox Games Database](https://gamesdb.launchbox-app.com): covers and game info
- Arabic game descriptions: our own texts, and [LaunchBox Games Database](https://gamesdb.launchbox-app.com) descriptions we translated to Arabic. The original texts and their rights belong to LaunchBox and their authors: we only translated them. The translations are open in [data/descriptions/launchbox](data/descriptions/launchbox) for anyone to use and share.
- Cheats and patches: [libretro-database](https://github.com/libretro/libretro-database), [pcsx2_cheats_collection](https://github.com/xs1l3n7x/pcsx2_cheats_collection), [NX-60FPS-RES-GFX-Cheats](https://github.com/ChanseyIsTheBest/NX-60FPS-RES-GFX-Cheats), [GeckoCodes](https://codes.rc24.xyz), [Cemu graphic packs](https://github.com/cemu-project/cemu_graphic_packs), [GameHacking.org](https://gamehacking.org)
- Online services run by others: [RetroAchievements](https://retroachievements.org), RPCN (PS3), Nextendo Network (Switch)

Full license texts for the included parts: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
The icons, the header image and the setup background were made with Google Gemini.
Thanks to [EmuDeck](https://www.emudeck.com) for the inspiration.

### Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org) (being set up, not active yet).
Only Oasis Play's own programs (`Setup.exe`, `StartGames.exe`, `GameLauncher.exe`, `oasis-play.exe`) are signed, built from this repository by GitHub Actions, and every signing is approved by hand.
Committers, reviewers and approvers: [SogiKingu](https://github.com/SogiKingu).
Privacy: this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it (see [PRIVACY.md](PRIVACY.md)).

---

<div dir="rtl" align="right">

<h1 id="عربي">Oasis Play — واحة الألعاب</h1>

برنامج تثبيت واحد يحوّل جهاز ويندوز أو لينكس، أو جهاز محمول مثل Steam Deck، لجهاز ألعاب لألعابك أنت.

> ⚠️ **البرنامج جديد وللحين تحت التطوير.** ممكن تواجه مشاكل، وممكن أشياء تتغيّر من إصدار للثاني.
> كل إصدار أحسن من اللي قبله، وملاحظاتك تفرق: اكتبها في [Issues](https://github.com/SogiKingu/oasis-play/issues) أو على **[oasisplay.app@gmail.com](mailto:oasisplay.app@gmail.com)**.
> خلّ عندك نسخة من ملفات حفظك (الإعدادات › ملفات الحفظ والنسخ الاحتياطية › نسخة احتياطية).
>
> **عندك ويندوز 11؟** اقرا [التحكم الذكي في التطبيقات](#ويندوز-التحكم-الذكي-في-التطبيقات) قبل ما تثبّت.

**المحتويات:** [صور](#صور) · [المميزات](#المميزات) · [التثبيت](#التثبيت) · [وين تحط ملفاتك](#وين-تحط-ملفاتك) · [ويندوز: التحكم الذكي في التطبيقات](#ويندوز-التحكم-الذكي-في-التطبيقات) · [للمطورين](#للمطورين) · [المشاكل والاقتراحات](#المشاكل-والاقتراحات) · [الرخصة والحقوق](#الرخصة-والحقوق)

## صور

| الألعاب: صف | شبكة | رفوف |
|---|---|---|
| <img src="docs/screenshots/games-row-ar.jpg" alt="الألعاب في صف" width="280"> | <img src="docs/screenshots/games-grid-ar.jpg" alt="الألعاب في شبكة" width="280"> | <img src="docs/screenshots/games-shelves-ar.jpg" alt="الأجهزة في رفوف" width="280"> |
| **صفحة اللعبة: إعداداتها** | **الإعدادات: الأجهزة والمحاكيات** | **الشكل الفاتح** |
| <img src="docs/screenshots/game-page-ar.jpg" alt="صفحة اللعبة وإعداداتها" width="280"> | <img src="docs/screenshots/settings-ar.jpg" alt="الإعدادات: الأجهزة والمحاكيات" width="280"> | <img src="docs/screenshots/games-light-ar.jpg" alt="الألعاب بالشكل الفاتح" width="280"> |
| **القائمة داخل اللعبة** | **برنامج التثبيت: أهلاً** | **برنامج التثبيت: أجهزتك** |
| <img src="docs/screenshots/in-game-menu-ar.jpg" alt="القائمة داخل اللعبة" width="280"> | <img src="docs/screenshots/setup-welcome-ar.jpg" alt="أول خطوة في برنامج التثبيت" width="280"> | <img src="docs/screenshots/setup-systems-ar.jpg" alt="برنامج التثبيت يختار أجهزتك" width="280"> |

## المميزات

- برنامج تثبيت واحد لـ 25 جهاز، من NES إلى بلايستيشن 3 وWii U والسويتش: خمس خطوات قصيرة، بنفس شكل باقي البرنامج
- برنامج واحد: ألعابك والإعدادات في نافذة وحدة، وتفتح على طول
- ثلاث طرق تشوف فيها ألعابك: صف أو شبكة أو رفوف، مع المفضلة وآخر ما لعبت وألعاب تلعبها مع أصحابك
- صفحة لكل لعبة: وش هي، وإعداداتها هي بس (الدقة، و16:9، وشكل الشاشة)، وأكواد الغش حقها
- داكن أو فاتح، عربي أو إنجليزي، تبدّلها من الشريط اللي فوق بثانية، وكل شي موجود باللغتين
- يد التحكم أو الكيبورد أو الماوس في كل الشاشات
- المحاكيات تنزل من مصادرها الرسمية، وتحديثاتها تنزل بالخلفية، وزر التحديثات يوريك وش الجديد
- إعدادات مضبوطة لجهازك أو جهازك المحمول أو التلفزيون، بدون أسئلة
- قائمة داخل اللعبة بأي يد تحكم، تنفتح بالزر اللي تختاره (Home من البداية) أو بـ Ctrl+Shift+M: حفظ، وتحميل، وترجيع، وأكواد غش، وإغلاق
- «مين يلعب؟»: كل لاعب له ملفات حفظه، وحسابات للأطفال بوقت لعب محدد
- رسائل واضحة لو صار شي (ما فيه ألعاب، أو ما فيه إنترنت، أو لعبة ما اشتغلت)، وتقول لك وش تسوي
- ويندوز: الجهاز اللي ما فيه Vulkan تشتغل فيه ألعاب RetroArch على Direct3D 11 لحالها
- ملفات الحفظ على جهازك، أو في OneDrive أو Google Drive أو Dropbox، أو على السيرفر حقك
- ملفات حفظك من المحاكيات اللي كانت عندك قبل، تنتسخ وقت التثبيت
- ألعابك من EmuDeck أو RetroDECK أو RetroBat أو LaunchBox أو ES-DE: تخليها مكانها أو تنسخها أو تنقلها، وتقدر ترجّعها
- باتشات وأكواد غش ومودات لكل لعبة، تشغّلها بعلامة صح
- الأغلفة ومعلومات الألعاب، وRetroAchievements، وإضافة البرنامج لـ Steam
- يحدّث نفسه، ويصلّح نفسه بضغطة

كل اللي فوق يشتغل بنفس الطريقة في ويندوز ولينكس، إلا لو مكتوب غير كذا.

## التثبيت

**ويندوز 10 أو 11 (64 بت)**

1. نزّل **OasisPlay-Windows-x.y.z.zip** من [آخر إصدار](https://github.com/SogiKingu/oasis-play/releases/latest).
2. اضغط عليه يمين › **Extract All**.
3. افتح المجلد وشغّل **Setup.exe**. لو ويندوز قال إنه مو معروف: **More info** › **Run anyway**.
4. امشِ مع الخطوات واضغط **ثبّت**.
5. افتح **Oasis Play** من سطح المكتب.

أو الصق هذا في PowerShell، ويسوي الخطوات من 1 إلى 3 عنك:

</div>

```powershell
irm https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.ps1 | iex
```

<div dir="rtl" align="right">

**لينكس (SteamOS وBazzite وMint وCachyOS)**

1. افتح التيرمنال. في Steam Deck: **وضع سطح المكتب** › **Konsole**.
2. الصق الأمر اللي تحت واضغط Enter.
3. امشِ مع الخطوات واضغط **ثبّت**.
4. افتح **Oasis Play** من قائمة البرامج أو سطح المكتب.

</div>

```bash
curl -fsSL https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.sh | bash
```

<div dir="rtl" align="right">

## وين تحط ملفاتك

كل شي داخل المجلد اللي اخترته في برنامج التثبيت. ولو ألعابك في مجلد ثاني (أو على قرص ثاني)، تنسوّى فيه نفس مجلدات الأجهزة.
والألعاب الجديدة تطلع لك أول ما تفتح Oasis Play المرة الجاية.

</div>

```text
Oasis Play folder/
├── Games/
│   ├── PS1/                    .chd  .cue  .pbp  .m3u
│   ├── PS2/                    .iso  .chd  .cso
│   ├── PS3/                    game folders (PS3_GAME inside) / decrypted .iso
│   ├── PS3 Updates & DLC/      .pkg  .rap
│   ├── PSP/                    .iso  .cso  .chd
│   ├── Switch/                 .nsp  .xci  .nsz
│   ├── Switch 2/
│   ├── Switch Updates & DLC/   .nsp
│   ├── Wii U/                  game folders (code, content, meta) / .wua  .wud  .wux
│   ├── Wii U Updates & DLC/    folders (code, content, meta)
│   ├── Wii/                    .rvz  .iso  .wbfs
│   ├── GameCube/               .rvz  .iso
│   ├── NES/  SNES/  N64/  DS/  3DS/  Game Boy/  Game Boy Color/  GBA/
│   └── Master System/  Game Gear/  Genesis/  Sega 32X/  Sega CD/  Saturn/  Dreamcast/  MSX/
├── BIOS/
│   ├── PS1/                    SCPH1001.BIN (512 KB)
│   ├── PS2/                    PS2 BIOS .bin (~4 MB)
│   ├── PS3/                    PS3UPDAT.PUP
│   ├── Switch/
│   │   ├── Keys/               prod.keys  title.keys
│   │   └── Firmware/           .zip / .nca
│   ├── Dreamcast/              dc_boot.bin  dc_flash.bin
│   └── RetroArch/              bios_CD_U.bin / bios_CD_E.bin / bios_CD_J.bin
│       │                       mpr-17933.bin / sega_101.bin
│       └── melonDS DS/         bios7.bin  bios9.bin  firmware.bin
└── Emulators/
    └── Cemu/                   keys.txt
```

<div dir="rtl" align="right">

- **ملفات النظام (BIOS) ونظام الجهاز والمفاتيح:** اختار المجلد اللي فيه ملفاتك وقت التثبيت، وكل ملف يروح لمكانه. وكل مجلد ملفات نظام (BIOS) فيه README بأسماء الملفات.
- **أكثر من قرص:** حط الأقراص في مجلد ومعها ملف `.m3u` فيه أسماءها.
- **النسخ المترجمة والمعدّلة:** سمّها `<اسم اللعبة> - AR` أو `<اسم اللعبة> - Mod`، جنب اللعبة.
- **تحديثات وإضافات بلايستيشن 3 وWii U:** حطها في مجلد *Updates & DLC* حقها، وبعدها اضغط **ثبّت الجديد** في صفحة المحاكي في الإعدادات.

## ويندوز: التحكم الذكي في التطبيقات

**وش هو.** التحكم الذكي في التطبيقات (Smart App Control) ميزة في ويندوز 11 تمنع البرامج اللي ويندوز ما يعرفها.
تمنع كثير من ملفات Oasis Play والمحاكيات لأنها مو موقّعة رقمياً.
وهذا مو لأنها ضارة: البرامج المجانية مفتوحة المصدر غالباً ما تقدر تدفع على التوقيع.
ولو كانت الميزة شغّالة، ممكن برنامج التثبيت أو الألعاب ما تفتح. وOasis Play يقول لك إذا كانت شغّالة.

**كيف تطفّيها**

1. افتح **ابدأ** واكتب **أمان Windows**، وافتحه.
2. ادخل **التحكم في التطبيقات والمستعرض**.
3. تحت **التحكم الذكي في التطبيقات**، اضغط **إعدادات التحكم الذكي في التطبيقات**.
4. اختار **إيقاف**، وأكّد.
5. شغّل برنامج التثبيت مرة ثانية، أو افتح Oasis Play.

**وش يعني إنك تطفّيها**

- مكافح الفيروسات في ويندوز يبقى يحمي جهازك. اللي يوقف بس الفحص الزيادة على البرامج اللي ما يعرفها.
- **في نسخ ويندوز 11 القديمة ما تقدر ترجّعها** إلا لو سوّيت Reset لويندوز أو ثبّته من جديد.
- في ويندوز 11 المحدّث تقدر ترجّعها بعدين من نفس الصفحة، بس Oasis Play ما يشتغل وهي شغّالة.
- ويندوز 10 ما فيه هالميزة، فما تحتاج تسوي شي.

وإحنا نشتغل على طريقة تخلي Oasis Play يشتغل والميزة شغّالة.

## للمطورين

**ترتيب المشروع**

- `installer/`: خطوات برنامج التثبيت في ويندوز (PowerShell، يشغّلها برنامج التثبيت بالخلفية) وكود `Setup.exe`
- `payload/`: اللي ينحط في جهاز اللاعب: مشغّل الألعاب، والقائمة داخل اللعبة، والأجهزة وصور واجهة الألعاب
- `linux/OasisPlay/`: Oasis Play نفسه، ويندوز ولينكس: واجهة الألعاب وبرنامج التثبيت والإعدادات (C# و.NET 8 وAvalonia)
- `.github/workflows/`: بناء الإصدارات

**المتطلبات**

- ويندوز: ويندوز 10 أو 11 مع Windows PowerShell 5.1 (موجود فيه)
- الاثنين: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

**التشغيل والبناء**

- برامج ويندوز (`Setup.exe` و`StartGames.exe` و`GameLauncher.exe` و`oasis-play.exe`): الأمر الأول تحت. حط `StartGames.exe` و`GameLauncher.exe` و`oasis-play.exe` في `payload/Tools/GameLauncher/` و`Setup.exe` في أعلى المستودع، وشغّل `Setup.exe`.
- برنامج لينكس: الأمر الثاني تحت.
- الإصدارات تنبني في GitHub Actions من تاق `vX.Y.Z` ([release.yml](.github/workflows/release.yml)).

</div>

```powershell
./installer/src/Build-Exes.ps1 -Version 0.0.0 -Out built
```

```bash
dotnet publish linux/OasisPlay -c Release -r linux-x64 -o out
```

<div dir="rtl" align="right">

**المساهمة**

شوف [CONTRIBUTING.md](CONTRIBUTING.md): افتح Issue أول لأي شي أكبر من إصلاح صغير، وخلّ ويندوز ولينكس يشتغلون بنفس الطريقة، وقل كيف جرّبت. المساهمات تكون تحت رخصة المشروع، GPL-3.0.

## المشاكل والاقتراحات

اكتب المشاكل والاقتراحات في [GitHub Issues](https://github.com/SogiKingu/oasis-play/issues).
واكتب معها رقم نسختك (يطلع في الإعدادات)، ونظامك (ويندوز أو لينكس، ونوع الجهاز)، والخطوات اللي توصّل للمشكلة.
ولأي شي ثاني (إذن، أو حقوق، أو صحافة): **[oasisplay.app@gmail.com](mailto:oasisplay.app@gmail.com)**.

لا تطلب ألعاب ولا ملفات نظام (BIOS) ولا نظام الجهاز ولا مفاتيح.

## الرخصة والحقوق

**الرخصة.** كود Oasis Play تحت رخصة [GNU General Public License v3.0](LICENSE).
اسم "Oasis Play" وشعاره مو داخلين في الرخصة: النسخة المعدّلة اللي تنتشر لازم يكون لها اسم ثاني.

**ما فيه ألعاب ولا ملفات نظام (BIOS).** البرنامج ما فيه ولا ينزّل أي ألعاب أو ملفات نظام (BIOS) أو نظام الجهاز أو مفاتيح.
وأنت المسؤول إنك تجيبها بطريقة نظامية، مثلاً من أجهزتك وألعابك اللي تملكها، وحسب قانون بلدك.

**وصف الألعاب.** بعض الوصف العربي مترجم من [قاعدة ألعاب LaunchBox](https://gamesdb.launchbox-app.com)، وإحنا ترجمناه بس: النص الأصلي وحقوقه لـ LaunchBox وأصحابه. والترجمة مفتوحة في [data/descriptions/launchbox](data/descriptions/launchbox) لأي أحد يستخدمها ويشاركها.

Oasis Play مشروع مستقل، وما له علاقة بسوني ولا نينتندو ولا سيجا ولا مايكروسوفت ولا Valve ولا فرق المحاكيات.
وكل العلامات التجارية لأصحابها. وشوف بعد [PRIVACY.md](PRIVACY.md).

**المساهمين.** شكر لـ [محمد الفيفي](https://github.com/Alfaifi) على إصلاحاته في برنامج التثبيت وصفحة ملفات الحفظ. والقائمة كاملة في [CONTRIBUTING.md](CONTRIBUTING.md#contributors).

قائمة المحاكيات والأدوات والمكتبات، مع روابطها ورخصها، في [القسم الإنجليزي فوق](#license-and-credits)، ونصوص الرخص الكاملة في [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
وشكر لـ [EmuDeck](https://www.emudeck.com) على الإلهام.

</div>
