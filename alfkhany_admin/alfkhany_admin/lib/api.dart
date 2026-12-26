import 'dart:io';
import 'package:dio/dio.dart';
import 'package:dio/io.dart';
import 'package:flutter/foundation.dart' show kDebugMode;
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:shared_preferences/shared_preferences.dart';

class Api {
  static final Api i = Api._();
  Api._();
  late SharedPreferences _p;
  final FlutterSecureStorage _s = const FlutterSecureStorage();
  late Dio dio;
  String? token;
  String? expiresAt;
  String savedLogin = '';

  /// بيثبت إن باسورد الإعدادات اتكتب. في الذاكرة بس، وبينتهي بعد ربع ساعة من غير استخدام.
  String? settingsToken;

  /// رابط السيرفر. الافتراضي هو السيرفر الحقيقي، وللتجربة المحلية شغّل:
  /// flutter run --dart-define=API_BASE=https://localhost:7250
  static const String baseUrl = String.fromEnvironment('API_BASE', defaultValue: 'https://alfkhany.runasp.net');
  void Function()? onUnauthorized;

  Future<void> init() async {
    _p = await SharedPreferences.getInstance();
    savedLogin = _p.getString('saved_email') ?? '';
    expiresAt = _p.getString('exp');
    // التوكن بتاع سيرفر تاني مينفعش يتستخدم هنا
    final sameServer = (_p.getString('tok_base') ?? baseUrl) == baseUrl;
    try {
      token = sameServer ? await _s.read(key: 'token') : null;
      // النسخ القديمة كانت بتحفظ كلمة المرور على الموبايل: امسحها
      await _s.delete(key: 'pass');
    } catch (_) {
      token = null;
    }
    _build();
    if (loggedIn) {
      _refresh(); // من غير انتظار: التطبيق يفتح فوراً حتى لو النت ضعيف
    }
  }

  void _build() {
    dio = Dio(BaseOptions(
      baseUrl: '$baseUrl/api/admin',
      connectTimeout: const Duration(seconds: 20),
      receiveTimeout: const Duration(seconds: 40),
      headers: {'Accept': 'application/json'},
    ));
    // في وضع التطوير بس: اقبل شهادة HTTPS التجريبية للسيرفر المحلي
    if (kDebugMode && _isLocalHost(Uri.tryParse(baseUrl)?.host ?? '')) {
      dio.httpClientAdapter = IOHttpClientAdapter(createHttpClient: () {
        final c = HttpClient();
        c.badCertificateCallback = (cert, host, port) => true;
        return c;
      });
    }
    dio.interceptors.add(InterceptorsWrapper(
      onRequest: (o, h) {
        if (token != null && o.path != '/auth/login') o.headers['Authorization'] = 'Bearer $token';
        if (settingsToken != null && o.path.startsWith('/settings')) o.headers['X-Settings-Token'] = settingsToken;
        h.next(o);
      },
      onResponse: (r, h) {
        final fresh = r.headers.value('x-settings-token');
        if (fresh != null && settingsToken != null) settingsToken = fresh;
        h.next(r);
      },
      onError: (e, h) async {
        final sent = e.requestOptions.headers['Authorization'];
        // لو التوكن اتجدّد أثناء الطلب متخرّجش المستخدم بسبب رد قديم
        if (e.response?.statusCode == 401 && token != null && sent == 'Bearer $token') {
          await _clearSession();
          onUnauthorized?.call();
        }
        h.next(e);
      },
    ));
  }

  static bool _isLocalHost(String h) =>
      h == 'localhost' || h == '10.0.2.2' || RegExp(r'^(10\.|192\.168\.|172\.(1[6-9]|2\d|3[01])\.)').hasMatch(h);

  bool get _expired {
    final d = DateTime.tryParse(expiresAt ?? '');
    return d != null && d.isBefore(DateTime.now().toUtc().add(const Duration(minutes: 1)));
  }

