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

## Building

Both need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

- Windows programs (`Setup.exe`, `StartGames.exe`, `GameLauncher.exe` and `oasis-play.exe`, the app itself; the setup is `oasis-play.exe setup`, started by `Setup.exe`):
  ```powershell
  ./installer/src/Build-Exes.ps1 -Version 0.0.0 -Out built
  ```
- The app on Linux:
  ```bash
  dotnet publish linux/OasisPlay -c Release -r linux-x64 -o out
  ```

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

أوامر البناء في القسم الإنجليزي فوق.

## الرخصة

المساهمات تكون تحت رخصة المشروع، [GPL-3.0](LICENSE).

## المساهمين

- [محمد الفيفي](https://github.com/Alfaifi): إصلاحات في برنامج التثبيت وصفحة ملفات الحفظ

</div>
