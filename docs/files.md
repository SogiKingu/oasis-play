# Where your files go | وين تحط ملفاتك

<p><a href="#بالعربي">عربي</a> · <a href="../README.md">Oasis Play</a></p>

## English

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
│   ├── Master System/  Game Gear/  Genesis/  Sega 32X/  Sega CD/  Saturn/  Dreamcast/  MSX/
│   ├── Atari 2600/  Atari 7800/  .a26  .a78
│   ├── TurboGrafx-CD/          .chd  .cue (PC Engine CD)
│   ├── Xbox/                   .iso made for the emulator (XISO)
│   ├── Xbox 360/               .iso  .xex  .zar
│   ├── PS Vita/                .vpk  .zip  .7z  (.pkg with its license in a .txt beside it)
│   └── Arcade/                 .zip (the name as it is, not unzipped)
├── BIOS/
│   ├── PS1/                    one PS1 BIOS, like SCPH1001.BIN (512 KB)
│   ├── PS2/                    one PS2 BIOS .bin (about 4 MB)
│   ├── PS3/                    PS3UPDAT.PUP (official PS3 firmware)
│   ├── Switch/
│   │   ├── Keys/               prod.keys  (title.keys optional)
│   │   └── Firmware/           firmware .zip or a folder of .nca files
│   ├── PS Vita/                PSVUPDAT.PUP  (PSP2UPDAT.PUP optional)
│   ├── Xbox/                   mcpx_1.0.bin (512 bytes)  Complex_4627.bin
│   ├── Dreamcast/              dc_boot.bin  dc_flash.bin
│   └── RetroArch/              Sega CD: bios_CD_U.bin / bios_CD_E.bin / bios_CD_J.bin
│       │                       Saturn:  mpr-17933.bin / sega_101.bin
│       │                       PC Engine CD: syscard3.pce
│       └── melonDS DS/         bios7.bin  bios9.bin  firmware.bin (optional)
└── Emulators/
    └── Cemu/                   keys.txt (only for encrypted Wii U games)
```

- **BIOS, firmware and keys:** choose the folder that has them during the setup, and each file goes where it belongs. Each BIOS folder has a README with the file names.
- **More than one disc:** put the discs in a folder with a `.m3u` file that lists them.
- **Translated or modded copies:** name them `<game> - AR` or `<game> - Mod`, next to the game.
- **A translated game on its own:** add the translation mark at the end of its name, like `<game> (Japan) (T-En)` for English or `(T-Ar)` for Arabic. It shows with its clean name, the original game's cover, and a note that it is translated. This works for every system.
- **PS3 and Wii U updates and DLC:** put them in their *Updates & DLC* folder, then press **Install new** on the emulator's page in Settings.

<div dir="rtl" align="right">

## بالعربي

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
│   ├── Master System/  Game Gear/  Genesis/  Sega 32X/  Sega CD/  Saturn/  Dreamcast/  MSX/
│   ├── Atari 2600/  Atari 7800/  .a26  .a78
│   ├── TurboGrafx-CD/          .chd  .cue (PC Engine CD)
│   ├── Xbox/                   .iso made for the emulator (XISO)
│   ├── Xbox 360/               .iso  .xex  .zar
│   ├── PS Vita/                .vpk  .zip  .7z  (.pkg with its license in a .txt beside it)
│   └── Arcade/                 .zip (the name as it is, not unzipped)
├── BIOS/
│   ├── PS1/                    SCPH1001.BIN (512 KB)
│   ├── PS2/                    PS2 BIOS .bin (~4 MB)
│   ├── PS3/                    PS3UPDAT.PUP
│   ├── Switch/
│   │   ├── Keys/               prod.keys  title.keys
│   │   └── Firmware/           .zip / .nca
│   ├── PS Vita/                PSVUPDAT.PUP  (PSP2UPDAT.PUP optional)
│   ├── Xbox/                   mcpx_1.0.bin (512 bytes)  Complex_4627.bin
│   ├── Dreamcast/              dc_boot.bin  dc_flash.bin
│   └── RetroArch/              bios_CD_U.bin / bios_CD_E.bin / bios_CD_J.bin
│       │                       mpr-17933.bin / sega_101.bin
│       │                       PC Engine CD: syscard3.pce
│       └── melonDS DS/         bios7.bin  bios9.bin  firmware.bin
└── Emulators/
    └── Cemu/                   keys.txt
```

<div dir="rtl" align="right">

- **ملفات النظام (BIOS) ونظام الجهاز والمفاتيح:** اختار المجلد اللي فيه ملفاتك وقت التثبيت، وكل ملف يروح لمكانه. وكل مجلد ملفات نظام (BIOS) فيه README بأسماء الملفات.
- **أكثر من قرص:** حط الأقراص في مجلد ومعها ملف `.m3u` فيه أسماءها.
- **النسخ المترجمة والمعدّلة:** سمّها `<اسم اللعبة> - AR` أو `<اسم اللعبة> - Mod`، جنب اللعبة.
- **لعبة مترجمة لحالها:** أضف علامة الترجمة في آخر الاسم، مثل `<اسم اللعبة> (Japan) (T-En)` للإنجليزي أو `(T-Ar)` للعربي. تطلع باسمها النظيف ومعها غلاف اللعبة الأصلية، وعليها علامة بلغة الترجمة. تنفع لكل الأجهزة.
- **تحديثات وإضافات بلايستيشن 3 وWii U:** حطها في مجلد *Updates & DLC* حقها، وبعدها اضغط **ثبّت الجديد** في صفحة المحاكي في الإعدادات.

</div>
