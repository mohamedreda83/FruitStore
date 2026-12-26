# FruitStore Admin API — دليل فريق Flutter

Base URL: `https://<site>/api/admin` (Swagger: `https://<site>/swagger`).
كل الـ JSON بـ **camelCase**. الأدمن بس هو اللي يقدر يستخدم الـ API.

## 1) الأساسيات

| | |
|---|---|
| Auth | `Authorization: Bearer <token>` على كل endpoint ماعدا `login` |
| عمر التوكن | 12 ساعة (`expiresAtUtc`). لو جاتلك `401` → ارجع لشاشة الـ login |
| Enums | بتتبعت وبتيجي **Strings** (`"Pending"`، `"Delivery"`) |
| التواريخ | ISO-8601 **UTC** بـ `Z`. ابعت `dt.toUtc().toIso8601String()` |
| الصور | `url` في الرد رابط كامل جاهز لـ `Image.network` |
| الأرقام العشرية | ابعتها بنقطة (`12.5`) |
| المخزون والكميات | `stockQuantity` وكمية كل منتج في الطلب أرقام عشرية، بدقة تصل إلى 3 منازل (`1.250`) |
| Paging | `?page=1&pageSize=20` (أقصى pageSize = 100) والرد `{items, page, pageSize, totalCount, totalPages}` |

**الأخطاء** (`application/problem+json`):
```json
{ "title": "كود الخصم موجود بالفعل.", "status": 409 }
```
أخطاء الفاليديشن (`400`):
```json
{ "title": "One or more validation errors occurred.", "status": 400,
  "errors": { "Price": ["السعر يجب أن يكون أكبر من صفر"], "Name": ["اسم المنتج مطلوب"] } }
```

| Status | المعنى |
|---|---|
| 400 | بيانات غلط (شوف `errors`) |
| 401 | مفيش توكن / منتهي / الحساب اتحظر → login تاني (**الـ body فاضي**) |
| 403 | الحساب مش أدمن (**الـ body فاضي** لو من التوكن) |
| 404 | مش موجود |
| 409 | كود خصم مكرر |
| 423 | الحساب محظور مؤقتاً (محاولات كتير غلط) |
| 429 | طلبات كتير — استنى شوية (الـ login: 10 محاولات / 5 دقايق) |
| 503 | السيرفر مش متظبط (`Jwt:Key`) |

## 2) الـ Endpoints

### Auth
| Method | Path | Body | الرد |
|---|---|---|---|
| POST | `/auth/login` | `{email, password}` | `{token, tokenType, expiresAtUtc, user}` |
| GET | `/auth/me` | — | `{id,email,firstName,lastName,fullName,phoneNumber}` |
| POST | `/auth/change-password` | `{currentPassword,newPassword,confirmNewPassword}` | نفس رد الـ login (**توكن جديد**، القديم بيبطل) |

### Dashboard
| GET | `/dashboard` | — | إحصائيات + `ordersByStatus` + آخر 5 أوردرات + منتجات قربت تخلص |

### Products
| Method | Path | ملاحظات |
|---|---|---|
| GET | `/products?search=&category=&page=&pageSize=` | كل المنتجات (حتى المخفية) |
| GET | `/products/categories` | قائمة التصنيفات |
| GET | `/products/{id}` | |
| POST | `/products` | **multipart/form-data** (شوف تحت) |
| PUT | `/products/{id}` | **multipart/form-data**، نفس حقول الإنشاء + حقول الصور |
| PUT | `/products/{id}/active` | JSON: `{"isActive": false}` |
| DELETE | `/products/{id}` | بيخفي المنتج (soft delete)، `204` |

حقول الـ multipart: `Name`*, `Description`, `Price`*, `StockQuantity`*, `Unit`, `Category`, `IsActive`, `OfferPrice`, `OfferStartDate`, `OfferEndDate`, `NewImages` (ملف، كرر المفتاح لكل صورة).
عند التعديل كمان: `ImagesToDelete` (كرر المفتاح لكل id)، و`PrimaryImageId`.
الصور: jpg/jpeg/png/webp، لحد 5MB للصورة، 10 صور في الطلب. أول صورة بتبقى الأساسية.
`OfferPrice` لازم يكون أقل من `Price`، و`OfferEndDate` بعد `OfferStartDate`.

