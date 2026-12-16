# Contributing to Oasis Play · المساهمة في Oasis Play

Thanks for helping. Fixes, tests on real devices, translations and ideas are all welcome.

## Before you start

- For anything bigger than a small fix, open an [issue](https://github.com/SogiKingu/oasis-play/issues) first so we agree on it.
- Found a bug? Say your Oasis Play version (in Settings), your system (Windows or Linux, and the device), your controller, and the steps that lead to it. The log in `Tools/oasis-log.txt` helps a lot.
- Never share or ask for games, BIOS files, firmware or keys.

## Making a change

1. Fork the repository and make a branch from `main`.
2. Keep Windows and Linux working the same way. A fix on one system should cover the other, or say why it does not.
3. Test on the system you changed, and say how in the pull request.
4. Keep what the player sees simple: short Arabic and English text, nothing lost, and say what happens and how long it takes.
5. Open a pull request that says what changed and how you tested it.

## Layout

- `installer/`: the Windows setup's steps (PowerShell, run hidden by the setup) and `Setup.exe`'s source
- `payload/`: what goes on the player's PC: the game launcher, the in-game menu, the systems and the games screen's pictures
- `linux/OasisPlay/`: Oasis Play itself, Windows and Linux: the games screen, the setup and Settings (C#, .NET 8, Avalonia)
- `data/`: the game descriptions, the Arabic names and translations' list, and the tools that make them (built into the app on Linux, copied into the package on Windows)
- `dev/`: helpers for building and testing, not shipped
- `.github/workflows/`: the release builds

## Building

Both need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). Windows also needs Windows 10 or 11 with Windows PowerShell 5.1 (built in).

- Windows programs (`Setup.exe`, `StartGames.exe`, `GameLauncher.exe` and `oasis-play.exe`, the app itself; the setup is `oasis-play.exe setup`, started by `Setup.exe`):
  ```powershell
  ./installer/src/Build-Exes.ps1 -Version 0.0.0 -Out built
  ```
  To run them, copy `StartGames.exe`, `GameLauncher.exe` and `oasis-play.exe` into `payload/Tools/GameLauncher/` and `Setup.exe` to the top of the repository, put the game descriptions in with `./dev/copy-data.ps1 -Payload payload` (their one copy is in `data/`), then run `Setup.exe`.
- The app on Linux:
  ```bash
  dotnet publish linux/OasisPlay -c Release -r linux-x64 -o out
  ```
- Releases are built by GitHub Actions from a `vX.Y.Z` tag ([release.yml](.github/workflows/release.yml)).

## License

Contributions are under the project's license, [GPL-3.0](LICENSE).

## Contributors

- [Muhammad Alfaifi](https://github.com/Alfaifi): fixes to the setup and the saves page

<div dir="rtl" align="right">

## قبل ما تبدأ

شكراً على مساعدتك. الإصلاحات، والتجربة على أجهزة حقيقية، والترجمة، والأفكار كلها مرحّب فيها.

- لأي شي أكبر من إصلاح صغير، افتح [Issue](https://github.com/SogiKingu/oasis-play/issues) أول عشان نتفق عليه.
- لقيت مشكلة؟ اكتب رقم نسختك (يطلع في الإعدادات)، ونظامك (ويندوز أو لينكس، ونوع الجهاز)، ويد التحكم، والخطوات اللي توصّل للمشكلة. ملف السجل `Tools/oasis-log.txt` يساعد كثير.
- لا تشارك ولا تطلب ألعاب ولا ملفات نظام (BIOS) ولا نظام الجهاز ولا مفاتيح.

## كيف تساهم

1. سوّ Fork للمستودع وفرع جديد من `main`.
2. خلّ ويندوز ولينكس يشتغلون بنفس الطريقة. الإصلاح في نظام لازم يغطي الثاني، أو يقول ليش لا.
3. جرّب على النظام اللي غيّرت فيه، وقل كيف جرّبت في الـ Pull Request.
4. خلّ اللي يشوفه اللاعب بسيط: كلام عربي وإنجليزي قصير، وما يضيع شي، وقل وش بيصير وكم ياخذ.
5. افتح Pull Request يقول وش تغيّر وكيف جرّبته.

## ترتيب المشروع

- `installer/`: خطوات برنامج التثبيت في ويندوز (PowerShell، يشغّلها برنامج التثبيت بالخلفية) وكود `Setup.exe`
- `payload/`: اللي ينحط في جهاز اللاعب: مشغّل الألعاب، والقائمة داخل اللعبة، والأجهزة وصور واجهة الألعاب
- `linux/OasisPlay/`: Oasis Play نفسه، ويندوز ولينكس: واجهة الألعاب وبرنامج التثبيت والإعدادات (C# و.NET 8 وAvalonia)
- `data/`: وصف الألعاب، والأسماء العربية وقائمة الترجمات، والأدوات اللي تسويها (داخل البرنامج في لينكس، وتنحط في الحزمة في ويندوز)
- `dev/`: أدوات للبناء والتجربة، ما تنحط عند اللاعب
- `.github/workflows/`: بناء الإصدارات

## البناء

- الاثنين يحتاجون [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)، وويندوز يحتاج بعد ويندوز 10 أو 11 مع Windows PowerShell 5.1 (موجود فيه).
- أوامر البناء في [القسم الإنجليزي فوق](#building). عشان تشغّل برامج ويندوز: حط `StartGames.exe` و`GameLauncher.exe` و`oasis-play.exe` في `payload/Tools/GameLauncher/` و`Setup.exe` في أعلى المستودع، وحط وصف الألعاب بـ `./dev/copy-data.ps1 -Payload payload` (نسخته الوحيدة في `data/`)، وشغّل `Setup.exe`.
- الإصدارات تنبني في GitHub Actions من تاق `vX.Y.Z` ([release.yml](.github/workflows/release.yml)).

## الرخصة

المساهمات تكون تحت رخصة المشروع، [GPL-3.0](LICENSE).

## المساهمين

- [محمد الفيفي](https://github.com/Alfaifi): إصلاحات في برنامج التثبيت وصفحة ملفات الحفظ

</div>
