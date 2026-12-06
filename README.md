<p align="center"><img src="docs/header.jpg" alt="Oasis Play" width="100%"></p>

# Oasis Play

One setup that turns a Windows or Linux PC, or a handheld like the Steam Deck, into a game console for your own games.

[![Latest release](https://img.shields.io/github/v/release/SogiKingu/oasis-play?label=release)](https://github.com/SogiKingu/oasis-play/releases/latest)
[![License: GPL-3.0](https://img.shields.io/github/license/SogiKingu/oasis-play)](LICENSE)
[![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6)](#install)
[![Linux](https://img.shields.io/badge/Linux-SteamOS%20%7C%20Bazzite%20%7C%20Mint%20%7C%20CachyOS-FCC624)](#install)

> [!WARNING]
> **Oasis Play is new and still in development.** You may run into problems, and things may change from one version to the next.
> It gets better with every release, and your feedback helps: [open an issue](https://github.com/SogiKingu/oasis-play/issues).
> Keep a backup of your saves (Settings › Saves and backup › Backup).
>
> **On Windows 11?** Read [Smart App Control](#windows-smart-app-control) before you install.

**Contents:** [Screenshots](#screenshots) · [Features](#features) · [Install](#install) · [Windows: Smart App Control](#windows-smart-app-control) · [For developers](#for-developers) · [Issues and ideas](#issues-and-ideas) · [License and credits](#license-and-credits)

## Screenshots

| Main screen | Game library | Settings |
|---|---|---|
| <img src="docs/screenshots/main-screen.png" alt="Main screen" width="280"> | <img src="docs/screenshots/library.png" alt="Game library" width="280"> | <img src="docs/screenshots/settings.png" alt="Settings" width="280"> |

## Features

- One setup for 25 systems, from NES to PS3, Wii U and Switch
- Emulators downloaded from their official sources, and kept up to date
- Settings picked for your PC, handheld or TV, with no questions
- An in-game menu on any controller: save, load, rewind, cheats, close
- Players with their own saves, and children's accounts with play time
- Saves on your PC, in OneDrive, Google Drive or Dropbox, or on your server
- Saves from emulators you used before, copied in during the setup
- Patches, cheats and mods for each game, switched on with a tick
- Covers and game info, RetroAchievements, and Oasis Play in Steam
- Arabic and English, chosen on the first page
- Updates itself, and repairs itself with one press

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

**Your games and BIOS files**

Put each game in its system's folder inside the games folder you chose (`Games/PS1`, `Games/SNES`, ...).
New games show up the next time you open Oasis Play.
For BIOS, firmware and keys, choose the folder that has them during the setup: Oasis Play puts each file where it belongs.

## Windows: Smart App Control

**What it is.** Smart App Control (SAC) is a Windows 11 feature that blocks programs Windows does not recognize.
It blocks many files of Oasis Play, the emulators and ES-DE, because they are not digitally signed.
That is not because they are harmful: free, open-source projects often cannot pay for code signing.
With SAC on, the games do not open. The setup tells you if it is on.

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

- `installer/`: the Windows setup and Settings (PowerShell and WPF)
- `payload/`: what goes on the player's PC: the game launcher, the in-game menu, the ES-DE theme and settings
- `linux/OasisPlay/`: the Linux app, setup and Settings (C#, .NET 8, Avalonia)
- `.github/workflows/`: the release builds

**Requirements**

- Windows: Windows 10 or 11 with Windows PowerShell 5.1 (built in)
- Linux app: the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

**Run and build**

- Windows setup from source: clone the repository and run `Setup.cmd`.
- Windows programs (`Setup.exe`, `StartGames.exe`, `GameLauncher.exe`):
  ```powershell
  ./installer/src/Build-Exes.ps1 -Version 0.0.0 -Out built
  ```
- Linux app:
  ```bash
  dotnet publish linux/OasisPlay -c Release -r linux-x64 -o out
  ```
- Releases are built by GitHub Actions from a `vX.Y.Z` tag ([release.yml](.github/workflows/release.yml)).

**Contributing**

1. Open an issue first for anything bigger than a small fix, so we can agree on it.
2. Fork the repository and make a branch.
3. Keep Windows and Linux working the same way, and test on the system you changed.
4. Open a pull request that says what changed and how you tested it.

Contributions are under the project's license, GPL-3.0.

## Issues and ideas

Report problems and suggest ideas in [GitHub Issues](https://github.com/SogiKingu/oasis-play/issues).
Include your Oasis Play version (shown in Settings), your system (Windows or Linux, and the device), and the steps that lead to the problem.

Please do not ask for games, BIOS files, firmware or keys.

## License and credits

**License.** Oasis Play's own code is under the [GNU General Public License v3.0](LICENSE).
The name "Oasis Play" and its logo are not part of the license: a shared, changed copy must use another name.

**No games or BIOS included.** Oasis Play does not include or download any games, BIOS, firmware or keys.
You are responsible for getting them legally, for example by dumping them from consoles and games you own, as the law in your country allows.

Oasis Play is an independent project, not affiliated with Sony, Nintendo, Sega, Microsoft, Valve or any emulator's team.
All trademarks belong to their owners. See also [PRIVACY.md](PRIVACY.md).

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

- [ES-DE](https://es-de.org) · MIT (front end, downloaded)
- [Linear ES-DE theme](https://es-de.org) · MIT (included, with our changes)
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
- Cheats and patches: [libretro-database](https://github.com/libretro/libretro-database), [pcsx2_cheats_collection](https://github.com/xs1l3n7x/pcsx2_cheats_collection), [NX-60FPS-RES-GFX-Cheats](https://github.com/ChanseyIsTheBest/NX-60FPS-RES-GFX-Cheats), [GeckoCodes](https://codes.rc24.xyz), [Cemu graphic packs](https://github.com/cemu-project/cemu_graphic_packs), [GameHacking.org](https://gamehacking.org)
- Online services run by others: [RetroAchievements](https://retroachievements.org), RPCN (PS3), Nextendo Network (Switch)

Full license texts for the included parts: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
The icons, the header image and the setup background were made with Google Gemini.
Thanks to [EmuDeck](https://www.emudeck.com) for the inspiration.

**Code signing policy**

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org) (being set up, not active yet).
Only Oasis Play's own programs (`Setup.exe`, `StartGames.exe`, `GameLauncher.exe`) are signed, built from this repository by GitHub Actions, and every signing is approved by hand.
Committers, reviewers and approvers: [SogiKingu](https://github.com/SogiKingu).
Privacy: this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it (see [PRIVACY.md](PRIVACY.md)).
