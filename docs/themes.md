# ثيمات واجهة الألعاب | Game browser themes

## بالعربي

واجهة الألعاب لها شكلين: **الصحراء** (داكن) و**الصحراء (فاتح)**، وتبدّل بينهم من زر الشكل فوق، أو Ctrl+T، أو من القائمة ☰.
وفيه ثيمات جاهزة وألوان وخلفية من صورك، تختارها من الإعدادات، صفحة «الشكل والواجهة»، بدون أي ملفات.

وللي يبغى يسوي ثيم بنفسه: تقدر تغيّر ألوانهم وصورهم بثيم منك: مجلد فيه ملف واحد اسمه `theme.json`، ومعه الصور اللي تبغاها (اختياري).

**وين تحطه:** في مجلد Oasis Play، داخل `Themes`:

```
<مجلد Oasis Play>/Themes/<اسم-الثيم>/theme.json
```

ثيمك ياخذ مكان الشكل اللي له نفس الـ `id`: `desert` للداكن، و`desert-light` للفاتح.
التحديثات ما تلمس مجلد `Themes`، فثيمك يبقى. ولو تبغى ترجع للشكل الأصلي، احذف مجلد ثيمك.

ثيم المجلد يطلع لما يكون المختار في الإعدادات «الصحراء» بلونها وخلفيتها. إذا اخترت ثيم ثاني، اختيارك هو اللي يطلع.

**أسهل طريقة:** انسخ مجلد `Tools/Themes/desert` (أو `desert-light`) إلى `Themes`، وغيّر الألوان والصور.

### المثال

```jsonc
{
  "id": "desert",                                    // desert = الشكل الداكن، desert-light = الفاتح
  "name": { "ar": "ثيمي", "en": "My theme" },
  "author": "اسمك",
  "colors": {                                        // كل لون بصيغة #RRGGBB (أو #AARRGGBB مع الشفافية)
    "background": "#111318",  // الخلفية
    "helpBar":    "#C80B0D12",// الشريط اللي تحت (أزرار يد التحكم)
    "text":       "#F4F1EC",  // الكلام
    "text2":      "#B9B2A8",  // الكلام الثاني (الشركة والسنة)
    "listText":   "#9A938A",  // الكلام الخفيف
    "selected":   "#FFB062",  // اللي مختار الحين
    "selectedText": "#1B1208",// الكلام فوق الزر المختار
    "panel":      "#1FFFFFFF",// المربعات
    "label":      "#FFB062",  // العناوين
    "line":       "#F4F1EC"   // الخطوط
  },
  "systems": {
    "background": "bg.jpg",     // صورة الخلفية في صفحة الأجهزة (من مجلد الثيم)، أو null بدون صورة
    "dim": 0.3,                 // كم تغمق الخلفية عشان ينقرى الكلام (0 إلى 0.95)
    "ramadanBackground": "ramadan.jpg"
  },
  "games": {
    "background": "games.jpg",  // صورة الخلفية في صفحة الألعاب
    "dim": 0.5,
    "image": "covers"           // صورة اللعبة: covers أو screenshots أو titlescreens
  },
  "glitter": true,              // اللمعات الخفيفة ورا كل شي
  "corner": 20,                 // تدوير زوايا المربعات (0 إلى 40)
  "textScale": 1                // حجم الكلام (0.7 إلى 1.6)
}
```

أي شي ما تكتبه ياخذ القيمة الأساسية حقت البرنامج. يعني تقدر تسوي ثيم فيه ألوان بس.
طريقة عرض الألعاب (صف، شبكة، رفوف) تختارها من القائمة ☰، مو من الثيم.

### الصور

- **الخلفية:** حط الصورة في مجلد الثيم واكتب اسمها في `background`. خلها 3840×2160 عشان تطلع حادة على تلفزيونات 4K. لو ما لقيناها في مجلدك نستخدم صور Oasis Play.
- **صور الأجهزة وشعاراتها:** في مجلدات `badges` و`logos` داخل مجلد الثيم، باسم الجهاز (مثل `snes.png`)، مثل `logos` في `Tools/Themes/desert`. `badges` للشعارات الغامقة فوق البطاقة البيضاء، ولو ما حطيتها تطلع شعارات الشكل الفاتح. خلّها في ثيمك: ما تندوّر في مكان ثاني.

### لو فيه غلط

الثيم اللي فيه غلط في الملف ما ينقرى، وما يوقف الواجهة: ترجع للشكل الأصلي. السبب ينكتب في `oasis-log.txt` جنب البرنامج.
تقدر تكتب ملاحظات `//` داخل الملف، وما يضر لو تركت فاصلة زيادة في آخر سطر.

## English

The game browser has two looks: **Desert** (dark) and **Desert (light)**, switched with the look button at the top, Ctrl+T, or the ☰ menu.
Ready themes, colours and a background from your own pictures are in Settings, "Look and layout", with no files to write.

To make a theme yourself: a theme of your own changes their colours and pictures: a folder with one file, `theme.json`, plus any pictures it uses (optional).

**Where:** in the Oasis Play folder, under `Themes`:

```
<Oasis Play folder>/Themes/<theme-name>/theme.json
```

Your theme takes the place of the look with the same `id`: `desert` for the dark one, `desert-light` for the light one.
Updates never touch the `Themes` folder. To go back to the original look, delete your theme's folder.

The folder's theme shows while Settings has Desert picked, with its own colour and background. If you pick another theme there, your pick is what shows.

**Easiest start:** copy `Tools/Themes/desert` (or `desert-light`) to `Themes`, then change the colours and pictures.

The keys are the same as the Arabic example above:
- **`colors`**: `#RRGGBB` or `#AARRGGBB`. `selectedText` is the text on a chosen button.
- **`systems.background`** and **`games.background`**: the background picture of the systems page and the games page (`null`: none); `systems.ramadanBackground` in Ramadan.
- **`systems.dim`** and **`games.dim`**: how much darker the background is drawn (0 to 0.95), so the text reads.
- **`games.image`**: `covers`, `screenshots` or `titlescreens`.
- **`glitter`**, **`corner`** and **`textScale`**: the soft glints behind everything, the rounded corners and the text size.

Anything left out takes the program's own value, so a theme can be only colours. The view (row, grid or shelves) is picked in the ☰ menu, not in the theme.

**Pictures:**
- **Background:** looked up in the theme folder first, then in Oasis Play's own pictures. Use 3840×2160 so it stays sharp on 4K TVs.
- **System badges and logos:** in `badges` and `logos` inside the theme folder, named after the system (like `snes.png`), like `logos` in `Tools/Themes/desert`. `badges` holds the dark logos shown on the white badge; without it, the light look's logos are used. Keep yours in your theme: they are not looked for anywhere else.

**Errors:** a theme with an error in its file is left out and never stops the browser: the original look shows. The reason is written to `oasis-log.txt` next to the program. Comments (`//`) and a trailing comma are fine.

## Try it | جرّبها

```
oasis-play library                                  # Linux
oasis-play.exe library --root C:\Oasis              # Windows (test)
oasis-play library --theme desert-light --lang en
```
