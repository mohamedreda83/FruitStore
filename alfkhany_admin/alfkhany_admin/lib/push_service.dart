import 'package:dio/dio.dart';
import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'api.dart';
import 'nav.dart';

class PushService {
  static String? _token;
  static bool _listening = false;

  /// بترجّع null لو نجح، أو نص فيه سبب الفشل.
  static Future<String?> register() async {
    try {
      if (Firebase.apps.isEmpty) await Firebase.initializeApp();
      final fm = FirebaseMessaging.instance;
      await fm.requestPermission();
      if (!_listening) {
        _listening = true;
        fm.onTokenRefresh.listen((t) async {
          _token = t;
          if (!Api.i.loggedIn) return;
          try {
            await Api.i.post('/devices', {'token': t});
          } catch (_) {}
        });
        // الضغط على الإشعار بيفتح الطلب، سواء التطبيق في الخلفية أو كان مقفول
        FirebaseMessaging.onMessageOpenedApp.listen(_open);
        final first = await fm.getInitialMessage();
        if (first != null) _open(first);
      }
      final t = await fm.getToken();
      if (t == null) return 'تعذر تسجيل الجهاز';
      _token = t;
      await Api.i.post('/devices', {'token': t});
      return null;
    } on DioException catch (e) {
      return errMsg(e);
    } catch (_) {
      return 'خدمات جوجل غير متاحة على الجهاز';
    }
  }

  static void _open(RemoteMessage m) {
    if (!Api.i.loggedIn) return;
    final id = orderIdFromUrl('${m.data['url'] ?? ''}');
    if (id != null) return openOrder(id);
    final message = supportIdFromUrl('${m.data['url'] ?? ''}');
    if (message != null) openSupport(message);
  }

  static Future<void> unregister() async {
    final t = _token;
    if (t == null) return;
    try {
      await Api.i.dio.delete('/devices', data: {'token': t});
    } catch (_) {}
  }
}