  bool get loggedIn => token != null && !_expired;
  String get userId => _p.getString('uid') ?? '';
  String get userName => _p.getString('name') ?? '';
  String get userEmail => _p.getString('email') ?? '';

  /// تمديد الجلسة كل ما التطبيق يفتح، من غير ما نحفظ كلمة المرور على الموبايل.
  Future<void> _refresh() async {
    try {
      final r = await dio.post('/auth/refresh');
      if (token != null) await saveAuth(r.data as Map);
    } catch (_) {
      // مفيش نت؟ التوكن الحالي لسه شغال
    }
  }

  Future<void> login(String login, String pass) async {
    final r = await dio.post('/auth/login', data: {'email': login.trim(), 'password': pass});
    await saveAuth(r.data as Map);
    savedLogin = login.trim();
    await _p.setString('saved_email', savedLogin);
  }

  Future<void> saveAuth(Map r) async {
    token = r['token'] as String;
    await _s.write(key: 'token', value: token);
    await _p.setString('tok_base', baseUrl);
    expiresAt = r['expiresAtUtc']?.toString();
    if (expiresAt != null) await _p.setString('exp', expiresAt!);
    final u = r['user'];
    if (u is Map) {
      await _p.setString('uid', '${u['id'] ?? ''}');
      await _p.setString('name', '${u['fullName'] ?? ''}');
      await _p.setString('email', '${u['email'] ?? ''}');
    }
  }

  Future<void> _clearSession() async {
    token = null;
    expiresAt = null;
    settingsToken = null;
    try {
      await _s.delete(key: 'token');
    } catch (_) {}
    await _p.remove('exp');
  }

  Future<void> logout() => _clearSession();

  Future<void> unlockSettings(String password) async =>
      settingsToken = (await dio.post('/settings/unlock', data: {'password': password})).data['token'] as String;

  /// السيرفر بيلغي الفتح القديم ويرجّع واحد جديد.
  Future<void> changeSettingsPassword(String current, String fresh) async =>
      settingsToken = (await dio.post('/settings/password', data: {'current': current, 'new': fresh, 'confirm': fresh})).data['token'] as String;

  Future<dynamic> get(String p, [Map<String, dynamic>? q]) async => (await dio.get(p, queryParameters: q)).data;
  Future<dynamic> post(String p, [dynamic d]) async => (await dio.post(p, data: d)).data;
  Future<dynamic> put(String p, [dynamic d]) async => (await dio.put(p, data: d)).data;
  Future<dynamic> delete(String p) async => (await dio.delete(p)).data;
}

bool isSettingsLocked(Object e) {
  final d = e is DioException ? e.response?.data : null;
  return d is Map && d['code'] == 'settings_locked';
}

String errMsg(Object e) {
  if (isSettingsLocked(e)) return 'الإعدادات اتقفلت. ارجع وافتحها بالباسورد تاني.';
  if (e is DioException) {
    final r = e.response;
    if (r == null) return 'تعذر الاتصال بالسيرفر، تأكد من الإنترنت';
    final d = r.data;
    if (d is Map) {
      final errs = d['errors'];
      if (errs is Map && errs.isNotEmpty) {
        return errs.values.expand((v) => v is List ? v : [v]).toSet().join('\n');
      }
    }
    switch (r.statusCode) {
      case 401:
        return e.requestOptions.path == '/auth/login' ? 'بيانات الدخول غير صحيحة' : 'انتهت الجلسة، سجّل الدخول مرة أخرى';
      case 403:
        return 'هذا الحساب ليس حساب مدير';
      case 404:
        return 'غير موجود';
      case 413:
        return 'الصور حجمها كبير، قلّل عددها';
      case 423:
        return 'الحساب محظور مؤقتاً بسبب محاولات كثيرة';
      case 429:
        return 'طلبات كثيرة، انتظر قليلاً';
    }
    if (d is Map && d['title'] != null) return '${d['title']}';
    return 'حدث خطأ (${r.statusCode})';
  }
  return 'حدث خطأ غير متوقع';
}
