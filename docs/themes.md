# ثيمات واجهة الألعاب | Game browser themes

> هذي الواجهة للحين تجربة (المرحلة الأولى)، وأيقونة Oasis Play تفتح ES-DE مثل قبل.
> The game browser is still a trial (phase 0); the Oasis Play icon still opens ES-DE.

## بالعربي

الثيم مجلد فيه ملف واحد اسمه `theme.json`، ومعه الصور اللي تبغاها (اختياري).

**وين تحطه:** في مجلد Oasis Play، داخل `Themes`:

```
<مجلد Oasis Play>/Themes/<اسم-الثيم>/theme.json
```

بعدها افتح الواجهة، وفي صفحة الأجهزة اضغط □ (أو Tab في الكيبورد) لين يطلع ثيمك، أو اختره من القائمة ☰. الواجهة تحفظ آخر ثيم اخترته.
التحديثات ما تلمس مجلد `Themes`، فثيمك يبقى.

**أسهل طريقة:** انسخ مجلد `Tools/Themes/oasis` إلى `Themes`، وغيّر الاسم و`id` والألوان.

### المثال

```jsonc
{
  "id": "my-theme",                                  // اسم قصير بالإنجليزي، بدون مسافات
  "name": { "ar": "ثيمي", "en": "My theme" },
  "author": "اسمك",
  "colors": {                                        // كل لون بصيغة #RRGGBB (أو #AARRGGBB مع الشفافية)
    "background": "#1B4350",  // الخلفية
    "helpBar":    "#0F2A33",  // الشريط اللي تحت (أزرار يد التحكم)
    "text":       "#FFF4E2",  // الكلام
    "text2":      "#F3C98B",  // الكلام الثاني (الشركة والسنة)
    "listText":   "#8FBFC2",  // أسماء الألعاب في القائمة
    "selected":   "#FFB062",  // اللي مختار الحين
    "selectedText": "#1B1208",// الكلام فوق الزر المختار
    "panel":      "#15394A",  // مربعات المعلومات
    "label":      "#5FD1CB",  // عناوين مربعات المعلومات
    "line":       "#FFF4E2"   // الخطوط
  },
  "systems": {
    "layout": "carousel",       // carousel: صف أجهزة والمختار كبير في النص | grid: مربعات
                                // hero: صف صغير فوق والمختار كبير مع وصفه | wheel: الأسماء على عجلة والصورة جنبها
    "background": "bg.jpg",     // صورة الخلفية (من مجلد الثيم)، أو null بدون صورة
    "dim": 0.35,                // كم تغمق الخلفية عشان ينقرى الكلام (0 إلى 0.95)
    "ramadanBackground": "ramadan.jpg",
    "visible": 9.2,             // كم جهاز يبان في الصف (3 إلى 15)
    "selectedScale": 3,         // كم مرة يكبر الجهاز المختار (1 إلى 4)
    "band": true,               // الخطين والشريط الغامق ورا الأجهزة
    "bandOpacity": 0.55
  },
  "games": {
    "layout": "list",           // list: أسماء وصورة ووصف | grid: أغلفة في صفوف
                                // hero: صورة اللعبة على الشاشة كلها والأغلفة تحت | wheel: الأسماء على عجلة والصور جنبها
    "background": null,
    "image": "screenshots",     // الصورة الكبيرة: screenshots أو titlescreens أو covers
    "columns": 6                // كم غلاف في الصف (3 إلى 10)
  },
  "corner": 0,                  // تدوير زوايا المربعات (0 إلى 40)
  "textScale": 1                // حجم الكلام (0.7 إلى 1.6)
}
```

أي شي ما تكتبه يأخذ قيمة ثيم «الواحة». يعني تقدر تسوي ثيم فيه ألوان بس.

### الصور

- **الخلفية:** حط الصورة في مجلد الثيم واكتب اسمها في `background`. خلها 3840×2160 عشان تطلع حادة على تلفزيونات 4K. لو ما لقيناها في مجلدك نستخدم صور «الواحة».
- **صور الأجهزة:** حط `systems/<اسم-الجهاز>.webp` (أو png أو jpg) في مجلد الثيم، مثل `systems/snes.png`.
  الجهاز اللي ما له صورة عندك ياخذ صورة «الواحة». خل الصور مربعة وبخلفية شفافة. يُفضّل 1600×1600 أو أكبر عشان تطلع حادة على شاشات 4K.
  أسماء الأجهزة هي نفس أسماء المجلدات في `ES-DE/ES-DE/gamelists` (snes, psx, gba ...).

### لو فيه غلط

الثيم اللي فيه غلط في الملف ما يطلع في القائمة، وما يوقف الواجهة. السبب ينكتب في `oasis-log.txt` جنب البرنامج.
تقدر تكتب ملاحظات `//` داخل الملف، وما يضر لو تركت فاصلة زيادة في آخر سطر.

## English

A theme is a folder with one file, `theme.json`, plus any pictures it uses (optional).

**Where:** in the Oasis Play folder, under `Themes`:

```
<Oasis Play folder>/Themes/<theme-name>/theme.json
```

Open the browser and, on the systems page, press □ (or Tab on a keyboard) until yours shows, or pick it in the ☰ menu. The browser remembers the last theme. Updates never touch the `Themes` folder.

**Easiest start:** copy `Tools/Themes/oasis` to `Themes`, then change the name, the `id` and the colours.

The keys are the same as the Arabic example above:
- **`colors`**: `#RRGGBB` or `#AARRGGBB`. `selectedText` is the text on a chosen button.
- **`systems.layout`**: `carousel`, `grid`, `hero` (a small row on top, the chosen one big with its story) or `wheel` (names on a curve, the picture beside them).
- **`games.layout`**: `list`, `grid`, `hero` (the game's picture over the whole screen, covers in a row) or `wheel` (names on a curve, the photos beside them).
- **`systems.dim`** and **`games.dim`**: how much darker the background is drawn (0 to 0.95), so the text reads.
- **`games.image`**: `screenshots`, `titlescreens` or `covers`.
- **`corner`** and **`textScale`**: control the rounded corners and the text size.

Anything left out takes the Oasis value, so a theme can be only colours.

**Pictures:**
- **Background:** looked up in the theme folder first, then in the Oasis pictures. Use 3840×2160 so it stays sharp on 4K TVs.
- **System pictures:** go in `systems/<system>.webp|png|jpg`, square and transparent, ideally 1600×1600 or larger for 4K. The system names are the folder names in `ES-DE/ES-DE/gamelists`.

**Errors:** a theme with an error in its file is left out and never stops the browser. The reason is written to `oasis-log.txt` next to the program. Comments (`//`) and a trailing comma are fine.

## Try it | جرّبها

```
oasis-play library                        # Linux
oasis-play.exe library --root C:\Oasis    # Windows (test)
oasis-play library --theme shelves --lang en
```
