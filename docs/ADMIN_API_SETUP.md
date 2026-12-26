# Admin API — خطوات التركيب والتشغيل (للـ backend)

الـ API ده نسخة JSON من جزء الـ Admin في الموقع، علشان تطبيق Flutter يستخدمه.
**الموقع (MVC) شغال زي ما هو** — مفيش Controller/View/Model/Repository اتعدّل.

## إيه اللي اتضاف وإيه اللي اتعدّل

**ملفات جديدة (كلها جوه فولدر `Api/`):**

| الملف | وظيفته |
|---|---|
| `Api/Controllers/Admin*Controller.cs` (7) | Auth, Dashboard, Products, Orders, Users, Coupons, Settings |
| `Api/Controllers/ApiControllerBase.cs` | Base class: JWT + دور Admin + فحص الصور |
| `Api/Dtos/*.cs` | شكل الـ JSON (طلبات وردود) |
| `Api/Services/JwtTokenService.cs`, `JwtOptions.cs` | إصدار التوكن |
| `Api/ApiMapper.cs`, `Api/ApiHelpers.cs` | تحويل Entities → DTOs، روابط الصور، تواريخ UTC |

**ملفات موجودة اتعدّلت (تعديل بسيط):**

1. `FruitStore.csproj` — إضافة باكيدجين: `Microsoft.AspNetCore.Authentication.JwtBearer` و `Swashbuckle.AspNetCore`.
2. `Program.cs` — 4 أماكن (شوف `Program.cs.patch`):
   - JWT Bearer بجانب الكوكيز (الكوكيز لسه الأساس للموقع).
   - Swagger.
   - أي خطأ تحت `/api/*` يرجع JSON، مش صفحة HTML (الموقع لسه بيستخدم صفحات الأخطاء القديمة).
   - تشغيل Swagger UI في Development فقط (أو لو `Swagger:Enabled=true`).

**مش محتاج منك migration** — مفيش تغيير في الـ database.

## خطوات التركيب

1. انسخ فولدر `Api/` و `docs/` جوه فولدر المشروع (جنب `FruitStore.csproj`).
2. استبدل `Program.cs` و `FruitStore.csproj` (أو طبّق `Program.cs.patch` لو عدّلت فيهم حاجة).
3. `dotnet restore` ثم `dotnet build`.
4. اعمل مفتاح JWT (32 حرف على الأقل، عشوائي):
   ```powershell
   # PowerShell
   [Convert]::ToBase64String((1..48 | % { Get-Random -Max 256 }))
   ```
   - **على جهازك (Development):**
     ```
     dotnet user-secrets init
     dotnet user-secrets set "Jwt:Key" "<المفتاح>"
     ```
   - **على السيرفر (runasp.net):** حط `Jwt` في `appsettings.Production.json` (متجاهل في `.gitignore` فمش هيترفع على GitHub):
     ```json
     { "Jwt": { "Key": "<المفتاح>", "Issuer": "FruitStore", "Audience": "FruitStoreAdminApp", "ExpiryMinutes": 720 },
       "Swagger": { "Enabled": true } }
     ```
     `Swagger.Enabled` خليه `true` وقت ما التيم يجرّب، وبعدين `false`.
   - لو `Jwt:Key` مش موجود: الموقع يشتغل عادي، والـ API بس بيرجع 503 عند الـ login.

## التجربة

1. شغّل المشروع (profile `https`) وافتح `https://localhost:7250/swagger`.
2. `POST /api/admin/auth/login` بحساب الأدمن → انسخ `token`.
3. اضغط **Authorize** والصق التوكن → جرّب أي endpoint.
4. من Postman: Import → `https://<site>/swagger/v1/swagger.json` يجيبلك كل الـ endpoints.

curl سريع:
```bash
curl -X POST https://localhost:7250/api/admin/auth/login -k \
  -H "Content-Type: application/json" \
  -d '{"email":"<admin email>","password":"<password>"}'
curl https://localhost:7250/api/admin/dashboard -k -H "Authorization: Bearer <token>"
```

## اللي اتأكدت منه واللي لأ

- ✅ كود `Api/` اتعمله compile-check (0 errors / 0 warnings) على .NET 10 مقابل stubs للباكيدجات الناقصة (EF Core / JwtBearer).
- ✅ `Program.cs` مفيهوش syntax errors.
- ⚠️ **ماقدرتش أعمل build كامل ولا أشغّل الـ API**: البيئة عندي مفيهاش NuGet ولا اتصال بالـ database. فأول حاجة تعملها `dotnet build` عندك، ولو طلع أي error ابعتهولي وأصلحه.
- ⚠️ الـ endpoints ماتجرّبتش على بيانات حقيقية — جرّبها من Swagger الأول.

## اختلافات مقصودة عن الـ MVC admin

- **فلتر حالة الأوردر** بيتطبق في الـ database قبل الـ paging (في الـ MVC بيتطبق بعد الـ paging، فالصفحات بتبان ناقصة).
- **الـ Dashboard** محسوب بـ SQL (الـ MVC بيحمّل كل الأوردرات وكل اليوزرز في الذاكرة).
- **حذف المنتج** soft delete زي الموقع بالظبط (`IsActive = false`). وفيه `PUT /products/{id}/active` للإخفاء/الإظهار السريع.
- **فاليديشن إضافي:** سعر العرض أقل من السعر الأصلي، وتاريخ نهاية العرض بعد البداية، والصور (jpg/jpeg/png/webp، لحد 5MB، لحد 10 في الطلب) بتتفحص قبل ما أي حاجة تتكتب.
- **كود خصم مكرر** → `409` بدل 500.
- الأدمن **مايقدرش يحظر حسابه** من الـ API.
- **التوكن بيبطل** لو الأدمن اتحظر، أو اتشال منه دور Admin، أو غيّر الباسورد. بعد تغيير الباسورد الـ API بيرجّع توكن جديد.
- من الـ Account اخدت بس: login / me / change-password. باقي حاجات الـ Account خاصة بالعملاء.

## ⚠️ تنبيهات أمان (مهم)

1. القيم السرية كلها في `appsettings.Production.json` و`firebase-adminsdk.json`، والاتنين متشالين من Git. النموذج في `appsettings.Production.example.json`.
2. مفيش أدمن افتراضي في الكود. حسابات الإدارة بتتعمل بـ `create-admins` (شوف README).
3. الـ API على نفس الدومين: الـ rate limit الموجود بيشمل الـ login (10 محاولات / 5 دقايق للـ IP).

## تحسينات ممكن تيجي بعدين

- Refresh tokens (محتاج جدول جديد + migration). حالياً التوكن 12 ساعة وبعدها login تاني.
- Push notifications للأوردرات الجديدة (FCM) — طبيعي جداً لتطبيق أدمن.
- CORS لو هتعملوا Flutter Web.
- لو عايز تجرّب على Android emulator من غير HTTPS: `UseHttpsRedirection()` بيحوّل `http://10.0.2.2:5201` لـ https وده بيفشل. جرّب على رابط الموقع الحقيقي (HTTPS) أو قولي أظبطهالك في Development بس.
