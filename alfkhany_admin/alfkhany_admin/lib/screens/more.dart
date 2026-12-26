import 'package:flutter/material.dart';
import '../api.dart';
import '../nav.dart';
import '../push_service.dart';
import '../ui.dart';
import 'login.dart';
import 'users.dart';
import 'coupons.dart';
import 'game.dart';
import 'notifications.dart';
import 'settings_lock.dart';
import 'support.dart';
import 'password.dart';

class MorePage extends StatelessWidget {
  const MorePage({super.key});
  @override
  Widget build(BuildContext context) {
    Widget row(IconData ic, String t, VoidCallback onTap, {Color color = kInk}) => Box(
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 14),
          onTap: onTap,
          child: Row(children: [
            Icon(ic, color: color == kInk ? kBrand : color),
            const SizedBox(width: 14),
            Expanded(child: Text(t, style: TextStyle(fontWeight: FontWeight.w600, fontSize: 16, color: color))),
            if (color == kInk) const Icon(Icons.chevron_right, color: kMuted),
          ]),
        );
    Widget item(IconData ic, String t, Widget Function() page) =>
        row(ic, t, () => Navigator.push(context, MaterialPageRoute(builder: (_) => page())));

    return ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 24), children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(4, 4, 4, 18),
        child: Row(children: [
          const CircleAvatar(radius: 26, backgroundColor: kBrandSoft, child: Icon(Icons.person, color: kBrand, size: 28)),
          const SizedBox(width: 12),
          Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(Api.i.userName, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
            Text(Api.i.userEmail, style: const TextStyle(color: kMuted, fontSize: 13)),
          ])),
        ]),
      ),
      item(Icons.notifications_outlined, 'الإشعارات', () => const NotificationsPage()),
      item(Icons.chat_bubble_outline, 'الشكاوى والأسئلة', () => const SupportPage()),
      item(Icons.people_outline, 'العملاء والمديرين', () => const UsersPage()),
      item(Icons.confirmation_number_outlined, 'كوبونات التوصيل المجاني', () => const CouponsPage()),
      item(Icons.sports_esports_outlined, 'لعبة الفكهاني الشاطر', () => const GamePage()),
      item(Icons.settings_outlined, 'الإعدادات', () => const SettingsHomePage()),
      item(Icons.lock_outline, 'تغيير كلمة المرور', () => const PasswordPage()),
      row(Icons.open_in_new, 'فتح الموقع', () => openLink(context, Uri.parse(Api.baseUrl))),
      row(Icons.logout, 'تسجيل الخروج', () async {
        if (!await confirm(context, 'تسجيل الخروج من التطبيق؟', yes: 'خروج')) return;
        await PushService.unregister(); // شيل الجهاز من السيرفر قبل الخروج
        await Api.i.logout();
        unread.value = 0;
        navKey.currentState?.pushAndRemoveUntil(MaterialPageRoute(builder: (_) => const LoginPage()), (_) => false);
      }, color: kBad),
    ]);
  }
}
