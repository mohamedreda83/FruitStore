import 'package:flutter/material.dart';
import '../api.dart';
import '../nav.dart';
import '../push_service.dart';
import '../ui.dart';
import 'admin_realtime.dart';
import 'dashboard.dart';
import 'more.dart';
import 'notifications.dart';
import 'orders.dart';
import 'products.dart';

class HomePage extends StatefulWidget {
  const HomePage({super.key});
  @override
  State<HomePage> createState() => _HomePageState();
}

class _HomePageState extends State<HomePage> with WidgetsBindingObserver {
  int i = 0;
  final opened = {0}; // كل صفحة بتتحمّل أول ما تتفتح، وبعدها بتفضل محتفظة بمكانها
  late final AdminRealtime _rt;
  static const titles = ['فكهاني العبد', 'الطلبات', 'المنتجات', 'المزيد'];
  static const pages = <Widget>[DashboardPage(), OrdersPage(), ProductsPage(), MorePage()];

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _rt = AdminRealtime(baseUrl: Api.baseUrl, tokenProvider: () async => Api.i.token ?? '', onEvent: _onEvent);
    _rt.start();
    // تسجيل الجهاز لإشعارات FCM (حتى لو التطبيق مقفول)
    PushService.register().then((err) {
      if (err != null && mounted) toast(context, 'إشعارات الموبايل مش شغالة: $err');
    });
  }

  // التطبيق في الخلفية: نقفل SignalR وFCM هو اللي يبعت الإشعار (عشان مايجيش مرتين)
  @override
  void didChangeAppLifecycleState(AppLifecycleState s) {
    if (s == AppLifecycleState.paused) {
      _rt.stop();
    } else if (s == AppLifecycleState.resumed) {
      _rt.start();
      refreshAll();
    }
  }

  void _onEvent(AdminEvent e) {
    if (!mounted) return;
    unread.value++;
    refreshAll();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _rt.stop();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => PopScope(
        canPop: i == 0,
        onPopInvokedWithResult: (didPop, _) {
          if (!didPop) setState(() => i = 0); // زرار الرجوع بيرجّع للرئيسية الأول
        },
        child: Scaffold(
          appBar: AppBar(
            title: Row(mainAxisSize: MainAxisSize.min, children: [
              if (i == 0) ...[
                ClipOval(child: Image.asset('assets/icon/app_icon.png', width: 34, height: 34)),
                const SizedBox(width: 8),
              ],
              Text(titles[i]),
            ]),
            actions: [
              ValueListenableBuilder<int>(
                valueListenable: unread,
                builder: (c, count, _) => IconButton(
                  tooltip: 'الإشعارات',
                  icon: Badge(
                    isLabelVisible: count > 0,
                    backgroundColor: kBrand,
                    label: Text(count > 99 ? '99+' : '$count'),
                    child: const Icon(Icons.notifications_outlined),
                  ),
                  onPressed: () => Navigator.push(context, MaterialPageRoute(builder: (_) => const NotificationsPage())),
                ),
              ),
              const SizedBox(width: 6),
            ],
          ),
          body: IndexedStack(index: i, children: [
            for (var k = 0; k < pages.length; k++) opened.contains(k) ? pages[k] : const SizedBox.shrink(),
          ]),
          bottomNavigationBar: NavigationBar(
            selectedIndex: i,
            onDestinationSelected: (v) => setState(() {
              i = v;
              opened.add(v);
            }),
            destinations: const [
              NavigationDestination(icon: Icon(Icons.home_outlined), selectedIcon: Icon(Icons.home, color: kBrand), label: 'الرئيسية'),
              NavigationDestination(icon: Icon(Icons.receipt_long_outlined), selectedIcon: Icon(Icons.receipt_long, color: kBrand), label: 'الطلبات'),
              NavigationDestination(icon: Icon(Icons.storefront_outlined), selectedIcon: Icon(Icons.storefront, color: kBrand), label: 'المنتجات'),
              NavigationDestination(icon: Icon(Icons.menu), selectedIcon: Icon(Icons.menu, color: kBrand), label: 'المزيد'),
            ],
          ),
        ),
      );
}
