import 'package:flutter/material.dart';
import '../api.dart';
import '../nav.dart';
import '../ui.dart';
import 'game.dart';

const _icons = {
  'NewOrder': Icons.receipt_long_outlined,
  'NewUser': Icons.person_add_alt,
  'UserSideError': Icons.error_outline,
  'OrderFailed': Icons.warning_amber_outlined,
  'Payment': Icons.account_balance_wallet_outlined,
  'SupportMessage': Icons.chat_bubble_outline,
  'Game': Icons.emoji_events_outlined,
};

class NotificationsPage extends StatelessWidget {
  const NotificationsPage({super.key});

  Future<dynamic> _load() async {
    final r = await Api.i.get('/notifications', {'count': 100}) as Map;
    unread.value = n(r['unreadCount']).toInt();
    return r;
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('الإشعارات'), actions: [
          ValueListenableBuilder<int>(
            valueListenable: unread,
            builder: (c, count, _) => count == 0
                ? const SizedBox.shrink()
                : TextButton(
                    onPressed: () async {
                      if (await guard(context, () => Api.i.post('/notifications/read-all'))) refreshAll();
                    },
                    child: const Text('قراءة الكل')),
          ),
        ]),
        body: Loader(
          load: _load,
          builder: (c, d, reload) {
            final items = ((d as Map)['items'] as List).cast<Map>();
            if (items.isEmpty) return const Center(child: Text('مفيش إشعارات', style: TextStyle(color: kMuted, fontSize: 16)));
            return RefreshIndicator(
              onRefresh: reload,
              child: ListView.builder(
                padding: const EdgeInsets.fromLTRB(16, 8, 16, 24),
                itemCount: items.length,
                itemBuilder: (c, i) {
                  final x = items[i];
                  final read = x['isRead'] == true;
                  return Box(
                    color: read ? Colors.white : kBrandSoft,
                    onTap: () async {
                      if (!read && await guard(c, () => Api.i.post('/notifications/${x['id']}/read'))) refreshAll();
                      final order = x['orderId'];
                      if (order is int) openOrder(order);
                      final message = x['supportId'];
                      if (message is int) openSupport(message);
                      if (x['type'] == 'Game' && c.mounted) Navigator.push(c, MaterialPageRoute(builder: (_) => const GamePage()));
                    },
                    child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Icon(_icons[x['type']] ?? Icons.notifications_outlined, color: read ? kMuted : kBrand),
                      const SizedBox(width: 12),
                      Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Text('${x['title']}', style: TextStyle(fontWeight: read ? FontWeight.w600 : FontWeight.w800)),
                          const SizedBox(height: 2),
                          Text('${x['message']}', style: const TextStyle(color: kInk, height: 1.4)),
                          const SizedBox(height: 4),
                          Text(ago(x['createdAt']), style: const TextStyle(color: kMuted, fontSize: 12)),
                        ]),
                      ),
                      if (x['orderId'] != null || x['supportId'] != null || x['type'] == 'Game') const Icon(Icons.chevron_right, color: kMuted),
                    ]),
                  );
                },
              ),
            );
          },
        ),
      );
}
