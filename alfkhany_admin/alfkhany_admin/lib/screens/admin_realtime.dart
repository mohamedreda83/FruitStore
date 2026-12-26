import 'dart:async';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';
import 'package:signalr_netcore/signalr_client.dart';
import '../nav.dart';

/// إشعار جاي من السيرفر (ReceiveNotification).
class AdminEvent {
  final Map<String, dynamic> data;
  AdminEvent(this.data);

  String get title => '${data['title'] ?? 'إشعار'}';
  String get message => '${data['message'] ?? ''}';
  String get url => '${data['url'] ?? ''}';
}

/// اتصال SignalR مع AdminNotificationHub + إشعارات محلية طول ما التطبيق مفتوح.
class AdminRealtime {
  AdminRealtime({required this.baseUrl, required this.tokenProvider, required this.onEvent});

  final String baseUrl;
  final Future<String> Function() tokenProvider;
  final void Function(AdminEvent) onEvent;

  HubConnection? _conn;
  Timer? _retry;
  bool _wanted = false;

  static final _local = FlutterLocalNotificationsPlugin();
  static bool _localReady = false;
  static const _channel =
      AndroidNotificationChannel('admin_events', 'إشعارات الإدارة', importance: Importance.max);

  static Future<void> _initLocal() async {
    if (_localReady) return;
    _localReady = true;
    void open(NotificationResponse r) {
      final id = orderIdFromUrl(r.payload);
      if (id != null) return openOrder(id);
      final message = supportIdFromUrl(r.payload);
      if (message != null) openSupport(message);
    }

    await _local.initialize(
      const InitializationSettings(android: AndroidInitializationSettings('ic_notification')),
      onDidReceiveNotificationResponse: open,
    );
    final android = _local.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();
    // القناة لازم تكون موجودة قبل أول إشعار يوصل والتطبيق مقفول
    await android?.createNotificationChannel(_channel);
    await android?.requestNotificationsPermission();
    final launch = await _local.getNotificationAppLaunchDetails();
    final r = launch?.notificationResponse;
    if (launch?.didNotificationLaunchApp == true && r != null) open(r);
  }

  Future<void> start() async {
    _wanted = true;
    if (_conn != null) return;
    final conn = HubConnectionBuilder()
        .withUrl('$baseUrl/hubs/admin-notifications', options: HttpConnectionOptions(accessTokenFactory: tokenProvider))
        .withAutomaticReconnect()
        .build();
    _conn = conn;

    conn.on('ReceiveNotification', (args) {
      final raw = (args != null && args.isNotEmpty) ? args.first : null;
      if (raw is! Map) return;
      final e = AdminEvent(Map<String, dynamic>.from(raw));
      onEvent(e);
      _show(e);
    });
    conn.onclose(({error}) => _again(conn));

    try {
      await _initLocal();
    } catch (_) {
      // الإشعارات المحلية مش شرط للاتصال اللايف
    }
    try {
      await conn.start();
      if (!_wanted) await stop();
    } catch (_) {
      _again(conn);
    }
  }

  /// النت قطع: جرّب تاني كل نص دقيقة طول ما التطبيق مفتوح.
  void _again(HubConnection from) {
    if (!identical(from, _conn)) return;
    _conn = null;
    _retry?.cancel();
    if (_wanted) _retry = Timer(const Duration(seconds: 30), start);
  }

  Future<void> stop() async {
    _wanted = false;
    _retry?.cancel();
    final c = _conn;
    _conn = null;
    try {
      await c?.stop();
    } catch (_) {}
  }

  Future<void> _show(AdminEvent e) async {
    final id = e.data['id'];
    try {
      await _local.show(
        id is int ? id : DateTime.now().millisecondsSinceEpoch ~/ 1000,
        e.title,
        e.message,
        NotificationDetails(
          android: AndroidNotificationDetails(_channel.id, _channel.name, importance: Importance.max, priority: Priority.high),
        ),
        payload: e.url,
      );
    } catch (_) {}
  }
}
