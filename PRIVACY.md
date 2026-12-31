# Oasis Play privacy policy

Last updated: December 26, 2026

Oasis Play is a free, open-source program that runs on your own PC (Windows or Linux). You need no account to use it, and it does not collect, sell or share information about you. The one part with an account and a server of ours is the friends list, and only if you choose to use it (below).

## What stays on your PC

- Your games, saves, settings and controller choices stay on your PC.
- When you sign in to a cloud service for your saves (OneDrive, Google Drive or Dropbox), the sign-in key that service gives back is kept only on your PC, in `Tools/rclone/rclone.conf` inside the Oasis Play folder. Oasis Play never sends it anywhere else.
- A RetroAchievements sign-in, if you turn achievements on, is kept the same way, only on your PC.

## The friends list (only if you use it)

Nothing is sent before you open the friends list. Opening it to sign in asks our service for a code you can use from your phone, and tells it this PC's name; the code ends when you close it. An account asks for a username and a password: no email, no phone number, no real name.

What our friends service keeps, on Cloudflare's servers in our own account there:

- your username, and check values made from your password and your recovery code. The password itself never leaves your device, and nobody can read it back, us included;
- your friends, friend requests and the players you blocked;
- the names of the devices you signed in on (such as the PC's name) and when each was last used, so you can sign any of them out;
- your status setting (shown, busy or hidden).

What passes through it while you are online: your status and, if you leave that on, the name of the game you are playing. Only your friends see them. An invite carries the game's name and a one-time code; it is erased when it is answered, or after 5 minutes. For a game on one of your screens, or a Nintendo 64, GameCube, Wii or Switch game (all below), the two PCs also pass each other their addresses and one-time keys through it, encrypted on the way; the service hands these on and does not keep them.

What it never gets: your games, saves and pictures. It does not keep a list of what you played, and it does not store internet addresses. Cloudflare, as the company that runs the servers, sees the address each request comes from. As the owners of the account there, we could technically look up usernames and who is friends with whom; we do not use this for anything but running the list.

A visitor who signs in on your PC is signed out when Oasis Play closes. Their password is never kept there.

To stop it: "My status and account" > "My devices and account" > "Delete my account" erases the account and its friends list from the service. Only the username itself stays reserved for 30 days, so nobody can take it and pass for you; then it goes too. The switch in Settings > Online turns the whole feature off on this PC.

A game with a friend is played in one of two ways:

- **Each on their own PC** (the other old Nintendo, Sega and Atari systems, TurboGrafx-CD and arcade games), by invite or by code: it goes through RetroArch's public play servers. They see both players' internet addresses; the players do not see each other's. **PlayStation 1**, **PlayStation 2**, **Saturn**, **Dreamcast**, **MSX**, **Atari 7800**, **Game Boy**, **Game Boy Color**, **Game Gear**, **Nintendo 64**, **GameCube**, **Wii**, **Switch**, **3DS**, **DS**, **PSP** and original **Xbox** games go by invite only and not through any server: the two PCs connect straight to each other, encrypted, as for the way below, so **each PC knows the other's internet address**. Only the game's own data goes between them (the controllers, the username, the version of the emulator, the game's number and its save): nobody sees the other's screen. On Switch, 3DS, DS, PSP and Xbox no save goes between them: each plays on their own. On Game Boy, Game Boy Color and Game Gear each plays on their own save too, but both saves are on both PCs while you play, because each PC runs the two consoles. **PS Vita** games play this way only in one home, on one network: the game itself talks to the other PC there, not encrypted and not through the internet, and Oasis Play sends only the username and the version of the emulator. On Windows it asks you once to let the PCs of your home network reach Vita3K.
- **On one player's screen** (any home console): the PC with the game sends its picture and sound to the friend's PC, and the friend's controller presses come back. The two PCs connect straight to each other, encrypted, with nothing of ours in between, so **each PC knows the other's internet address**, and the friend sees **the whole screen**, not only the game. The friend has a controller only: no mouse, no keyboard, no files. It stops when the game closes. To find each other, both PCs ask a public Cloudflare server (stun.cloudflare.com) for their own internet address. Only invite people you know.

Playing on one player's screen needs two free programs, Sunshine and Moonlight, and on Windows a small controller driver, ViGEmBus. They are downloaded once from their own pages on GitHub, when you first use it. They run only while you play this way. Nintendo 64 games each on your own PC need one more, gopher64, 3DS games another, Azahar, and Dreamcast games another, Flycast; each is downloaded once from its page on GitHub in the same way, the first time you play such a game with a friend. PlayStation 2 games need a newer RetroArch with its LRPS2 core, downloaded once from Oasis Play's own page on GitHub. "Remove the online programs" in Settings > Online takes these programs away; the controller driver stays until you remove it from Windows' own list of apps, and on Linux a small rule for made-up controllers stays (/etc/udev/rules.d/60-oasis-uinput.rules). "Check the connection" in Settings > Online asks the same Cloudflare server and our friends service, and sends nothing about you.

## PlayStation 3 games' own online (only if you sign in)

