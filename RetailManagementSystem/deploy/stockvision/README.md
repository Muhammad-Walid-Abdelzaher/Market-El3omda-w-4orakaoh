# رفع StockVision على Azure for Students

الهدف: StockVision API يشتغل على رابط زي `https://<APP>.azurewebsites.net`، والـ MVC (على MonsterASP) يكلمه عليه.

**الخدمة:** Azure App Service، نظام Linux، Python 3.12، خطة **B1** (1 core و 1.75 GB رام، حوالي 13$ في الشهر من رصيد الـ 100$).

ليه App Service وليه B1:
- مش محتاجين Docker، Azure بيثبت الـ requirements بنفسه.
- مش هنغير أي ملف في مشروع StockVision.
- خطة F1 المجانية فيها 60 دقيقة CPU في اليوم بس، ودي مش هتكفي YOLO.
- B1 بيفضل شغال طول الوقت، فمفيش بطء "أول طلب بعد النوم".

---

## 1. الحساب (إنت بتعمله بنفسك)

1. ادخل على https://azure.microsoft.com/free/students وسجّل بإيميل الجامعة. مش محتاج فيزا.
2. بعد التفعيل، ادخل على https://portal.azure.com وتأكد إن عندك subscription اسمه **Azure for Students**.

## 2. تثبيت Azure CLI (مرة واحدة)

```powershell
winget install -e --id Microsoft.AzureCLI
```

اقفل الـ terminal وافتحه تاني، وبعدين سجّل دخول:

```powershell
az login
```

## 3. تجهيز ملف الرفع

من فولدر مشروع الـ MVC:

```powershell
powershell -ExecutionPolicy Bypass -File deploy\stockvision\package.ps1
```

السكريبت ده بيعمل `deploy\out\stockvision.zip`، وفيه:
- الكود (`app`).
- أوزان YOLO (`models\best.pt`).
- `requirements.txt` متعدّل عشان يثبت نسخة PyTorch الخفيفة بتاعة الـ CPU.

مش بيحط فيه الـ `.venv` ولا الداتابيز المحلية ولا ملف `.env`. وكل ده **نسخة**، المشروع الأصلي مش بيتلمس.

## 4. إنشاء السيرفر

غيّر `<APP>` لاسم فريد بحروف إنجليزي صغيرة، مثلاً `el3omda-stockvision-42`. لو الـ region اللي تحت مرفوض، Azure for Students بيقول الـ regions المسموحة، اختار واحدة منهم.

```powershell
az group create -n el3omda-rg -l westeurope
```

```powershell
az appservice plan create -g el3omda-rg -n el3omda-plan --is-linux --sku B1
```

```powershell
az webapp create -g el3omda-rg -p el3omda-plan -n <APP> --runtime "PYTHON:3.12"
```

## 5. الإعدادات

```powershell
az webapp config appsettings set -g el3omda-rg -n <APP> --settings SCM_DO_BUILD_DURING_DEPLOYMENT=true DATABASE_URL=sqlite:////tmp/stockvision.db DEBUG=false YOLO_MODEL_PATH=models/best.pt
```

```powershell
az webapp config set -g el3omda-rg -n <APP> --always-on true --startup-file "python -m uvicorn app.main:app --host 0.0.0.0 --port 8000"
```

ليه الداتابيز في `/tmp`: StockVision بيشغّل SQLite بوضع WAL، والوضع ده مش بيشتغل صح على الـ storage المشترك بتاع Azure (`/home`). `/tmp` على الهارد المحلي للسيرفر، بس بيتمسح لما السيرفر يرستارت. ده مش هيأثر على المنتجات والفروع، لأن الـ MVC بيعمل لهم sync تاني لوحده. اللي هيضيع هو سجل التحليلات القديم بس.

## 6. الرفع

```powershell
az webapp deploy -g el3omda-rg -n <APP> --src-path deploy\out\stockvision.zip --type zip --timeout 1800000
```

أول رفع بياخد وقت، ممكن 10 دقايق أو أكتر، لأن Azure بيثبت PyTorch و ultralytics.

## 7. التأكد

افتح في المتصفح:
- `https://<APP>.azurewebsites.net/health`: لازم يرد `{"status":"healthy"}`.
- `https://<APP>.azurewebsites.net/docs`: صفحة الـ API.

لو حاجة فشلت، شوف اللوجات:

```powershell
az webapp log tail -g el3omda-rg -n <APP>
```

## 8. الربط مع الـ MVC (بعد ما نرفعه على MonsterASP)

في إعدادات الـ MVC على السيرفر:

```json
"StockVision": { "BaseUrl": "https://<APP>.azurewebsites.net/" }
```

## 9. الأمان (بعد ما الربط يشتغل)

الـ API مفتوح لأي حد يعرف الرابط. من غير ما نغير كود، نقفله بحيث يقبل الطلبات من IP سيرفر MonsterASP بس:

```powershell
az webapp config access-restriction add -g el3omda-rg -n <APP> --rule-name mvc --action Allow --ip-address <MONSTERASP_OUTBOUND_IP>/32 --priority 100
```

## الرصيد

- B1 بياكل حوالي 13$ في الشهر، يعني الـ 100$ تكفي حوالي 7 شهور.
- لو عايز توقفه مؤقتاً:

```powershell
az webapp stop -g el3omda-rg -n <APP>
```

خلي بالك إن الـ App Service Plan نفسه بيتحاسب حتى لو الموقع واقف.

- لو عايز تمسح كل حاجة:

```powershell
az group delete -n el3omda-rg
```