### Orders
| Method | Path | ملاحظات |
|---|---|---|
| GET | `/orders?status=Pending&page=&pageSize=` | `status` اختياري |
| GET | `/orders/statuses` | `["Pending","Preparing","OutForDelivery","ReadyForPickup","Completed","Cancelled"]` |
| GET | `/orders/{id}` | تفاصيل الأوردر + العميل + العنوان (للـ Delivery فقط) + المنتجات |
| PUT | `/orders/{id}/status` | `{"status":"Preparing"}` والرد تفاصيل الأوردر. `409` لو الدفع بالتحويل ولسه ما اتأكدش |
| GET | `/orders?paymentReview=true` | التحويلات اللي محتاجة مراجعة |
| GET | `/orders/{id}/payment-proof` | صورة التحويل (محتاجة هيدر الـ Authorization) |
| POST | `/orders/{id}/payment` | `{decision, reason?}`. القيم: `Confirm`, `Reject`, `Cash`, `Refunded`. `409` لو الحالة متسمحش |

الطلب فيه `payment`: `method` (`Cash`/`Wallet`), `status` (`None`, `AwaitingTransfer`, `AwaitingReview`, `Confirmed`, `Rejected`, `Refunded`), `sender`, `hasProof`, `rejectReason`, `refundDue`. وفي القائمة: `paymentMethod` و `paymentStatus`.

### Users
| GET | `/users?search=&page=&pageSize=` | `{id,fullName,email,phoneNumber,roles,isLocked,createdAt,...}` |
| POST | `/users/{id}/toggle-lock` | حظر / فك حظر (مش على حسابك) |

### Coupons
| GET | `/coupons` | |
| GET | `/coupons/{id}` | |
| POST | `/coupons` | `{code, description, discountPercent(1-100), maxUsageCount, expirationDate, isActive}` |
| PUT | `/coupons/{id}` | نفس الـ body |
| DELETE | `/coupons/{id}` | `204` |

### Support
| GET | `/support?status=New\|Replied\|Closed&page=1` | الشكاوى والأسئلة، الجديد الأول |
| GET | `/support/{id}` | |
| POST | `/support/{id}/reply` | `{reply}`، بيبعت إيميل للعميل لو متاح |
| POST | `/support/{id}/close` | |

### Game
| GET | `/game` | `settings, waiting[] (أسابيع مستنية الإعلان), current {week, name, top[], mode}, other (ترتيب اللعبة التانية), players, rounds, winners[], rules[]` |
| PUT | `/game/settings` | `open, publicPlay, friendsPlay, showBoard, rewards, closedMessage, prize1..3 (0 = مفيش، -1 = كل الأوردرات), rewardDays, quickPlay, shopPlay, prizeMode (اللعبة اللي عليها الجوايز؛ لو حد لعب الأسبوع ده بيبدأ من السبت الجاي)` |
| POST | `/game/announce` | `{week}`، 409 لو الأسبوع ما خلصش أو اتعلن قبل كده |
| POST | `/game/exclude` | `{week, userId}` يشيل لاعب من ترتيب الأسبوع |
| GET | `/game/players?search=` | |
| PUT | `/game/access` | `{userId, allowed: true/false/null}` |

### Settings
كل اللي تحت `/settings` محتاج باسورد الإعدادات: `POST /settings/unlock {password}` بيرجّع `token`، ابعته في الهيدر `X-Settings-Token`. صالح 15 دقيقة، وكل رد فيه توكن متجدد في نفس الهيدر. من غيره الرد 403 ومعاه `code: settings_locked`.

| POST | `/settings/password` | `current, new, confirm`. بيغيّر باسورد الإعدادات، والرد فيه `token` جديد لأن القديم بيتلغي |
| GET / PUT | `/settings/payment` | `enabled, number, holder, instaPay`. الرقم اللي العملاء بيحوّلوا عليه |
| GET / PUT | `/settings/email` | `enabled, host, port(587/465/2525), user, password?, senderName, notifyEmail?`. الباسورد مش بيرجع أبداً |
| POST | `/settings/email/test` | رسالة تجربة |
| GET / PUT | `/settings/ai` | `modelName, apiKey?`. المفتاح مش بيرجع أبداً |
| POST | `/settings/ai/test` | |
| GET | `/settings` | |
| PUT | `/settings` | **multipart**: `SiteName*, Slogan, ShippingFee, WelcomeDiscountEnabled, WelcomeDiscountPercent(1-100), ContactEmail, ContactPhone, Address, GoogleVerification, LogoFile` |

### إضافات الإصدار 2

