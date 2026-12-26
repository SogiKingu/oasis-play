# Oasis Play privacy policy

Last updated: December 26, 2026

Oasis Play is a free, open-source program that runs on your own PC (Windows or Linux). You need no account to use it, and it does not collect, sell or share information about you. The one part with an account and a server of ours is the friends list, and only if you choose to use it (below).

## What stays on your PC

- Your games, saves, settings and controller choices stay on your PC.
- When you sign in to a cloud service for your saves (OneDrive, Google Drive or Dropbox), the sign-in key that service gives back is kept only on your PC, in `Tools/rclone/rclone.conf` inside the Oasis Play folder. Oasis Play never sends it anywhere else.
- A RetroAchievements sign-in, if you turn achievements on, is kept the same way, only on your PC.

## The friends list (only if you use it)

Nothing is sent before you open the friends list and make an account. It asks for a username and a password: no email, no phone number, no real name.

What our friends service keeps, on Cloudflare's servers in our own account there:

- your username, and a check value made from your password. The password itself never leaves your device, and nobody can read it back, us included;
- your friends, friend requests and the players you blocked;
- the names of the devices you signed in on (such as the PC's name) and when each was last used, so you can sign any of them out;
- your status setting (shown, busy or hidden).

What passes through it while you are online: your status and, if you leave that on, the name of the game you are playing. Only your friends see them. An invite carries the game's name and a one-time code; it is erased when it is answered, or after 5 minutes.

What it never gets: your games, saves and pictures. It does not keep a list of what you played, and it does not store internet addresses. Cloudflare, as the company that runs the servers, sees the address each request comes from. As the owners of the account there, we could technically look up usernames and who is friends with whom; we do not use this for anything but running the list.

A visitor who signs in on your PC is signed out when Oasis Play closes. Their password is never kept there.

To stop it: "My status and account" > "My devices and account" > "Delete my account" erases the account and its friends list from the service. Only the username itself stays reserved for 30 days, so nobody can take it and pass for you; then it goes too. The switch in Settings > Players turns the whole feature off on this PC.

A game with a friend, by invite or by code, goes through RetroArch's public play servers. They see both players' internet addresses; the players do not see each other's.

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

آخر تحديث: 26 ديسمبر 2026

Oasis Play برنامج مجاني ومفتوح المصدر يشتغل على جهازك (ويندوز أو لينكس). ما يحتاج حساب عشان تستخدمه، وما يجمع معلومات عنك ولا يبيعها ولا يشاركها مع أحد. الشي الوحيد اللي له حساب وسيرفر من عندنا هو قائمة الأصدقاء، وبس لو اخترت تستخدمها (تحت).

## اللي يبقى على جهازك

- ألعابك وملفات حفظك وإعداداتك واختيارات يد التحكم تبقى على جهازك.
- لما تسجّل دخول خدمة سحابة لملفات الحفظ (OneDrive أو Google Drive أو Dropbox)، مفتاح الدخول اللي ترجّعه الخدمة يبقى على جهازك بس، في `Tools/rclone/rclone.conf` داخل مجلد Oasis Play. Oasis Play ما يرسله لأي مكان ثاني.
- تسجيل دخول RetroAchievements، لو شغّلت الإنجازات، يبقى بنفس الطريقة على جهازك بس.

## قائمة الأصدقاء (بس لو استخدمتها)

ما ينرسل أي شي قبل ما تفتح قائمة الأصدقاء وتسوي حساب. الحساب يوزر وكلمة سر بس: بدون إيميل ولا رقم جوال ولا اسمك الحقيقي.

اللي تحفظه خدمة الأصدقاء، على سيرفرات Cloudflare في حسابنا هناك:

- اليوزر، وقيمة تحقق مأخوذة من كلمة السر. كلمة السر نفسها ما تطلع من جهازك، وما يقدر أحد يقراها، حتى حنا؛
- أصدقاؤك وطلبات الصداقة واللاعبين اللي حظرتهم؛
- أسماء الأجهزة اللي دخلت منها (مثل اسم الكمبيوتر) وآخر مرة استخدمت كل واحد، عشان تقدر تطلّع أي جهاز منها؛
- اختيارك للحالة (ظاهر أو مشغول أو مخفي).

اللي يمر فيها وأنت متصل: حالتك، واسم اللعبة اللي تلعبها لو خليته شغّال. ما يشوفها إلا أصحابك. والدعوة فيها اسم اللعبة ورمز لمرة وحدة، وتنمسح لما ينرد عليها أو بعد 5 دقايق.

اللي ما يوصلها أبداً: ألعابك وملفات حفظك وصورك. وما تحفظ سجل باللي لعبته، ولا تخزّن عناوين الإنترنت. Cloudflare، لأنها الشركة اللي تشغّل السيرفرات، تشوف العنوان اللي يجي منه كل طلب. وحنا كأصحاب الحساب هناك نقدر تقنياً نشوف اليوزرات ومين صاحب مين، وما نستخدم هالشي إلا لتشغيل القائمة.

الضيف اللي يدخل على جهازك يطلع حسابه لما يتقفل Oasis Play، وكلمة سره ما تنحفظ عندك.

عشان توقفها: «حالتي وحسابي» ثم «أجهزتي وحسابي» ثم «احذف حسابي»، ويتحذف الحساب وقائمة أصحابه من الخدمة. اليوزر نفسه بس يبقى محجوز 30 يوم عشان ما ياخذه أحد ويتظاهر إنه أنت، وبعدها يروح هو بعد. وفي الإعدادات، صفحة اللاعبين، زر يوقف الميزة كلها على هالجهاز.

اللعب مع صاحبك، بدعوة أو برمز، يمر من سيرفرات اللعب العامة حقت RetroArch. هي تشوف عنوان الإنترنت حق اللاعبين الاثنين، واللاعبين ما يشوفون عناوين بعض.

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
