import 'package:flutter/material.dart';
import '../api.dart';
import '../nav.dart';
import '../ui.dart';
import 'orders.dart';
import 'products.dart';
import 'support.dart';

class DashboardPage extends StatelessWidget {
  const DashboardPage({super.key});

  Future<dynamic> _load() async {
    final r = await Future.wait([
      Api.i.get('/dashboard'),
      Api.i.get('/orders', {'paymentReview': true, 'pageSize': 1}),
    ]);
    final m = r[0] as Map;
    unread.value = n(m['unreadNotifications']).toInt();
    return {...m, 'transfers': (r[1] as Map)['totalCount']};
  }

  @override
  Widget build(BuildContext context) => Loader(
        load: _load,
        builder: (c, d, reload) {
          final m = d as Map;
          final byStatus = (m['ordersByStatus'] as Map?) ?? {};
          final recent = (m['recentOrders'] as List?) ?? [];
          final low = (m['lowStockProducts'] as List?) ?? [];
          final pending = n(m['pendingOrders']).toInt();
          final transfers = n(m['transfers']).toInt();
          final messages = n(m['newSupportMessages']).toInt();

          void orders(String status) => Navigator.push(
              context,
              MaterialPageRoute(
                  builder: (_) => Scaffold(appBar: AppBar(title: const Text('الطلبات')), body: OrdersPage(initialStatus: status))));
          void products(String filter) => Navigator.push(
              context,
              MaterialPageRoute(
                  builder: (_) => Scaffold(appBar: AppBar(title: const Text('المنتجات')), body: ProductsPage(initialFilter: filter))));

          Widget todo(IconData icon, String text, VoidCallback onTap) => Box(
                color: kBrandSoft,
                onTap: onTap,
                child: Row(children: [
                  Icon(icon, color: kBrand),
                  const SizedBox(width: 12),
                  Expanded(child: Text(text, style: const TextStyle(fontWeight: FontWeight.w700))),
                  const Icon(Icons.chevron_right, color: kBrand),
                ]),
              );

          Widget stat(String t, String v, {VoidCallback? onTap}) => Expanded(
                child: Box(
                  onTap: onTap,
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(v, style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w800)),
                    Text(t, style: const TextStyle(color: kMuted, fontSize: 13)),
                  ]),
                ),
              );

          return RefreshIndicator(
            onRefresh: reload,
            child: ListView(padding: const EdgeInsets.fromLTRB(16, 4, 16, 24), children: [
              if (pending > 0)
                Box(
                  color: kBrand,
                  onTap: () => orders('Pending'),
                  padding: const EdgeInsets.all(18),
                  child: Row(children: [
                    const Icon(Icons.schedule, color: Colors.white, size: 30),
                    const SizedBox(width: 14),
                    Expanded(
                        child: Text(pending == 1 ? 'طلب واحد مستني مراجعتك' : '$pending طلبات مستنية مراجعتك',
                            style: const TextStyle(color: Colors.white, fontSize: 18, fontWeight: FontWeight.w800))),
                    const Icon(Icons.chevron_right, color: Colors.white),
                  ]),
                ),
              if (transfers > 0)
                todo(Icons.account_balance_wallet_outlined, 'تحويلات محتاجة مراجعة: $transfers', () => orders(transfersFilter)),
              if (messages > 0)
                todo(Icons.chat_bubble_outline, 'شكاوى وأسئلة جديدة: $messages',
                    () => Navigator.push(context, MaterialPageRoute(builder: (_) => const SupportPage()))),
              Row(children: [
                stat('مبيعات النهارده', money(m['todayRevenue'])),
                const SizedBox(width: 10),
                stat('طلبات النهارده', '${m['todayOrders'] ?? 0}'),
              ]),
              Row(children: [
                stat('إجمالي المبيعات', money(m['totalRevenue'])),
                const SizedBox(width: 10),
                stat('كل الطلبات', '${m['totalOrders']}', onTap: () => orders('')),
              ]),
              Row(children: [
                stat('منتجات ظاهرة من ${m['totalProducts']}', '${m['activeProducts']}', onTap: () => products('')),
                const SizedBox(width: 10),
                stat('المستخدمين', '${m['totalUsers']}'),
              ]),
              const SectionTitle('الطلبات حسب الحالة'),
              Wrap(spacing: 8, runSpacing: 4, children: [
                for (final e in byStatus.entries)
                  ActionChip(
                    label: Text('${statusAr[e.key] ?? e.key}  ${e.value}'),
                    labelStyle: TextStyle(color: statusColor('${e.key}'), fontWeight: FontWeight.w700),
                    onPressed: () => orders('${e.key}'),
                  ),
              ]),
              if (low.isNotEmpty) ...[
                SectionTitle('قربت تخلص', trailing: TextButton(onPressed: () => products('low'), child: const Text('عرض الكل'))),
                for (final p in low)
                  Box(
                    onTap: () => openProduct(context, (p as Map)['id']),
                    child: Row(children: [
                      ImgThumb((p as Map)['primaryImageUrl'] as String?, size: 44),
                      const SizedBox(width: 10),
                      Expanded(child: Text('${p['name']}', style: const TextStyle(fontWeight: FontWeight.w600))),
                      Text('${fmtNum(p['stockQuantity'])} ${p['unit'] ?? ''}',
                          style: const TextStyle(color: kBad, fontWeight: FontWeight.bold)),
                    ]),
                  ),
              ],
              const SectionTitle('آخر الطلبات'),
              if (recent.isEmpty) const Text('لسه مفيش طلبات', style: TextStyle(color: kMuted)),
              for (final o in recent) OrderTile(Map<String, dynamic>.from(o as Map)),
            ]),
          );
        },
      );
}