| Method | Path | الوظيفة |
|---|---|---|
| POST | `/auth/refresh` | يبدّل توكن شغّال بتوكن جديد (التوكن مدته 30 يوم وبيقف فوراً لو الباسورد أو الدور اتغيّر أو الحساب اتحظر) |
| GET | `/orders?search=` | رقم الطلب أو جزء من اسم العميل أو موبايله |
| GET | `/products?filter=low` أو `hidden` | قرب يخلص / مخفي |
| PUT | `/users/{id}` | `firstName, lastName, email, phoneNumber` |
| GET | `/notifications?count=50` | `{ unreadCount, items: [{ id, type, title, message, orderId, createdAt, isRead }] }` |
| POST | `/notifications/{id}/read` و `/notifications/read-all` | تعليم كمقروء |

- تفاصيل الطلب فيها `latitude`, `longitude`, `whatsAppUrl` (رسالة "طلبك جاهز" مكتوبة).
- الإعدادات فيها `freeDeliveryEnabled/Start/End` و `RemoveLogo`.
- الكوبون بيلغي رسوم التوصيل بس. `discountPercent` مش مستخدم.
- سعر العرض لازم معاه بداية ونهاية.

## 3) أمثلة ردود

**Product**
```json
{ "id": 3, "name": "Strawberries", "description": "...", "price": 4.99, "stockQuantity": 150,
  "unit": "punnet", "category": "Berries", "isActive": true,
  "offerPrice": 3.99, "offerStartDate": "2026-10-18T00:00:00Z", "offerEndDate": "2026-10-26T00:00:00Z",
  "hasActiveOffer": true, "effectivePrice": 3.99,
  "primaryImageUrl": "https://<site>/images/products/abc.jpg",
  "images": [ { "id": 7, "path": "/images/products/abc.jpg", "url": "https://<site>/images/products/abc.jpg", "isPrimary": true, "sortOrder": 0 } ],
  "createdAt": "2026-10-01T10:00:00Z", "updatedAt": null }
```

**Order (list item)**
```json
{ "id": 42, "status": "Pending", "deliveryType": "Delivery", "customerName": "Ahmed",
  "phone": "01000000000", "total": 125.5, "itemsCount": 3, "createdAt": "2026-10-19T09:30:00Z" }
```

**Dashboard**
```json
{ "totalProducts": 12, "activeProducts": 11, "totalOrders": 80, "pendingOrders": 5, "totalUsers": 33,
  "totalRevenue": 10450.0,
  "ordersByStatus": { "Pending": 5, "Preparing": 2, "OutForDelivery": 1, "ReadyForPickup": 0, "Completed": 70, "Cancelled": 2 },
  "recentOrders": [ ... ], "lowStockProducts": [ ... ] }
```

## 4) كود Dart مبدئي (Dio)

```dart
import 'package:dio/dio.dart';

final dio = Dio(BaseOptions(baseUrl: 'https://<site>/api/admin'));
String? _token; // خزّنه في flutter_secure_storage

void setupDio(void Function() onUnauthorized) {
  dio.interceptors.add(InterceptorsWrapper(
    onRequest: (o, h) {
      if (_token != null) o.headers['Authorization'] = 'Bearer $_token';
      h.next(o);
    },
    onError: (e, h) {
      if (e.response?.statusCode == 401) onUnauthorized(); // ارجع لشاشة الـ login
      h.next(e);
    },
  ));
}

Future<void> login(String email, String password) async {
  final r = await dio.post('/auth/login', data: {'email': email, 'password': password});
  _token = r.data['token'] as String;
}

Future<Map<String, dynamic>> createProduct({
  required String name, required double price, required int stock, List<String> imagePaths = const [],
}) async {
  final form = FormData.fromMap({
    'Name': name,
    'Price': price,
    'StockQuantity': stock,
    'IsActive': true,
    'NewImages': [for (final p in imagePaths) await MultipartFile.fromFile(p)],
  });
  final r = await dio.post('/products', data: form);
  return r.data as Map<String, dynamic>;
}

// تعديل: كرر المفتاح لكل id
// FormData()..fields.add(MapEntry('ImagesToDelete', '5'))..fields.add(MapEntry('ImagesToDelete', '6'));
```
نصيحة: ولّدوا الـ models/client تلقائياً من `swagger.json` (مثلاً `openapi_generator` أو `swagger_parser`) بدل ما تكتبوهم بإيدكم.

## 5) نقط بتتعب في التجربة

- Android Emulator مش بيشوف `localhost` → استخدم `10.0.2.2`، لكن الأسهل تجرّبوا على رابط الموقع الحقيقي (HTTPS).
- الـ `Swagger` على السيرفر بيشتغل بس لو `Swagger:Enabled=true`.
- لو الأدمن غيّر الباسورد من جهاز تاني، التوكن القديم بيبطل → `401`.
