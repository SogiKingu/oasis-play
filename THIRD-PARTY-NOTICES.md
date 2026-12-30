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
| [Gearsystem](https://github.com/drhelius/Gearsystem), commit 5df4bb3 (Game Gear over the link cable) | inside the program (`oasis-play`), source in `linux/OasisPlay/stepcore/` (libretro's own build of 28 December 2026, unchanged) | GNU GPL 3.0; source code at [that commit](https://github.com/drhelius/Gearsystem/tree/5df4bb3) |
| [gpSP](https://github.com/libretro/gpsp), commit e887ade (Game Boy Advances joined by the link cable) | inside the program (`oasis-play`), source in `linux/OasisPlay/stepcore/` (libretro's own build of 28 December 2026, unchanged) | GNU GPL 2.0 or later; source code at [that commit](https://github.com/libretro/gpsp/tree/e887ade) |
| [OpenBIOS](https://github.com/grumpycoders/pcsx-redux/tree/main/src/mips/openbios) by the PCSX-Redux authors, as Beetle PSX ships it (PlayStation 1 with a friend, when the two PCs have no system file in common) | inside the program (`oasis-play`), source in `linux/OasisPlay/psxcore/` | MIT (`OpenBIOS-LICENSE.txt` in that folder) |
| [SDL 2 and SDL 3](https://www.libsdl.org) (controllers) | `Tools/GameLauncher/SDL2.dll`, `SDL3.dll`; Linux: `libSDL3.so.0` (SDL 3.4.20 built from the official source, controllers only) | zlib (text below) |
| [7-Zip](https://www.7-zip.org) reduced console version | `Tools/GameLauncher/updater/7zr.exe` | GNU LGPL 2.1; source code at [7-zip.org](https://www.7-zip.org) |
| chdman 0.289 of [MAME](https://www.mamedev.org) ("Make games smaller": disc games to .chd) | `Tools/GameLauncher/smaller/chdman.exe`, the official file; Linux: inside the program (`oasis-play`), built alone from the official source with `linux/OasisPlay/smaller/build/build.sh` | GNU GPL 2.0 as part of MAME (its own files BSD 3-Clause; texts below); source code: [tag mame0289](https://github.com/mamedev/mame/tree/mame0289) |
| [extract-xiso](https://github.com/XboxDev/extract-xiso) build-202609111233 ("Make games smaller": Xbox discs without the unused part) | `Tools/GameLauncher/smaller/extract-xiso.exe`; Linux: inside the program (`oasis-play`); the official files | its own BSD-style license (text below) |
| [SharpCompress](https://github.com/adamhathcock/sharpcompress) 0.38 (unpacks the mods from the Switch mod store: .zip, .rar, .7z) | inside the program (`oasis-play`) | MIT (text below) |
| [ZstdSharp](https://github.com/oleg-st/ZstdSharp) (part of SharpCompress; reads compressed discs and save pictures, packs Wii U, Xbox 360 and 3DS games) | inside the program (`oasis-play`) | MIT (text below) |
| Oasis Sans, our joined font: the Arabic letters of [Vazirmatn](https://github.com/rastikerdar/vazirmatn) and the Latin letters of [IBM Plex Sans Arabic](https://github.com/IBM/plex) (made by `dev/make-font.py`) | `Tools/GameLauncher/fonts/`; also inside the program | SIL Open Font License 1.1 (`OFL.txt` next to the font) |
| [Font Awesome Free](https://fontawesome.com) 7.2 by Fonticons, Inc. (the icons in Settings) | `Tools/GameLauncher/fonts/fa-solid-900.ttf`; Linux: inside the program | icons CC BY 4.0, font SIL Open Font License 1.1 (`Tools/GameLauncher/fonts/FontAwesome-LICENSE.txt`) |
| System pictures and system information from the Linear ES-DE theme by the [ES-DE project](https://es-de.org), based on Weestuarty's work, with carousel icons by Szymon Kulak (MIT), with our changes (the games screen's pictures) | `Tools/GameLauncher/esde-theme/` (Linux: `Tools/esde-theme/`) | MIT (`LICENSE` and `CREDITS.md` in that folder); its system information files (`system/metadata/`) are CC BY-NC-SA 2.0, as their README says |
| Nintendo Switch 2 system picture, made from the photo "Nintendo Switch 2 in Handheld Mode" by Crisco 1492 ([Wikimedia Commons](https://commons.wikimedia.org/)) and the console's logo | `Tools/GameLauncher/esde-theme/system/systemart/switch2.webp` | CC BY-SA 4.0 (the photo, and our picture made from it); the logo is public domain |
| [Kenney Input Prompts](https://kenney.nl/assets/input-prompts) (controller and button pictures) | `Tools/GameLauncher/icons/` | CC0 1.0 (public domain) |
| Emulator logos in the setup (Cemu, Dolphin, DuckStation, Lichii, PCSX2, PPSSPP, RetroArch, RPCS3, Vita3K, Xenia, xemu) | inside the program (`oasis-play`), source in `linux/OasisPlay/Assets/setup-pics/emus/` | belong to each emulator's project; shown unchanged, only to name the emulator the setup installs |
| Which controller each Wii game is played with: a short table made from the lists of [GameTDB](https://www.gametdb.com) | inside the program (`oasis-play`), source in `linux/OasisPlay/WiiPads.cs` | from the GameTDB community, free to use in Wii projects with credit |
| Which Game Boy, Game Boy Color, Game Boy Advance and Game Gear games are for two or more over the link cable: names made from the players counts of [libretro-database](https://github.com/libretro/libretro-database), changed and added to | inside the program (`oasis-play`), source in `data/online/gb-link.json`, `gba-link.json` and `gear-link.json` (made by `data/tools/gb-link.py`) | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/), and so are these lists |
| Cheat lists for some PS1 and PS2 games, tidied and with Arabic names | `Emulators/DuckStation/cheats/`, `Emulators/PCSX2/cheats/` | from the community lists credited in the README |
| Arabic translations of [LaunchBox Games Database](https://gamesdb.launchbox-app.com) game descriptions | `Tools/GameLauncher/descriptions/launchbox/` (Linux: inside the program), source in `data/descriptions/launchbox/` | the original texts and their rights belong to LaunchBox and their authors; Oasis Play only translated them and shares the translations openly |

GameCube and Wii games are made smaller by the tool that comes with Dolphin. The packed Wii U and Xbox 360 files follow the open [ZArchive](https://github.com/Exzap/ZArchive) format by Exzap, and the packed 3DS files the Z3DS format of [Azahar](https://azahar-emu.org); both are written by Oasis Play's own code.

## Downloaded on your PC, not included

The emulators (DuckStation, PCSX2, RPCS3, Dolphin, Cemu, Lichii, xemu and its empty Xbox hard disk image, Xenia, Vita3K, RetroArch and its cores), covers and game information,
cheat and patch lists, Cemu graphic packs, the Switch mods picked from Lichii's mod store (GitHub, GameBanana), and [rclone](https://rclone.org) (MIT, to `Tools/rclone/`, only when the saves go to OneDrive, Google Drive or Dropbox), and the No-Intro and Redump lists of good game copies from [libretro-database](https://github.com/libretro/libretro-database) (CC BY-SA 4.0, to `Tools/dats/`, only when a game copy is checked), and for playing with a friend on one screen [Sunshine](https://github.com/LizardByte/Sunshine) and [Moonlight](https://github.com/moonlight-stream/moonlight-qt) (both GPL-3.0, to `Tools/online/`) with the [ViGEmBus](https://github.com/nefarius/ViGEmBus) controller driver on Windows (BSD-3-Clause), and for Nintendo 64 games with a friend [gopher64](https://github.com/gopher64/gopher64) (GPL-3.0, to `Tools/online/`), and for Dreamcast games with a friend [Flycast](https://github.com/flyinghead/flycast) (GPL-2.0, to `Tools/online/`), and for PlayStation 2 games with a friend a nightly build of [RetroArch](https://github.com/libretro/RetroArch) with the [LRPS2](https://github.com/libretro/ps2) core (both GPL-3.0, unchanged, one packed file on Oasis Play's own releases page with the license and where each source is, to `Tools/online/`) are downloaded from their own sources during the setup or later.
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

### chdman (part of MAME)

MAME as a whole is under the GNU General Public License version 2: <https://www.gnu.org/licenses/old-licenses/gpl-2.0.html> (the full text is also in `linux/OasisPlay/psxcore/COPYING` of Oasis Play's source). chdman's own files are under the BSD 3-Clause License:

```
Copyright (c) 1997-2026 MAMEdev and contributors (chdman and its CHD code: Aaron Giles and others, named in the source)

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

1. Redistributions of source code must retain the above copyright
   notice, this list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright
   notice, this list of conditions and the following disclaimer in the
   documentation and/or other materials provided with the distribution.

3. Neither the name of the copyright holder nor the names of its
   contributors may be used to endorse or promote products derived from
   this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS
IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED
TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A
PARTICULAR PURPOSE ARE DISCLAIMED.  IN NO EVENT SHALL THE COPYRIGHT
HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED
TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR
PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF
LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

It contains [zlib](https://zlib.net) (Copyright (C) 1995-2024 Jean-loup Gailly and Mark Adler, zlib license), the LZMA SDK by Igor Pavlov (public domain), and:

FLAC:

```
Copyright (C) 2000-2009  Josh Coalson
Copyright (C) 2011-2023  Xiph.Org Foundation

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions
are met:

- Redistributions of source code must retain the above copyright
notice, this list of conditions and the following disclaimer.

- Redistributions in binary form must reproduce the above copyright
notice, this list of conditions and the following disclaimer in the
documentation and/or other materials provided with the distribution.

- Neither the name of the Xiph.Org Foundation nor the names of its
contributors may be used to endorse or promote products derived from
this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
``AS IS'' AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED.  IN NO EVENT SHALL THE FOUNDATION OR
CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL,
EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO,
PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR
PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF
LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

Zstandard:

```
BSD License

For Zstandard software

Copyright (c) Meta Platforms, Inc. and affiliates. All rights reserved.

Redistribution and use in source and binary forms, with or without modification,
are permitted provided that the following conditions are met:

 * Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.

 * Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

 * Neither the name Facebook, nor Meta, nor the names of its contributors may
   be used to endorse or promote products derived from this software without
   specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR
ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES
(INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON
ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS
SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

utf8proc:

```
## utf8proc license ##

**utf8proc** is a software package originally developed
by Jan Behrens and the rest of the Public Software Group, who
deserve nearly all of the credit for this library, that is now maintained by the Julia-language developers.  Like the original utf8proc,
whose copyright and license statements are reproduced below, all new
work on the utf8proc library is licensed under the [MIT "expat"
license](http://opensource.org/licenses/MIT):

*Copyright &copy; 2014-2021 by Steven G. Johnson, Jiahao Chen, Tony Kelman, Jonas Fonseca, and other contributors listed in the git history.*

Permission is hereby granted, free of charge, to any person obtaining a
copy of this software and associated documentation files (the "Software"),
to deal in the Software without restriction, including without limitation
the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the
Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER
DEALINGS IN THE SOFTWARE.

## Original utf8proc license ##

*Copyright (c) 2009, 2013 Public Software Group e. V., Berlin, Germany*

Permission is hereby granted, free of charge, to any person obtaining a
copy of this software and associated documentation files (the "Software"),
to deal in the Software without restriction, including without limitation
the rights to use, copy, modify, merge, publish, distribute, sublicense,
and/or sell copies of the Software, and to permit persons to whom the
Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER
DEALINGS IN THE SOFTWARE.

## Unicode data license ##

This software contains data (`utf8proc_data.c`) derived from processing
the Unicode data files. The following license applies to that data:

**COPYRIGHT AND PERMISSION NOTICE**

*Copyright (c) 1991-2007 Unicode, Inc. All rights reserved. Distributed
under the Terms of Use in http://www.unicode.org/copyright.html.*

Permission is hereby granted, free of charge, to any person obtaining a
copy of the Unicode data files and any associated documentation (the "Data
Files") or Unicode software and any associated documentation (the
"Software") to deal in the Data Files or Software without restriction,
including without limitation the rights to use, copy, modify, merge,
publish, distribute, and/or sell copies of the Data Files or Software, and
to permit persons to whom the Data Files or Software are furnished to do
so, provided that (a) the above copyright notice(s) and this permission
notice appear with all copies of the Data Files or Software, (b) both the
above copyright notice(s) and this permission notice appear in associated
documentation, and (c) there is clear notice in each modified Data File or
in the Software as well as in the documentation associated with the Data
File(s) or Software that the data or software has been modified.

THE DATA FILES AND SOFTWARE ARE PROVIDED "AS IS", WITHOUT WARRANTY OF ANY
KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT OF
THIRD PARTY RIGHTS. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR HOLDERS
INCLUDED IN THIS NOTICE BE LIABLE FOR ANY CLAIM, OR ANY SPECIAL INDIRECT OR
CONSEQUENTIAL DAMAGES, OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF
USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR OTHER
TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR
PERFORMANCE OF THE DATA FILES OR SOFTWARE.

Except as contained in this notice, the name of a copyright holder shall
not be used in advertising or otherwise to promote the sale, use or other
dealings in these Data Files or Software without prior written
authorization of the copyright holder.

Unicode and the Unicode logo are trademarks of Unicode, Inc., and may be
registered in some jurisdictions. All other trademarks and registered
trademarks mentioned herein are the property of their respective owners.
```

### extract-xiso

This product includes software developed by in <in@fishtank.com>.

```
/*
 * Copyright (c) 2003 in <in@fishtank.com>
 * All rights reserved.
 *
 * Redistribution and use in source and binary forms, with or without
 * modification, are permitted provided that the following conditions
 * are met:
 *
 * 1. Redistributions of source code must retain the above copyright
 *    notice, this list of conditions and the following disclaimer.
 *
 * 2. Redistributions in binary form must reproduce the above copyright
 *    notice, this list of conditions and the following disclaimer in the
 *    documentation and/or other materials provided with the distribution.
 *
 * 3. All advertising materials mentioning features or use of this software
 *    must display the following acknowledgement:
 *
 *    This product includes software developed by in <in@fishtank.com>.
 *
 * 4. Neither the name of "in" nor the email address "in@fishtank.com"
 *    may be used to endorse or promote products derived from this software
 *    without specific prior written permission.
 *
 * THIS SOFTWARE IS PROVIDED `AS IS' AND ANY EXPRESS OR IMPLIED WARRANTIES
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND
 * FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED.  IN NO EVENT SHALL THE
 * AUTHOR OR ANY CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO,
 * PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS;
 * OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
 * WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR
 * OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF
 * ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
 */
```
