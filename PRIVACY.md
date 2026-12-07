# Oasis Play privacy policy

Last updated: December 1, 2026

Oasis Play is a free, open-source program that runs on your own PC (Windows or Linux). It has no servers and no accounts of its own, and it does not collect, sell or share any information about you.

## What stays on your PC

- Your games, saves, settings and controller choices stay on your PC.
- When you sign in to a cloud service for your saves (OneDrive, Google Drive or Dropbox), the sign-in key that service gives back is kept only on your PC, in `Tools/rclone/rclone.conf` inside the Oasis Play folder. Oasis Play never sends it anywhere else.
- A RetroAchievements sign-in, if you turn achievements on, is kept the same way, only on your PC.

## Google Drive, OneDrive and Dropbox

If you choose to keep your saves in one of them, Oasis Play uses [rclone](https://rclone.org) to:

- copy your save files to a folder named `EmuSaves` in your cloud storage after you play, and
- copy newer save files from that folder back to your PC when Oasis Play opens (when you played on another PC),
- write one small test file there when it checks the saves place, and delete it right after.

That is all it does with your cloud storage. It never deletes your saves there.

With Google Drive, Oasis Play asks only for the `drive.file` permission: it can see and change only the files it made itself (the `EmuSaves` folder), not the rest of your Drive. Oasis Play's use of information received from Google APIs follows the [Google API Services User Data Policy](https://developers.google.com/terms/api-services-user-data-policy), including the Limited Use requirements.

To stop it: choose "On this PC only" on the saves page, and remove Oasis Play's access from your account
([Google](https://myaccount.google.com/permissions), [Microsoft](https://account.live.com/consent/Manage), [Dropbox](https://www.dropbox.com/account/connected_apps)).
Your saves in the cloud stay there until you delete them yourself.

## Other things Oasis Play downloads

Oasis Play downloads emulators, game covers and information, cheat lists and its own updates from their public sources (such as GitHub). These requests carry only what is needed to download the files (like any web browser), never your saves or your sign-ins.

## Contact

Questions: open an issue at https://github.com/SogiKingu/oasis-play/issues or email oasisplay.app@gmail.com

---

# سياسة الخصوصية في Oasis Play

آخر تحديث: 1 ديسمبر 2026

Oasis Play برنامج مجاني ومفتوح المصدر يشتغل على جهازك (ويندوز أو لينكس). ما عنده سيرفرات ولا حسابات خاصة فيه، وما يجمع أي معلومات عنك ولا يبيعها ولا يشاركها مع أحد.

## اللي يبقى على جهازك

- ألعابك وملفات حفظك وإعداداتك واختيارات يد التحكم تبقى على جهازك.
- لما تسجّل دخول خدمة سحابة لملفات الحفظ (OneDrive أو Google Drive أو Dropbox)، مفتاح الدخول اللي ترجّعه الخدمة يبقى على جهازك بس، في `Tools/rclone/rclone.conf` داخل مجلد Oasis Play. Oasis Play ما يرسله لأي مكان ثاني.
- تسجيل دخول RetroAchievements، لو شغّلت الإنجازات، يبقى بنفس الطريقة على جهازك بس.

## Google Drive و OneDrive و Dropbox

لو اخترت تحفظ ملفات حفظك في وحدة منها، Oasis Play يستخدم [rclone](https://rclone.org) عشان:

- ينسخ ملفات الحفظ لمجلد اسمه `EmuSaves` في السحابة حقتك بعد ما تلعب،
- وينسخ ملفات الحفظ الأحدث من هالمجلد لجهازك لما تفتح Oasis Play (لو لعبت في جهاز ثاني)،
- ويكتب ملف تجربة صغير هناك لما يفحص مكان ملفات الحفظ، وبعدها يمسحه على طول.

هذا كل اللي يسويه في السحابة حقتك، وما يمسح ملفات حفظك هناك أبداً.

في Google Drive، Oasis Play يطلب صلاحية `drive.file` بس: يقدر يشوف ويعدّل الملفات اللي سواها هو (مجلد `EmuSaves`)، وما يشوف باقي ملفاتك. واستخدامه للمعلومات اللي تجي من Google يمشي على [سياسة بيانات مستخدمي Google API](https://developers.google.com/terms/api-services-user-data-policy)، ومنها شروط الاستخدام المحدود.

عشان توقفه: اختار "على هالجهاز بس" في صفحة ملفات الحفظ، وشيل صلاحية Oasis Play من حسابك
([Google](https://myaccount.google.com/permissions)، [Microsoft](https://account.live.com/consent/Manage)، [Dropbox](https://www.dropbox.com/account/connected_apps)).
ملفات حفظك في السحابة تبقى هناك لين تمسحها بنفسك.

## أشياء ثانية ينزّلها Oasis Play

Oasis Play ينزّل المحاكيات وصور الألعاب ومعلوماتها وقوائم أكواد الغش وتحديثاته من مصادرها العامة (مثل GitHub). هالطلبات ما فيها إلا اللي يحتاجه التنزيل (مثل أي متصفح)، وما فيها ملفات حفظك ولا تسجيلات دخولك أبداً.

## التواصل

للأسئلة: افتح issue في https://github.com/SogiKingu/oasis-play/issues أو راسلنا على oasisplay.app@gmail.com
