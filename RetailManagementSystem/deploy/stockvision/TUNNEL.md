# تشغيل StockVision من جهازك على النت (ngrok)

الفكرة: StockVision بيفضل شغال على جهازك، وngrok بيديله رابط ثابت على النت، زي `https://xxxx.ngrok-free.app`. الـ MVC اللي على MonsterASP بيكلم الرابط ده.

## مرة واحدة بس (الإعداد)

### 1. اعمل حساب ngrok
- ادخل على https://dashboard.ngrok.com/signup وسجّل مجاناً، بإيميل أو بحساب Google/GitHub. مش محتاج فيزا.

### 2. ثبّت ngrok

```powershell
winget install ngrok.ngrok
```

اقفل الـ terminal وافتحه تاني بعد التثبيت.

### 3. اربط ngrok بحسابك
- من الـ dashboard ادخل على **Your Authtoken**، وانسخ الـ token.
- شغّل الأمر ده، وحط الـ token مكان `<TOKEN>`. ده سر، ما تبعتهوش لحد:

```powershell
ngrok config add-authtoken <TOKEN>
```

### 4. خد الرابط الثابت بتاعك
- من الـ dashboard ادخل على **Domains**. هتلاقي رابط مجاني اتعملك، زي `something-random.ngrok-free.app`. انسخه.
- الرابط ده **ثابت**، مش بيتغير كل مرة. وهو اللي هنحطه في إعدادات الـ MVC.

## كل مرة عايز StockVision يشتغل أونلاين

من فولدر مشروع الـ MVC، وحط رابطك مكان `<DOMAIN>`:

```powershell
powershell -ExecutionPolicy Bypass -File deploy\stockvision\start-local.ps1 -Domain <DOMAIN>
```

السكريبت بيعمل كده:
1. بيفتح نافذة اسمها **StockVision API** ويشغّل StockVision فيها.
2. بيستنى لحد ما StockVision يرد.
3. بيشغّل ngrok على رابطك.

**للتأكد:** افتح `https://<DOMAIN>/health` في المتصفح.
- أول مرة هتظهرلك صفحة تحذير من ngrok، اضغط **Visit Site**.
- المفروض بعدها تشوف `{"status":"healthy"}`.

**للإيقاف:** اقفل النافذتين.

## الربط مع الـ MVC (لما نرفعه على MonsterASP)

```json
"StockVision": { "BaseUrl": "https://<DOMAIN>/" }
```

## حاجات لازم تعرفها

- جهازك والنت لازم يكونوا شغالين، والنافذتين مفتوحين. لو مقفولين، تحليل الصور بس هو اللي بيقف، وباقي البرنامج شغال.
- **صفحة التحذير بتاعة ngrok:** الخطة المجانية بتظهر صفحة تحذير لأي حد بيفتح الرابط من متصفح.
  - الـ MVC وهو بيكلم StockVision **مش بيتأثر**، لأنه مش متصفح.
  - **الصور المتحللة** اللي بتظهر في صفحات Shelf Vision **ممكن تتأثر**، لأن المتصفح بيجيبها من رابط ngrok مباشرة. الحل محتاج تعديل صغير في الـ MVC (تفاصيله في الرسالة).
