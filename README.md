# فكهاني العبد

متجر فاكهة أونلاين بالعربي: موقع للعملاء، لوحة إدارة، و API لتطبيق الإدارة على الموبايل.

**الموقع:** https://alfkhany.runasp.net

## المميزات

- شراء بالوزن أو بالمبلغ، وتوصيل للبيت أو استلام من المحل
- الدفع عند الاستلام، أو تحويل على محفظة المحل / إنستاباي بصورة تحويل بيأكدها الأدمن
- كوبونات توصيل مجاني، عروض بمدة محددة، وخصم أول طلب
- حسابات عملاء، عناوين محفوظة مع خريطة، ودخول بحساب جوجل
- لوحة إدارة للطلبات والمنتجات والكوبونات والمستخدمين والإعدادات، مع إشعارات لحظية
- صفحة شكاوى وأسئلة، والرد عليها من لوحة الإدارة
- إيميلات تأكيد الطلب وتحديثاته من حساب SMTP بتحطه من الإعدادات
- الإعدادات كلها ورا باسورد خاص، والمفاتيح متخزنة مشفّرة
- مساعد ذكي بيرد من منتجات المتجر الفعلية

## التقنيات

ASP.NET Core 10 MVC، Entity Framework Core، SQL Server، Identity و JWT، SignalR، Firebase Cloud Messaging.

## التشغيل على جهازك

محتاج .NET 10 SDK و SQL Server محلي.

```powershell
dotnet run --launch-profile http
```

الموقع هيفتح على http://localhost:5201 وقاعدة البيانات `FruitStoreDev` هتتعمل لوحدها.

### إنشاء حسابات الإدارة

اعمل ملف `secrets/admins.json` (متشال من Git):

```json
[{ "userName": "admin", "displayName": "المدير", "email": "admin@example.com", "password": "..." }]
```

```powershell
dotnet run -- create-admins secrets/admins.json
```

### باسورد الإعدادات

أول مرة تفتح الإعدادات هيطلب منك تختاره. لو نسيته، اكتب الجديد في ملف وشغّل:

```powershell
dotnet run -- set-settings-password secrets/settings-password.txt
```

مفاتيح التشفير موجودة في `App_Data/keys` على السيرفر. لو اتمسحت لازم تدخل باسورد الإيميل ومفتاح المساعد من جديد.

## تطبيق الإدارة (أندرويد)

الكود في [alfkhany_admin/alfkhany_admin](alfkhany_admin/alfkhany_admin)، وخطوات البناء في الـ README بتاعه.

## تطبيق العملاء (أندرويد)

الكود في [alfkhany_store](alfkhany_store): تطبيق صغير بيعرض الموقع ومعاه اللعبة جوّاه علشان تشتغل من غير نت. `BUILD-APK.bat` بيبنيه، والأدمن بيرفعه من الإعدادات > التطبيق. مفتاح التوقيع بره المستودع.

## لعبة الفكهاني الشاطر

لعبة 3D في [wwwroot/game](wwwroot/game) (three.js، رخصة MIT). فيها لعبتين: «إدارة المحل» (أسبوع كامل: شرا وتسعير ورص وحساب، قواعدها في `shopsim.js` ونسختها على السيرفر `Services/ShopSim.cs`) و«الوردية السريعة». قواعد السريعة في `sim.js`، ونسختها على السيرفر `Services/GameSim.cs` بتعيد كل دور من الأول قبل ما تحسب السكور، فأي تعديل في واحدة لازم يتعمل في التانية.

## النشر

1. انسخ `appsettings.Production.example.json` باسم `appsettings.Production.json` واملأ القيم.
2. حط ملف `firebase-adminsdk.json` لو عايز إشعارات الموبايل.
3. حط باسورد النشر في `secrets/deploy-password.txt` أو المتغير `DEPLOY_PASSWORD`.
4. شغّل `deploy.ps1`.

الملفات دي كلها متشالة من Git. متضيفش أي مفتاح أو باسورد في الكود.

## توثيق الـ API

- [إعداد الـ API](docs/ADMIN_API_SETUP.md)
- [ربط تطبيق Flutter](docs/ADMIN_API_FLUTTER.md)

## الصور

صور الفاكهة من Wikimedia Commons برخصة CC0 أو ملكية عامة. صورة البرتقال من وزارة الزراعة الأمريكية (Ambersweet oranges).

---

تصميم وتطوير **dev.tree**
