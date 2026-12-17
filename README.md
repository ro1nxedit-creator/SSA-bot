# SSA Bot — Multi Account Silkroad Online Bot

نسخة متعددة الحسابات من [OasisBot](https://github.com/Silkroad-Developer-Community/OasisBot) (المبني على RSBot)،
في **برنامج واحد** بواجهة شبيهة بالمتصفح: تابات فوق لكل حساب، وسايد بار على اليمين للتحكم في البوت.

A multi-account shell for OasisBot: **one window, one executable**, browser-like tabs (one tab per
account) and a right hand sidebar with the bot controls of the selected account.

---

## ⬇️ التحميل / Download

من صفحة [Releases](https://github.com/ro1nxedit-creator/SSA-bot/releases):

| الملف | الحجم | محتاج إيه؟ |
| --- | --- | --- |
| `SSABot.exe` | **~30 ميجا** | .NET 8 **Desktop Runtime (x86)** — [تحميل](https://dotnet.microsoft.com/download/dotnet/8.0) |
| `SSABot-selfcontained.exe` | ~80 ميجا | مفيش، كل حاجة جوّه الملف |
| `SSABot-portable.zip` | ~200 ميجا | نسخة البورتابل الكلاسيكية (exe + Data + User) |

* لو عندك .NET 8 مسطّب (أو Visual Studio 2022) خد `SSABot.exe` الصغير.
* لو مش متأكد أو بيطلعلك رسالة إن الـ runtime ناقص، خد `SSABot-selfcontained.exe`.
* في الحالتين: ملف واحد بس، شغّله من فولدر ليه صلاحية كتابة (مش `Program Files`).
  أول تشغيل بيفكّ بيانات البوت في `%LOCALAPPDATA%\SSABot\payload\<version>\`
  والإعدادات واللوجات في فولدر `User` جنب الـ exe.
* أو من **Actions** → آخر تشغيل ناجح لـ *Build single exe* → artifact `SSABot-single-exe`.

> الـ exe بيتم بناؤه واختباره تلقائياً على ويندوز (تشغيل المدير + تشغيل worker + فتح الـ pipe).

## المميزات / Features

| | |
|---|---|
| 🗂️ **تابات لكل حساب** | كل تاب = حساب مستقل (بروفايل مستقل، كيرنل مستقل، اتصال مستقل). |
| 🎛️ **سايد بار تحكم** | الاتصال، تشغيل/إيقاف البوت، تغيير البوت بيس، أوامر حرة، فتح نافذة البوت. |
| 📊 **لوحة حالة لكل حساب** | الاسم، الليفل، الخبرة، الجولد، HP/MP، الإحداثيات، حالة البوت، لايف لوج. |
| 🚀 **بدء تلقائي** | تشغيل الحسابات مع البرنامج + تسجيل دخول تلقائي اختياري. |
| 📦 **ملف exe واحد** | البرنامج + كل البيانات (Plugins / Botbases / Languages / Scripts / Python) داخل exe واحد. |
| 🔒 **عزل الحسابات** | كل حساب في عملية (Process) منفصلة، فمحاولة كراش في حساب لا تُسقط الباقي. |

---

## كيف يعمل / How it works

```
SSABot.exe                     (single executable)
├── Manager window  ──►  Tabs  ──►  per account sidebar (IPC over named pipes)
│      │
│      ├── worker process 1  ──  profile: Account_1  ──  character A
│      ├── worker process 2  ──  profile: Account_2  ──  character B
│      └── worker process N  ──  profile: Account_N  ──  character N
```

* The manager process only draws the UI. It never boots the bot kernel.
* Every tab spawns **the same exe** again with `--worker --slot <id> --profile <profile>`; the worker
  boots the full OasisBot kernel (plugins, botbases, game data) **without a visible window**.
* The worker answers commands and status requests over a named pipe
  (`SSABot.Slot.<id>`), which is how the sidebar controls exactly one account.
* Because every account has its own process, ports, logs and configs, nothing is shared between
  accounts except the read only data folder.

---

## التشغيل / Usage

1. شغّل `SSABot.exe`.
2. اضغط **+ New account** → اكتب اسم التاب، واختر/اكتب اسم **Profile**، وفعّل الخيارات اللي تحبها.
3. اضغط **Client settings…** وحدد فولدر Silkroad (اللي فيه `sro_client.exe` و `media.pk2`) ونوع العميل.
4. اضغط **Start selected** (أو Start all) → العملية تبدأ في الخلفية، والتاب يبقى أخضر.
5. من السايد بار:
   * **Start clientless** أو **Start with client** للدخول.
   * **Start bot / Stop bot** لتشغيل/إيقاف البوت.
   * **Apply botbase** لتغيير البوت بيس.
   * **Send command** لأي أمر (مثال: `start`, `stop`, `status`, `chat,say,hello`).
   * **Open bot window** لو عايز تشوف واجهة البوت الكاملة للحساب ده.
6. الدخول التلقائي: افتح **Open bot window** مرة واحدة → تاب **General** → فعّل **Auto login**
   وأضف بيانات الحساب (بتتخزن في البروفايل بتاع التاب). بعدها فعّل خيار
   *Log in automatically after boot* في إعدادات الحساب.

> كل تاب لازم يكون له **Profile مستقل**. البرنامج يقترح اسم بروفايل جديد تلقائياً عند إنشاء تاب،
> ولو حاولت تشغّل تابين بنفس البروفايل هيظهر تحذير.

---

## البناء / Building

### الطريقة الأسهل: GitHub Actions

الـ workflow `.github/workflows/build-exe.yml` يبني الملف النهائي على ويندوز تلقائياً:

1. ارفع الكود (Push).
2. افتح تبويب **Actions** → **Build single exe** → **Run workflow**.
3. نزّل الـ artifact **SSABot-single-exe** من نتيجة التشغيل.

### محلياً على ويندوز

المتطلبات: .NET 8 SDK + Visual Studio 2022 (MSBuild + C++ workload).

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build-onefile.ps1
```

الناتج:

```
dist\SSABot.exe            <- الملف الواحد (بوت + مدير + كل البيانات)
dist\SSABot-portable.zip   <- نسخة بورتابل (فولدر) لو حبيت
```

تفاصيل الفكرة:

* `scripts/build-onefile.ps1` يبني الحل كامل (`Build\`)، يجهّز Python runtime، يجمع `Build\Data` +
  `Client.Library.dll` + `XigncodeHost.exe` في `dist\payload.zip`،
  وبعدها يعمل `dotnet publish` بـ `PublishSingleFile` + `SelfContained` + `win-x86`
  مع تمرير `-p:SSABotPayload=...` حتى يتم تضمين الـ payload كـ EmbeddedResource.
* عند أول تشغيل، `BundledPayload` يفك الـ payload في
  `%LOCALAPPDATA%\SSABot\payload\<version>\` ويحوّل مسارات البيانات عليها
  (`Kernel.DataPath` / `Kernel.NativePath`).
* مجلد `User\` (الإعدادات واللوجات) بيتعمل **جنب الـ exe**، فخلي الـ exe في فولدر قابل للكتابة
  (مثلاً `D:\SSABot\`) وليس داخل `Program Files`.

### تشغيل من السورس (بدون ملف واحد)

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\build.ps1 -Configuration Release -DoNotStart
.\Build\SSABot.exe
```

---

## هيكل المشروع / Project layout

| المسار | الوصف |
| --- | --- |
| `Application/OasisBot/MultiAccount/MultiAccountForm.cs` | نافذة المدير: التابات + المحتوى + السايد بار. |
| `Application/OasisBot/MultiAccount/AccountTabStrip.cs` | شريط التابات (رسم مخصص، زر إغلاق، نقطة حالة). |
| `Application/OasisBot/MultiAccount/SlotSidebar.cs` | السايد بار بأدوات البوت للحساب المحدد. |
| `Application/OasisBot/MultiAccount/SlotDashboard.cs` | لوحة الحالة واللوج لكل تاب. |
| `Application/OasisBot/MultiAccount/WorkerHost.cs` | الجزء اللي بيشتغل في الـ worker: بوت الكيرنل + استقبال الأوامر. |
| `Application/OasisBot/MultiAccount/WorkerPipeServer.cs` | سيرفر الـ named pipe (JSON per line). |
| `Application/OasisBot/MultiAccount/SlotRuntime.cs` | إدارة عملية الحساب + الاتصال. |
| `Application/OasisBot/MultiAccount/BundledPayload.cs` | فك الـ payload المدمج (وضع الملف الواحد). |
| `scripts/build-onefile.ps1` | بناء exe واحد. |

---

## قيود / Limitations

* **Windows + x86 فقط** (البوت بيتفاعل مع `sro_client.exe` 32-bit).
* كل حساب = عملية منفصلة، فكل حساب بيحمّل بيانات اللعبة في الذاكرة (تقريباً 300–700 MB للحساب).
  الأجهزة الضعيفة: ابدأ بحسابين أو ثلاثة.
* واجهة البوت الأصلية (Plugins/Botbases) تفضل كما هي؛ تقدر تفتحها من **Open bot window**.
  التابات والسايد بار هما الغلاف الجديد بتاعنا.
* خاصية **Xigncode** والـ clientless على بعض السيرفرات بتعتمد على إعدادات العميل من الأصل.
* لو استخدمت **Python plugins** (تاب Python) وظهرت مشكلة تحميل في نسخة الملف الواحد، استخدم
  `dist\SSABot-portable.zip` (نفس البرنامج، بس الملفات جنب الـ exe بدل ما تكون مدمجة).

---

## الترخيص والنسبة / License & attribution

هذا المشروع مبني على:

* [OasisBot](https://github.com/Silkroad-Developer-Community/OasisBot) — Silkroad Developer Community
* [RSBot](https://github.com/Silkroad-Developer-Community/RSBot) — RSBot Team
* [SDUI](https://github.com/Silkroad-Developer-Community/SDUI) — واجهة المستخدم

الكود تحت رخصة **GNU AGPL-3.0** (انظر `LICENSE`)، وأي توزيع للـ exe لازم يكون معاه الكود المصدري
أو رابط ليه، بنفس الرخصة. الاستخدام على مسؤوليتك ويتعارض غالباً مع قواعد تشغيل سيرفرات Silkroad.
