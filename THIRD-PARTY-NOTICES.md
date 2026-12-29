# Third-party notices

Oasis Play's own code is under the GNU General Public License v3.0 (see `LICENSE`). The parts below come from other people and keep their own licenses.

## Included in the Oasis Play package

| Part | Where | License |
|---|---|---|
| [PresentMon](https://github.com/GameTechDev/PresentMon) (FPS counter) | `Tools/GameLauncher/presentmon/PresentMon.exe` | MIT (text below) |
| [MangoHud](https://github.com/flightlessmango/MangoHud) 0.8.4 (the frame counter on Linux) | Linux: inside the program, source in `linux/OasisPlay/fps/` (the libraries of the official release build, without their debug names); it contains [Dear ImGui](https://github.com/ocornut/imgui) (MIT) | MIT (text below) |
| [Beetle PSX HW](https://github.com/libretro/beetle-psx-libretro) 0.9.44.1, commit d6383bf (PlayStation 1 with a friend, each on their own PC) | inside the program (`oasis-play`), source in `linux/OasisPlay/psxcore/` (libretro's own build from RetroArch 1.22.2's set of cores, unchanged) | GNU GPL 2.0; source code at [that commit](https://github.com/libretro/beetle-psx-libretro/tree/d6383bf), license text in its `COPYING` |
| [Beetle Saturn](https://github.com/libretro/beetle-saturn-libretro), commit ccba526 (Saturn with a friend, each on their own PC) | inside the program (`oasis-play`), source in `linux/OasisPlay/stepcore/` (libretro's own build from RetroArch 1.22.2's set of cores, unchanged) | GNU GPL 2.0; source code at [that commit](https://github.com/libretro/beetle-saturn-libretro/tree/ccba5265f60f8e64a1984c9d14d383606193ea6a) |
| [blueMSX](https://github.com/libretro/blueMSX-libretro), commit 036376d (MSX with a friend, each on their own PC) | inside the program (`oasis-play`), source in `linux/OasisPlay/stepcore/` (libretro's own build from RetroArch 1.22.2's set of cores, unchanged) | GNU GPL 2.0; source code at [that commit](https://github.com/libretro/blueMSX-libretro/tree/036376d6679c9e153712dbbb3fdca774afc49706) |
| [ProSystem](https://github.com/libretro/prosystem-libretro), commit acae250 (Atari 7800 with a friend, each on their own PC) | inside the program (`oasis-play`), source in `linux/OasisPlay/stepcore/` (libretro's own build from RetroArch 1.22.2's set of cores, unchanged) | GNU GPL 2.0 or later; source code at [that commit](https://github.com/libretro/prosystem-libretro/tree/acae250da8d98b8b9707cd499e2a0bf6d8500652) |
| [SameBoy](https://github.com/libretro/SameBoy) 1.0.2, commit be2c352 (Game Boy over the link cable with a friend, each on their own PC) | inside the program (`oasis-play`), source in `linux/OasisPlay/stepcore/` (libretro's own build from RetroArch 1.22.2's set of cores, unchanged) | MIT; source code and license at [that commit](https://github.com/libretro/SameBoy/tree/be2c3529c775d670d9575623fae9e2f135048aa2) |
| [OpenBIOS](https://github.com/grumpycoders/pcsx-redux/tree/main/src/mips/openbios) by the PCSX-Redux authors, as Beetle PSX ships it (PlayStation 1 with a friend, when the two PCs have no system file in common) | inside the program (`oasis-play`), source in `linux/OasisPlay/psxcore/` | MIT (`OpenBIOS-LICENSE.txt` in that folder) |
| [SDL 2 and SDL 3](https://www.libsdl.org) (controllers) | `Tools/GameLauncher/SDL2.dll`, `SDL3.dll`; Linux: `libSDL3.so.0` (SDL 3.4.20 built from the official source, controllers only) | zlib (text below) |
| [7-Zip](https://www.7-zip.org) reduced console version | `Tools/GameLauncher/updater/7zr.exe` | GNU LGPL 2.1; source code at [7-zip.org](https://www.7-zip.org) |
| [SharpCompress](https://github.com/adamhathcock/sharpcompress) 0.38 (unpacks the mods from the Switch mod store: .zip, .rar, .7z) | inside the program (`oasis-play`) | MIT (text below) |
| [ZstdSharp](https://github.com/oleg-st/ZstdSharp) (part of SharpCompress; reads compressed discs and save pictures) | inside the program (`oasis-play`) | MIT (text below) |
| [IBM Plex Sans Arabic](https://github.com/IBM/plex) (font) | `Tools/GameLauncher/fonts/` | SIL Open Font License 1.1 (`OFL.txt` next to the font) |
| [Font Awesome Free](https://fontawesome.com) 7.2 by Fonticons, Inc. (the icons in Settings) | `Tools/GameLauncher/fonts/fa-solid-900.ttf`; Linux: inside the program | icons CC BY 4.0, font SIL Open Font License 1.1 (`Tools/GameLauncher/fonts/FontAwesome-LICENSE.txt`) |
| System pictures and system information from the Linear ES-DE theme by the [ES-DE project](https://es-de.org), based on Weestuarty's work, with carousel icons by Szymon Kulak (MIT), with our changes (the games screen's pictures) | `Tools/GameLauncher/esde-theme/` (Linux: `Tools/esde-theme/`) | MIT (`LICENSE` and `CREDITS.md` in that folder); its system information files (`system/metadata/`) are CC BY-NC-SA 2.0, as their README says |
| Nintendo Switch 2 system picture, made from the photo "Nintendo Switch 2 in Handheld Mode" by Crisco 1492 ([Wikimedia Commons](https://commons.wikimedia.org/)) and the console's logo | `Tools/GameLauncher/esde-theme/system/systemart/switch2.webp` | CC BY-SA 4.0 (the photo, and our picture made from it); the logo is public domain |
| [Kenney Input Prompts](https://kenney.nl/assets/input-prompts) (controller and button pictures) | `Tools/GameLauncher/icons/` | CC0 1.0 (public domain) |
| Emulator logos in the setup (Cemu, Dolphin, DuckStation, Lichii, PCSX2, PPSSPP, RetroArch, RPCS3, Vita3K, Xenia, xemu) | inside the program (`oasis-play`), source in `linux/OasisPlay/Assets/setup-pics/emus/` | belong to each emulator's project; shown unchanged, only to name the emulator the setup installs |
| Which controller each Wii game is played with: a short table made from the lists of [GameTDB](https://www.gametdb.com) | inside the program (`oasis-play`), source in `linux/OasisPlay/WiiPads.cs` | from the GameTDB community, free to use in Wii projects with credit |
| Which Game Boy and Game Boy Color games are for two over the link cable: names made from the players counts of [libretro-database](https://github.com/libretro/libretro-database), changed and added to | inside the program (`oasis-play`), source in `data/online/gb-link.json` (made by `data/tools/gb-link.py`) | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/), and so is this list |
| Cheat lists for some PS1 and PS2 games, tidied and with Arabic names | `Emulators/DuckStation/cheats/`, `Emulators/PCSX2/cheats/` | from the community lists credited in the README |
| Arabic translations of [LaunchBox Games Database](https://gamesdb.launchbox-app.com) game descriptions | `Tools/GameLauncher/descriptions/launchbox/` (Linux: inside the program), source in `data/descriptions/launchbox/` | the original texts and their rights belong to LaunchBox and their authors; Oasis Play only translated them and shares the translations openly |

## Downloaded on your PC, not included

The emulators (DuckStation, PCSX2, RPCS3, Dolphin, Cemu, Lichii, xemu and its empty Xbox hard disk image, Xenia, Vita3K, RetroArch and its cores), covers and game information,
cheat and patch lists, Cemu graphic packs, the Switch mods picked from Lichii's mod store (GitHub, GameBanana), and [rclone](https://rclone.org) (MIT, to `Tools/rclone/`, only when the saves go to OneDrive, Google Drive or Dropbox), and the No-Intro and Redump lists of good game copies from [libretro-database](https://github.com/libretro/libretro-database) (CC BY-SA 4.0, to `Tools/dats/`, only when a game copy is checked), and for playing with a friend on one screen [Sunshine](https://github.com/LizardByte/Sunshine) and [Moonlight](https://github.com/moonlight-stream/moonlight-qt) (both GPL-3.0, to `Tools/online/`) with the [ViGEmBus](https://github.com/nefarius/ViGEmBus) controller driver on Windows (BSD-3-Clause), and for Nintendo 64 games with a friend [gopher64](https://github.com/gopher64/gopher64) (GPL-3.0, to `Tools/online/`) are downloaded from their own sources during the setup or later.
Each one comes with its own license.

## License texts

### PresentMon (MIT)

```
Copyright (C) 2017-2024 Intel Corporation

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"),
to deal in the Software without restriction, including without limitation
the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom
the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included
in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS
OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.  IN NO EVENT SHALL
THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES
OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE,
ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE
OR OTHER DEALINGS IN THE SOFTWARE.
```

### MangoHud (MIT)

```
MIT License

Copyright (c) 2020 flightlessmango

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### SDL (zlib)

```
Copyright (C) 1997-2026 Sam Lantinga <slouken@libsdl.org>

This software is provided 'as-is', without any express or implied
warranty.  In no event will the authors be held liable for any damages
arising from the use of this software.

Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:

1. The origin of this software must not be misrepresented; you must not
   claim that you wrote the original software. If you use this software
   in a product, an acknowledgment in the product documentation would be
   appreciated but is not required.
2. Altered source versions must be plainly marked as such, and must not be
   misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.
```

### SharpCompress (MIT)

```
The MIT License (MIT)

Copyright (c) 2014  Adam Hathcock

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### ZstdSharp (MIT)

```
Copyright Oleg Stepanischev 2024

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### 7-Zip (GNU LGPL)

`7zr.exe` is an unchanged copy of the reduced 7-Zip console program, Copyright (C) Igor Pavlov.
It is free software under the GNU Lesser General Public License 2.1 or later: <https://www.gnu.org/licenses/old-licenses/lgpl-2.1.html>.
Its source code is available at <https://www.7-zip.org>.