Some PlayStation 3 games have online play in their own menu. It goes through [RPCN](https://github.com/RipleyTom/rpcn), the free network of the RPCS3 emulator, run by its developers, not by us. When you make an account or sign in from Settings > Online, Oasis Play sends RPCN your username, a value made from your password (never the password as you typed it) and, for a new account or a forgotten password, your email, which RPCN uses to send you a code. Oasis Play does not keep the email. The sign-in is kept in RPCS3's own file on your PC. While you play, RPCS3 talks to RPCN, and the people you play with online may see your internet address, as in most online games. "Sign out" there removes it from this PC.

## Dreamcast games' own online (only if you enter it in the game)

Some Dreamcast games have internet play in their own menu. It goes through DCNet, the free network of the Flycast emulator, run by its developer, not by us. Nothing is sent until you go online from inside the game; then DCNet, and the people you play with, may see your internet address. The game itself may ask you to choose a name. When online play is closed for a child in Settings > Online, it is closed here too.

## PSP games' own online (only if you set it up)

Some PSP games play online again through free servers run by fans, not by us, which PPSSPP knows. It is off until you pick a name in Settings > Online. The name is kept on your PC, there is no password, and Oasis Play sends it nowhere: PPSSPP gives it to the game's server when you choose to play online. That server, and the people you play with, may then see your internet address, and the server shows you its own rules. PPSSPP also fetches the list of these servers from ppsspp.org. "Turn PSP online off" there removes the name. When online play is closed for a child in Settings > Online, it is closed here too.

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

ما ينرسل أي شي قبل ما تفتح قائمة الأصدقاء. ولما تفتحها عشان تسجّل دخولك، تطلب من خدمتنا رمز تقدر تدخل فيه من جوالك، وتقول لها اسم جهازك؛ والرمز ينتهي لما تقفلها. الحساب يوزر وكلمة سر بس: بدون إيميل ولا رقم جوال ولا اسمك الحقيقي.

اللي تحفظه خدمة الأصدقاء، على سيرفرات Cloudflare في حسابنا هناك:

- اليوزر، وقيمتين تحقق مأخوذة من كلمة السر ومن رمز الاسترجاع. كلمة السر نفسها ما تطلع من جهازك، وما يقدر أحد يقراها، حتى حنا؛
- أصدقاؤك وطلبات الصداقة واللاعبين اللي حظرتهم؛
- أسماء الأجهزة اللي دخلت منها (مثل اسم الكمبيوتر) وآخر مرة استخدمت كل واحد، عشان تقدر تطلّع أي جهاز منها؛
- اختيارك للحالة (ظاهر أو مشغول أو مخفي).

اللي يمر فيها وأنت متصل: حالتك، واسم اللعبة اللي تلعبها لو خليته شغّال. ما يشوفها إلا أصحابك. والدعوة فيها اسم اللعبة ورمز لمرة وحدة، وتنمسح لما ينرد عليها أو بعد 5 دقايق. ولو اللعبة على شاشة واحد منكم أو لعبة Nintendo 64 أو GameCube أو Wii أو Switch (كلها تحت)، يتبادل الجهازين منها عنوانهم على الإنترنت ومفاتيح لمرة وحدة، والطريق مشفّر. الخدمة توصّلها وما تحفظها.

اللي ما يوصلها أبداً: ألعابك وملفات حفظك وصورك. وما تحفظ سجل باللي لعبته، ولا تخزّن عناوين الإنترنت. Cloudflare، لأنها الشركة اللي تشغّل السيرفرات، تشوف العنوان اللي يجي منه كل طلب. وحنا كأصحاب الحساب هناك نقدر تقنياً نشوف اليوزرات ومين صاحب مين، وما نستخدم هالشي إلا لتشغيل القائمة.

الضيف اللي يدخل على جهازك يطلع حسابه لما يتقفل Oasis Play، وكلمة سره ما تنحفظ عندك.

عشان توقفها: «حالتي وحسابي» ثم «أجهزتي وحسابي» ثم «احذف حسابي»، ويتحذف الحساب وقائمة أصحابه من الخدمة. اليوزر نفسه بس يبقى محجوز 30 يوم عشان ما ياخذه أحد ويتظاهر إنه أنت، وبعدها يروح هو بعد. وفي الإعدادات، صفحة الأونلاين، زر يوقف الميزة كلها على هالجهاز.

اللعب مع صاحبك له طريقتين:

- **كل واحد من جهازه** (باقي أجهزة نينتندو وسيجا وأتاري القديمة، و TurboGrafx-CD والأركيد)، بدعوة أو برمز: يمر من سيرفرات اللعب العامة حقت RetroArch. هي تشوف عنوان الإنترنت حق اللاعبين الاثنين، واللاعبين ما يشوفون عناوين بعض. أما ألعاب **PlayStation 1** و**PlayStation 2** و**Saturn** و**Dreamcast** و**MSX** و**Atari 7800** و**Game Boy** و**Game Boy Color** و**Game Gear** و**Nintendo 64** و**GameCube** و**Wii** و**Switch** و**3DS** و**DS** و**PSP** و**Xbox** الأصلي فبدعوة بس وما تمر من أي سيرفر: الجهازين يتصلون ببعض مباشرة ومشفّر مثل الطريقة اللي تحت، عشان كذا **كل جهاز يعرف عنوان الثاني على الإنترنت**. واللي يروح بينهم بيانات اللعبة بس: ضغطات اليد، واليوزر، ونسخة المحاكي، ورقم اللعبة وملف حفظها. ما أحد يشوف شاشة الثاني. وفي Switch و3DS وDS وPSP وXbox ما يروح أي ملف حفظ: كل واحد يلعب على حفظه. وفي Game Boy و Game Boy Color و Game Gear كل واحد يلعب على حفظه بعد، بس الحفظين يكونون في الجهازين وقت اللعب، لأن كل واحد منهم يشغّل جهازك وجهاز صاحبك مع بعض. وألعاب **PS Vita** تنلعب بهالطريقة في نفس البيت وعلى نفس الشبكة بس: اللعبة نفسها تكلم الجهاز الثاني داخل شبكة البيت، بدون تشفير وبدون ما تمر من الإنترنت، وOasis Play يرسل اليوزر ونسخة المحاكي بس. وفي ويندوز يسألك مرة وحدة تسمح لأجهزة شبكة بيتك توصل لـ Vita3K.
- **على شاشة واحد منكم** (أجهزة بلايستيشن ونينتندو وسيجا اللي تلعبها على التلفزيون): الجهاز اللي فيه اللعبة يرسل صورته وصوته لجهاز صاحبك، وترجع له ضغطات يد صاحبك. الجهازين يتصلون ببعض مباشرة ومشفّر، بدون أي شي من عندنا بالنص، عشان كذا **كل جهاز يعرف عنوان الثاني على الإنترنت**، وصاحبك يشوف **الشاشة كلها** مو اللعبة بس. معه يد تحكم بس: لا ماوس ولا كيبورد ولا ملفات. وتوقف أول ما تنقفل اللعبة. وعشان يلقون بعض، كل جهاز يسأل سيرفر عام من Cloudflare (stun.cloudflare.com) عن عنوانه على الإنترنت. لا تدعو إلا أحد تعرفه.

اللعب على شاشة واحد منكم يحتاج برنامجين مجانيين، Sunshine و Moonlight، ومعها في ويندوز تعريف صغير ليد التحكم اسمه ViGEmBus. تنزل مرة وحدة من صفحاتها في GitHub أول ما تستخدمها، وتشتغل وقت اللعب بهالطريقة بس. وألعاب Nintendo 64 اللي كل واحد يلعبها من جهازه تحتاج برنامج ثالث اسمه gopher64، وألعاب 3DS برنامج اسمه Azahar، وألعاب Dreamcast برنامج اسمه Flycast، وكل واحد ينزل مرة وحدة من صفحته في GitHub بنفس الطريقة، أول ما تلعب لعبة منها مع صاحبك. وألعاب PlayStation 2 تحتاج نسخة أحدث من RetroArch ومعها نواة LRPS2، تنزل مرة وحدة من صفحة Oasis Play في GitHub. وزر «احذف برامج الأونلاين» في الإعدادات ثم الأونلاين يشيل هالبرامج؛ أما تعريف يد التحكم فيبقى لين تشيله من قائمة التطبيقات في ويندوز، وفي لينكس تبقى قاعدة صغيرة ليد التحكم (/etc/udev/rules.d/60-oasis-uinput.rules). وزر «افحص الاتصال» في الإعدادات ثم الأونلاين يسأل نفس سيرفر Cloudflare وخدمة الأصدقاء حقتنا، وما يرسل شي عنك.

## أونلاين الألعاب نفسها (بس لو دخلته)

بعض الألعاب فيها أونلاين من قائمتها، ويمر من شبكات مجانية يشغّلها ناس غيرنا. ما ينرسل شي لين تدخله أنت، ووقتها الشبكة واللي تلعب معهم ممكن يشوفون عنوانك على الإنترنت، مثل أغلب ألعاب الأونلاين:

- **PlayStation 3**: من شبكة [RPCN](https://github.com/RipleyTom/rpcn). لما تسوي حساب أو تسجّل دخولك من الإعدادات، ينرسل لها اليوزر، وقيمة محسوبة من كلمة السر بدل كلمة السر نفسها، والإيميل لو الحساب جديد أو نسيت كلمة السر. الإيميل ما نحتفظ فيه، والدخول ينحفظ في ملف RPCS3 على جهازك.
- **Dreamcast**: من شبكة DCNet حقت محاكي Flycast، بدون حساب.
- **PSP**: من سيرفرات سوّاها محبين الألعاب، ويعرفها برنامج PPSSPP. طافي لين تختار اسم من الإعدادات. الاسم ينحفظ على جهازك وبدون كلمة سر، و PPSSPP يعطيه لسيرفر اللعبة لما تختار تلعب أونلاين، ويجيب قائمة السيرفرات من ppsspp.org. والسيرفر يعرض لك شروطه. وزر «وقّف أونلاين PSP» يشيل الاسم.

ولو الأونلاين مقفول على الأطفال في الإعدادات، ينقفل عليهم في Dreamcast و PSP بعد.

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
