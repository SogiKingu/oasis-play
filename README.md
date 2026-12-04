<p align="center"><img src="docs/header.jpg" alt="Oasis Play - واحة الألعاب" width="100%"></p>

<p align="center">
<img src="docs/icon-play.png" alt="Oasis Play icon" width="96">
&nbsp;&nbsp;
<img src="docs/icon-admin.png" alt="Oasis Play - Settings icon" width="96">
</p>

<p align="center"><b>English</b> · <a href="#عربي">عربي</a></p>

# Oasis Play

One setup that turns a Windows or Linux PC (Steam Deck too) into a game console for your own retro and console games:
[ES-DE](https://es-de.org) in proper Arabic, the emulators from their official sources, ready-made settings for your PC,
an in-game menu that opens from any controller, and an FPS counter. Made for the TV, for kids and for friends.

> [!WARNING]
> **Still in testing: you may run into problems.** Oasis Play is a new project and is still being tested on more PCs and devices.
> Something may not work on your PC, a setting may not be right, or an update may change how something works.
> Keep a copy of your saves (Settings › Saves and backup › Backup), and don't rely on it for anything important yet.
> Found a problem, or have an idea? Write to **[oasisplay.app@gmail.com](mailto:oasisplay.app@gmail.com)**.

## Install

**PowerShell (one line).** Open PowerShell or Windows Terminal and paste:

```powershell
irm https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.ps1 | iex
```

**Or download it:** **[Releases](https://github.com/SogiKingu/oasis-play/releases/latest)** › **OasisPlay-Windows-x.y.zip** › Extract All › **Setup.cmd**.
If Windows says the file is unknown (it is not signed): **More info** › **Run anyway**.

The setup goes step by step (your controller, where to install, your PC, the systems, BIOS files, saves), and nothing is installed until you press **Install**.
Then open **Oasis Play** from the desktop and put your games in the folders in [Where your files go](#where-your-files-go).
**Needs:** Windows 10 or 11 (64-bit), and internet during the setup.

**Linux (SteamOS, Bazzite, Mint, CachyOS).** Open a terminal (on a Steam Deck: Desktop Mode › Konsole) and paste:

```bash
curl -fsSL https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.sh | bash
```

The same setup window opens. Oasis Play and **Oasis Play - Settings** go in the app menu and on the desktop, and the setup can add Oasis Play to your Steam library.

## What you get

- **Two desktop icons**: **Oasis Play** to play (settings locked), and **Oasis Play - Settings** with everything in 6 sections.
- **ES-DE in proper Arabic**: joined letters, the right reading order for words and numbers, and a corrected translation.
- **Settings made for your device**: the setup reads your processor, graphics card and screen and picks the resolution of each emulator.
  It knows the handhelds (Steam Deck, ROG Ally and Xbox Ally, Legion Go, MSI Claw, GPD, AYANEO, OneXPlayer, Zotac Zone), with Windows or Linux on them,
  and never draws far above what their screen shows. Or choose everything yourself in Custom.
- **Handhelds**: plug into a TV and it plays on the big screen (the Switch docked); the battery in the game menu, your spot saved at 5% and before sleep.
- **Players**: everyone with their own saves, favorites and code; children's accounts with play time and a weekly report.
- **In-game menu from any controller**: save and load states, rewind, screenshot, settings for this game only, FPS counter, the batteries, close.
- **Patches, cheats and mods for each game**, kept up to date: widescreen, 60 FPS, and your own from GameHacking.org.
- **PS3, Wii U and Switch**: PSN games, updates and DLC installed from their folders, and online play (RPCN for PS3, Nextendo for Switch).
- **Translated and modded copies** next to a game, **multiplayer games** in their own list, and **another emulator** for one game.
- **Saves** on the PC, in OneDrive, Google Drive or Dropbox, or on your own server, and a **full backup in one file** (Windows or Linux).
- **Covers and game info**, **RetroAchievements**, continue where you left off, and Oasis Play in **Steam** (optional).
- **Updates by itself**, **Check and fix** with one press, and **Remove** from Settings when you want (your games and saves can stay).

## Screenshots

| Settings: everything in 6 sections | Systems and emulators |
|---|---|
| <img src="docs/en/settings-home.png" width="420"> | <img src="docs/en/settings-emulators.png" width="420"> |
| **Handheld device: big screen, battery, sleep** | **In-game menu with the batteries** |
| <img src="docs/en/settings-handheld.png" width="420"> | <img src="docs/en/in-game-menu.png" width="420"> |
| **Patches, cheats, mods, cover and info for each game** | **The setup: your controller** |
| <img src="docs/en/game-files.png" width="420"> | <img src="docs/en/setup-controller.png" width="420"> |
| **Your PC: Recommended or Custom** | **Choose systems** |
| <img src="docs/en/setup-your-pc.png" width="420"> | <img src="docs/en/setup-systems.png" width="420"> |
| **Picture: aspect ratio and scanlines** | **PlayStation 3: firmware, online play, updates** |
| <img src="docs/en/setup-picture.png" width="420"> | <img src="docs/en/setup-ps3.png" width="420"> |

## Where your files go

Everything lives in the folder you picked in the setup. If you picked your own games folder, the same system folders are made inside it.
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

- **BIOS, firmware and keys**: point the setup at the folder that has them and it copies each file where it belongs (each BIOS folder has a README with the names).
- **More than one disc**: the discs in a folder with a `.m3u` file that lists them. **Translated or modded copies**: `<game> - AR` or `<game> - Mod` next to the game.
- **PS3 and Wii U updates and DLC**: in their *Updates & DLC* folder, then **Install new** on the emulator's page in Settings (Switch reads them as they are).

## Systems

PlayStation 1, 2, 3 · PSP · Nintendo Switch and Switch 2 · Wii U · Wii · GameCube · NES · SNES · Nintendo 64 · Game Boy · Game Boy Color · Game Boy Advance · DS · 3DS ·
Master System · Game Gear · Genesis / Mega Drive · Sega 32X · Sega CD · Saturn · Dreamcast · MSX

## To-do

- [ ] Support for more systems

## Good to know

- **No games, BIOS, firmware or keys are included or downloaded.** Use your own copies, dumped from consoles and games you own.
- Nothing personal is included: no saves, accounts or game lists. Everyone starts clean.
- **To remove it**: Settings › "Remove Oasis Play from this PC", or Windows' Installed apps. You choose whether your games, BIOS and saves stay.

## Legal

- Oasis Play is an independent, free project. It is not affiliated with, endorsed or sponsored by Sony Interactive Entertainment,
  Nintendo, Sega, Microsoft, Valve or the makers of any emulator. PlayStation, Nintendo Switch, Wii U, Xbox, Steam and the other names
  are trademarks of their owners and are used here only to say which systems and controllers work.
- Oasis Play includes and downloads **no** games, BIOS, firmware, keys or other copyrighted console files, and it does not explain how to get them.
  Use only copies you made yourself from consoles and games you own, as the law in your country allows. Please do not use it for piracy,
  and do not ask for games, BIOS or keys in the issues.
- **License:** Oasis Play's own code is under the [GNU General Public License v3.0](LICENSE) (GPL-3.0). Anyone who shares a changed copy must share it
  under the same license with its source code, keep the credit to Oasis Play, and say what they changed. The tools included with it (PresentMon, SDL,
  7-Zip, the font, the theme, the button pictures) keep their own licenses: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
- Online services the setup can connect you to (Nextendo, RPCN, RetroAchievements) and the sites covers and game information come from (libretro-thumbnails, LaunchBox Games Database) are run by others, not by Oasis Play, and have their own rules.
- **The name:** "Oasis Play" (واحة الألعاب) and its logo are not part of the license. A changed copy that is shared must use another name.
- **Privacy:** Oasis Play collects nothing and has no servers. Cloud sign-ins stay on your PC, and in Google Drive it sees only the saves folder it makes: see [PRIVACY.md](PRIVACY.md).
- **Contact:** report problems in [Issues](https://github.com/SogiKingu/oasis-play/issues). For anything else (permissions, credits, press), email oasisplay.app@gmail.com.

## Credits

[ES-DE](https://es-de.org) · [RetroArch](https://www.retroarch.com) and the libretro cores (PPSSPP, melonDS DS, Flycast, Azahar, Mesen, Snes9x, Mupen64Plus-Next, Genesis Plus GX, PicoDrive, Beetle Saturn, blueMSX, mGBA, Gearsystem) ·
[DuckStation](https://github.com/stenzek/duckstation) · [PCSX2](https://pcsx2.net) · [RPCS3](https://rpcs3.net) ·
[Dolphin](https://dolphin-emu.org) · [Cemu](https://cemu.info) · [Lichii](https://github.com/zortos293/Lichii) ·
[Fritchii](https://github.com/Frizti/Fritchii) · [PPSSPP](https://www.ppsspp.org) · [melonDS](https://melonds.kuribo64.net) · [Flycast](https://github.com/flyinghead/flycast) · Nextendo Network (Switch online) ·
[PresentMon](https://github.com/GameTechDev/PresentMon) (FPS counter) · [IBM Plex Sans Arabic](https://github.com/IBM/plex) (font) ·
[libretro-thumbnails](https://github.com/libretro-thumbnails) and [LaunchBox Games Database](https://gamesdb.launchbox-app.com) (covers and game info) ·
[Kenney Input Prompts](https://kenney.nl/assets/input-prompts) (controller and button pictures, CC0).

**Patches and cheats:** [libretro cheats](https://github.com/libretro/libretro-database) ·
[pcsx2_cheats_collection](https://github.com/xs1l3n7x/pcsx2_cheats_collection) ·
[NX-60FPS-RES-GFX-Cheats](https://github.com/ChanseyIsTheBest/NX-60FPS-RES-GFX-Cheats) ·
[GeckoCodes](https://codes.rc24.xyz) · [RPCS3 patches](https://rpcs3.net) ·
[Cemu graphic packs](https://github.com/cemu-project/cemu_graphic_packs) · [GameHacking.org](https://gamehacking.org).

Thanks to [EmuDeck](https://www.emudeck.com) for the inspiration.

**The icons, the header image and the setup background were made with Google Gemini (AI image generation).**

---

<div dir="rtl" align="right">

<h1 id="عربي">Oasis Play — واحة الألعاب</h1>

سيت اب واحد يحوّل جهاز ويندوز أو لينكس (وحتى Steam Deck) لجهاز ألعاب لألعابك القديمة والحديثة:
[ES-DE](https://es-de.org) بعربي صحيح، والمحاكيات من مصادرها الرسمية، وإعدادات جاهزة تناسب جهازك،
وقائمة داخل اللعبة تفتحها بأي يد، وعداد فريمات. مسوّى للتلفزيون وللعيال وللأصحاب.

> ⚠️ **للحين تحت التجربة، وممكن تواجه مشاكل.** Oasis Play برنامج جديد، وللحين ينجرّب على أجهزة أكثر.
> ممكن شي ما يشتغل على جهازك، أو إعداد ما ينضبط صح، أو تحديث يغيّر طريقة شي.
> خلّ عندك نسخة من سيفاتك (من الإعدادات، قسم "السيفات والنسخ الاحتياطية")، ولا تعتمد عليه في شي مهم للحين.
> لقيت مشكلة أو عندك اقتراح؟ راسلنا على **[oasisplay.app@gmail.com](mailto:oasisplay.app@gmail.com)**.

## التثبيت

**PowerShell (سطر واحد).** افتح PowerShell أو Windows Terminal والصق:

</div>

```powershell
irm https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.ps1 | iex
```

<div dir="rtl" align="right">

**أو نزّله بنفسك:** صفحة **[Releases](https://github.com/SogiKingu/oasis-play/releases/latest)**، ثم **OasisPlay-Windows-x.y.zip**، ثم Extract All، وشغّل **Setup.cmd**.
لو ويندوز قال إن الملف مو معروف (لأنه بدون توقيع): **More info** ثم **Run anyway**.

السيت اب يمشي خطوة خطوة (يدك، ومكان التثبيت، وجهازك، والأجهزة، وملفات البايوس، والسيفات)، وما يتثبت شي إلا لما تضغط **ثبّت**.
بعدها افتح **Oasis Play** من سطح المكتب، وحط ألعابك في المجلدات اللي في [وين تحط ملفاتك](#وين-تحط-ملفاتك).
**يحتاج:** ويندوز 10 أو 11 (64 بت)، ونت وقت التثبيت.

**لينكس (SteamOS وBazzite وMint وCachyOS).** افتح التيرمنال (في Steam Deck: وضع سطح المكتب ثم Konsole) والصق:

</div>

```bash
curl -fsSL https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.sh | bash
```

<div dir="rtl" align="right">

تنفتح نفس نافذة السيت اب. و**Oasis Play** و**Oasis Play - Settings** ينحطون في قائمة البرامج وسطح المكتب، والسيت اب يقدر يضيف Oasis Play لمكتبة Steam.

## وش فيه

- **أيقونتين على سطح المكتب**: **Oasis Play** للعب (والإعدادات مقفلة)، و**Oasis Play - Settings** فيها كل شي في 6 أقسام.
- **ES-DE بعربي صحيح**: الحروف متصلة، والكلام والأرقام بترتيبها الصحيح، والترجمة مصححة.
- **إعدادات على قد جهازك**: السيت اب يقرا المعالج وكرت الشاشة والشاشة، ويختار دقة كل محاكي.
  ويعرف الأجهزة المحمولة (Steam Deck، وROG Ally وXbox Ally، وLegion Go، وMSI Claw، وGPD، وAYANEO، وOneXPlayer، وZotac Zone)، سواء عليها ويندوز أو لينكس،
  وما يرسم الألعاب بدقة أعلى بكثير من اللي تعرضه شاشتها. أو تختار كل شي بنفسك من المخصص.
- **الأجهزة المحمولة**: تشبكه على تلفزيون فيلعب على الشاشة الكبيرة (والسويتش زي الـDock)، وبطاريته في القائمة داخل اللعبة، ومكانك ينحفظ عند 5٪ وقبل ما ينام.
- **اللاعبين**: كل واحد له سيفاته ومفضلته ورمزه، وحسابات للأطفال بوقت لعب وتقرير أسبوعي.
- **قائمة داخل اللعبة بأي يد**: حفظ وتحميل الحالة، والترجيع، وصورة الشاشة، وإعدادات لهاللعبة بس، وعداد الفريمات، والبطاريات، والإغلاق.
- **باتشات وشيتات ومودات لكل لعبة**، وتتحدث لحالها: الشاشة العريضة، و60 فريم، وشيتاتك من GameHacking.org.
- **بلايستيشن 3 وWii U والسويتش**: ألعاب PSN والتحديثات والإضافات تتثبت من مجلداتها، واللعب أونلاين (RPCN لبلايستيشن 3، وNextendo للسويتش).
- **النسخ المترجمة والمعدّلة** جنب اللعبة، و**الألعاب الجماعية** في قائمة لحالها، و**محاكي ثاني** للعبة وحدة.
- **السيفات** على الجهاز، أو في OneDrive أو Google Drive أو Dropbox، أو على السيرفر حقك، و**نسخة احتياطية كاملة في ملف واحد** (ويندوز أو لينكس).
- **الأغلفة ومعلومات الألعاب**، و**RetroAchievements**، وكمّل من وين وقفت، وOasis Play في **Steam** (اختياري).
- **يتحدث لحاله**، و**افحص وصلّح** بضغطة، و**احذفه** من الإعدادات وقت ما تبي (وألعابك وسيفاتك تقدر تبقى).

## صور

| الإعدادات: كل شي في 6 أقسام | الأجهزة والمحاكيات |
|---|---|
| <img src="docs/ar/settings-home.png" width="420"> | <img src="docs/ar/settings-emulators.png" width="420"> |
| **الجهاز المحمول: الشاشة الكبيرة والبطارية والنوم** | **القائمة داخل اللعبة مع البطاريات** |
| <img src="docs/ar/settings-handheld.png" width="420"> | <img src="docs/ar/in-game-menu.png" width="420"> |
| **الباتشات والغش والمودات والغلاف والمعلومات لكل لعبة** | **السيت اب: يدك** |
| <img src="docs/ar/game-files.png" width="420"> | <img src="docs/ar/setup-controller.png" width="420"> |
| **جهازك: موصى به أو مخصص** | **اختيار الأجهزة** |
| <img src="docs/ar/setup-your-pc.png" width="420"> | <img src="docs/ar/setup-systems.png" width="420"> |
| **شكل الصورة: نسبة العرض والسكان لاين** | **بلايستيشن 3: تحديث النظام واللعب أونلاين والتحديثات** |
| <img src="docs/ar/setup-picture.png" width="420"> | <img src="docs/ar/setup-ps3.png" width="420"> |

## وين تحط ملفاتك

كل شي داخل المجلد اللي اخترته في السيت اب. ولو اخترت مجلد ألعاب ثاني، تنسوّى داخله نفس مجلدات الأجهزة.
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

- **البايوس والفيرموير والمفاتيح**: اختار المجلد اللي فيه ملفاتك في السيت اب، وهو ينسخ كل ملف لمكانه (وكل مجلد بايوس فيه README بأسماء الملفات).
- **أكثر من ديسك**: الديسكات في مجلد ومعها ملف `.m3u` فيه أسماءها. **النسخ المترجمة والمعدّلة**: `<اسم اللعبة> - AR` أو `<اسم اللعبة> - Mod` جنب اللعبة.
- **تحديثات وإضافات بلايستيشن 3 وWii U**: في مجلد *Updates & DLC* حقها، وبعدها **ثبّت الجديد** في صفحة المحاكي في الإعدادات (والسويتش يقراها زي ما هي).

## الأجهزة

بلايستيشن 1 و2 و3 · PSP · نينتندو سويتش وسويتش 2 · Wii U · Wii · GameCube · NES · SNES · نينتندو 64 · جيم بوي · جيم بوي كلر · جيم بوي أدفانس · DS · 3DS ·
ماستر سيستم · جيم جير · جينيسيس / ميجا درايف · سيجا 32X · سيجا CD · ساتورن · دريم كاست · MSX

## قائمة المهام

- [ ] دعم أجهزة أكثر

## مهم تعرفه

- **ما فيه ألعاب ولا بايوس ولا فيرموير ولا مفاتيح، والسيت اب ما ينزّلها.** استخدم نسخك أنت، من أجهزتك وألعابك اللي تملكها.
- ما فيه أي شي شخصي: لا سيفات ولا حسابات ولا قوائم ألعاب. كل شخص يبدأ نظيف.
- **عشان تحذفه**: من الإعدادات، زر "احذف Oasis Play من الجهاز"، أو من التطبيقات المثبتة في ويندوز. وأنت تختار تبقى ألعابك والبايوس والسيفات أو لا.

## تنبيه قانوني

- Oasis Play مشروع مستقل ومجاني، وما له أي علاقة بسوني ولا نينتندو ولا سيجا ولا مايكروسوفت ولا Valve ولا أصحاب المحاكيات، وما هم داعمينه.
  PlayStation وNintendo Switch وWii U وXbox وSteam وباقي الأسماء علامات تجارية لأصحابها، ونذكرها بس عشان نقول أي أجهزة وأيادي تشتغل.
- Oasis Play ما فيه ولا ينزّل أي ألعاب أو بايوس أو فيرموير أو مفاتيح أو ملفات أجهزة لها حقوق، وما يشرح كيف تجيبها.
  استخدم بس النسخ اللي سويتها بنفسك من أجهزتك وألعابك اللي تملكها، وحسب قانون بلدك. لا تستخدمه للقرصنة، ولا تطلب ألعاب أو بايوس أو مفاتيح في صفحة المشاكل (Issues).
- **الرخصة:** كود Oasis Play نفسه برخصة [GNU GPL الإصدار 3](LICENSE) (GPL-3.0). اللي يعدّل عليه وينشر نسخته لازم ينشرها بنفس الرخصة ومعها الكود،
  ويخلي ذكر Oasis Play، ويقول وش غيّر. والأدوات اللي معه (PresentMon وSDL و7-Zip والخط والثيم وصور الأزرار) لها رخصها الخاصة:
  تلقاها في [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
- خدمات الأونلاين اللي يربطك فيها السيت اب (Nextendo وRPCN وRetroAchievements)، والمواقع اللي تجي منها الأغلفة ومعلومات الألعاب (libretro-thumbnails وقاعدة بيانات LaunchBox)، يشغّلها ناس ثانيين مو Oasis Play، ولها شروطها الخاصة.
- **الاسم:** اسم "Oasis Play" (واحة الألعاب) وشعاره مو داخل الرخصة. اللي ينشر نسخة معدّلة لازم يسمّيها اسم ثاني.
- **الخصوصية:** Oasis Play ما يجمع أي شي وما عنده سيرفرات. تسجيلات دخول السحابة تبقى على جهازك، وفي Google Drive ما يشوف إلا مجلد السيفات اللي يسويه: التفاصيل في [PRIVACY.md](PRIVACY.md).
- **التواصل:** المشاكل تنكتب في صفحة [Issues](https://github.com/SogiKingu/oasis-play/issues). وأي شي ثاني (أذونات، شكر وذكر، صحافة) راسلنا على oasisplay.app@gmail.com.

## الشكر

ES-DE، وRetroArch وأنويته (PPSSPP وmelonDS DS وFlycast وAzahar وغيرها)، وDuckStation، وPCSX2، وRPCS3، وDolphin، وCemu، وLichii، وFritchii، وPPSSPP، وmelonDS، وFlycast، وشبكة Nextendo (السويتش أونلاين)،
وPresentMon (عداد الفريمات)، وخط IBM Plex Sans Arabic، وlibretro-thumbnails وقاعدة بيانات LaunchBox (الأغلفة ومعلومات الألعاب)،
ورسومات الأيادي والأزرار من Kenney Input Prompts (مجانية للكل).

**الباتشات والشيتات:** شيتات libretro، وpcsx2_cheats_collection، وNX-60FPS-RES-GFX-Cheats، وGeckoCodes، وباتشات RPCS3،
وCemu graphic packs، وGameHacking.org.

وشكر لـ EmuDeck على الإلهام. الروابط في قسم Credits فوق.

**الأيقونات وصورة الهيدر وخلفية السيت اب مصممة بـ Google Gemini (توليد صور بالذكاء الاصطناعي).**

</div>
