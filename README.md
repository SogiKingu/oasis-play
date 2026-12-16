<p align="center"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/header-night.jpg"><img src="docs/header.jpg" alt="Oasis Play" width="100%"></picture></p>

<p align="center"><b>English</b> · <a href="#عربي">عربي</a></p>

# Oasis Play

One setup that turns a Windows or Linux PC, or a handheld like the Steam Deck, into a game console for your own games.

[![Latest release](https://img.shields.io/github/v/release/SogiKingu/oasis-play?label=release)](https://github.com/SogiKingu/oasis-play/releases/latest)
[![License: GPL-3.0](https://img.shields.io/github/license/SogiKingu/oasis-play)](LICENSE)
[![Windows 10 | 11 · Linux](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20%C2%B7%20Linux-0078D6)](#install)

## Screenshots

| The games | A game's page |
|---|---|
| <img src="docs/screenshots/games-row-en.jpg" alt="The games in a row" width="420"> | <img src="docs/screenshots/game-page-en.jpg" alt="A game's page with its settings" width="420"> |
| **Settings** | **The setup** |
| <img src="docs/screenshots/settings-en.jpg" alt="Settings, systems and emulators" width="420"> | <img src="docs/screenshots/setup-welcome-en.jpg" alt="The setup's first step" width="420"> |

[More screenshots](docs/screenshots.md)

## Features

- One setup for 25 systems, from NES to PS3, Wii U and Switch, in five short steps
- Your games and Settings in one window: a row, a grid or shelves, and a page for each game
- Arabic or English, dark or light, and a controller, keyboard or mouse on every screen
- Emulators from their official sources, set up for your PC, handheld or TV, and updated in the background
- An in-game menu on any controller: save, load, rewind, cheats, close
- Players with their own saves, children's accounts with play time, and saves in the cloud or on your server
- Brings in your games from EmuDeck, RetroDECK, RetroBat, LaunchBox or ES-DE, and your saves from emulators you used before
- Covers, game info, RetroAchievements, cheats and patches; it updates and repairs itself

## Install

**Windows 10 or 11 (64-bit):** download **OasisPlay-Windows-x.y.z.zip** from the [latest release](https://github.com/SogiKingu/oasis-play/releases/latest), extract it and run **Setup.exe** (if Windows says it is unknown: **More info** › **Run anyway**). Or paste this in PowerShell:

```powershell
irm https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.ps1 | iex
```

**Linux (SteamOS, Bazzite, Mint, CachyOS):** paste this in a terminal (on a Steam Deck: **Desktop Mode** › **Konsole**):

```bash
curl -fsSL https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.sh | bash
```

Oasis Play is new and still in development: keep a backup of your saves (Settings › Saves and backup › Backup).

### Where your files go

Games go in `Games/<system>` and BIOS files in `BIOS/<system>`, inside the folder you chose: [the full folder map](docs/files.md).

### Windows: Smart App Control

On Windows 11, Smart App Control can block the setup and the games: [how to turn it off, and what that means](docs/smart-app-control.md).

## More

- [For developers](CONTRIBUTING.md): the code layout, building and contributing
- [Game browser themes](docs/themes.md) · [Privacy](PRIVACY.md)
- Problems and ideas: [GitHub Issues](https://github.com/SogiKingu/oasis-play/issues), or email **[oasisplay.app@gmail.com](mailto:oasisplay.app@gmail.com)**

## License and credits

[GPL-3.0](LICENSE) · [Credits and legal notes](docs/credits.md)

### Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org) (being set up, not active yet).
Only Oasis Play's own programs (`Setup.exe`, `StartGames.exe`, `GameLauncher.exe`, `oasis-play.exe`) are signed, built from this repository by GitHub Actions, and every signing is approved by hand.
Committers, reviewers and approvers: [SogiKingu](https://github.com/SogiKingu).
Privacy: this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it (see [PRIVACY.md](PRIVACY.md)).

---

<div dir="rtl" align="right">

<h1 id="عربي">Oasis Play — واحة الألعاب</h1>

برنامج تثبيت واحد يحوّل جهاز ويندوز أو لينكس، أو جهاز محمول مثل Steam Deck، لجهاز ألعاب لألعابك أنت.

## صور

| الألعاب | صفحة اللعبة |
|---|---|
| <img src="docs/screenshots/games-row-ar.jpg" alt="الألعاب في صف" width="420"> | <img src="docs/screenshots/game-page-ar.jpg" alt="صفحة اللعبة وإعداداتها" width="420"> |
| **الإعدادات** | **برنامج التثبيت** |
| <img src="docs/screenshots/settings-ar.jpg" alt="الإعدادات: الأجهزة والمحاكيات" width="420"> | <img src="docs/screenshots/setup-welcome-ar.jpg" alt="أول خطوة في برنامج التثبيت" width="420"> |

[صور أكثر](docs/screenshots.md#بالعربي)

## المميزات

- برنامج تثبيت واحد لـ 25 جهاز، من NES إلى بلايستيشن 3 وWii U والسويتش، بخمس خطوات قصيرة
- ألعابك والإعدادات في نافذة وحدة: صف أو شبكة أو رفوف، وصفحة لكل لعبة
- عربي أو إنجليزي، داكن أو فاتح، ويد التحكم أو الكيبورد أو الماوس في كل الشاشات
- المحاكيات من مصادرها الرسمية، مضبوطة لجهازك أو جهازك المحمول أو التلفزيون، وتتحدّث بالخلفية
- قائمة داخل اللعبة بأي يد تحكم: حفظ، وتحميل، وترجيع، وأكواد غش، وإغلاق
- كل لاعب له ملفات حفظه، وحسابات للأطفال بوقت لعب، وملفات الحفظ في السحابة أو على السيرفر حقك
- يجيب ألعابك من EmuDeck أو RetroDECK أو RetroBat أو LaunchBox أو ES-DE، وملفات حفظك من المحاكيات اللي كانت عندك قبل
- الأغلفة ومعلومات الألعاب، وRetroAchievements، وأكواد الغش والباتشات، ويحدّث ويصلّح نفسه

## التثبيت

**ويندوز 10 أو 11 (64 بت):** نزّل **OasisPlay-Windows-x.y.z.zip** من [آخر إصدار](https://github.com/SogiKingu/oasis-play/releases/latest)، وفك الضغط، وشغّل **Setup.exe** (لو ويندوز قال إنه مو معروف: **More info** › **Run anyway**). أو الصق هذا في PowerShell:

</div>

```powershell
irm https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.ps1 | iex
```

<div dir="rtl" align="right">

**لينكس (SteamOS وBazzite وMint وCachyOS):** الصق هذا في التيرمنال (في Steam Deck: **وضع سطح المكتب** › **Konsole**):

</div>

```bash
curl -fsSL https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.sh | bash
```

<div dir="rtl" align="right">

البرنامج جديد وللحين تحت التطوير، فخلّ عندك نسخة من ملفات حفظك (الإعدادات › ملفات الحفظ والنسخ الاحتياطية › نسخة احتياطية).

### وين تحط ملفاتك

الألعاب في `Games/<الجهاز>` وملفات النظام (BIOS) في `BIOS/<الجهاز>`، داخل المجلد اللي اخترته: [خريطة المجلدات كاملة](docs/files.md#بالعربي).

### ويندوز: التحكم الذكي في التطبيقات

في ويندوز 11، ممكن ميزة التحكم الذكي في التطبيقات تمنع برنامج التثبيت والألعاب: [كيف تطفّيها، ووش يعني هذا](docs/smart-app-control.md#بالعربي).

## أكثر

- [للمطورين](CONTRIBUTING.md#قبل-ما-تبدأ): ترتيب المشروع، والبناء، والمساهمة
- [ثيمات واجهة الألعاب](docs/themes.md) · [الخصوصية](PRIVACY.md)
- المشاكل والاقتراحات: [GitHub Issues](https://github.com/SogiKingu/oasis-play/issues)، أو على **[oasisplay.app@gmail.com](mailto:oasisplay.app@gmail.com)**

## الرخصة والحقوق

[GPL-3.0](LICENSE) · [الحقوق والملاحظات القانونية](docs/credits.md#بالعربي) · [سياسة توقيع البرامج](#code-signing-policy)

</div>
