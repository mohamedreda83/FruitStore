# إدارة فكهاني العبد

تطبيق أندرويد لإدارة المتجر: الطلبات، المنتجات، العملاء، الكوبونات، الإعدادات، والإشعارات.

## البناء

1. ثبّت Flutter (الإصدار المستقر) و JDK 17.
2. نزّل `google-services.json` من مشروع Firebase وحطه في `android/app/` (متشال من Git).
3. شغّل:

```powershell
flutter pub get
flutter test
flutter build apk --release
```

للتجربة على سيرفر محلي: `flutter run --dart-define=API_BASE=https://10.0.2.2:7250`

## التوقيع

اعمل `android/key.properties` (متشال من Git) فيه `storeFile` و `storePassword` و `keyAlias` و `keyPassword`.
من غيره التطبيق بيتوقّع بمفتاح التجربة. لو المفتاح اتغيّر لازم النسخة القديمة تتمسح من الموبايل قبل تثبيت الجديدة.
