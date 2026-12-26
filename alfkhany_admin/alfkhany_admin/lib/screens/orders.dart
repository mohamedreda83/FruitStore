import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import '../api.dart';
import '../nav.dart';
import '../ui.dart';

/// خطوات الطلب الطبيعية حسب نوع الاستلام (نفس ترتيب الموقع).
List<String> orderSteps(dynamic deliveryType) => deliveryType == 'Pickup'
    ? const ['Pending', 'Preparing', 'ReadyForPickup', 'Completed']
    : const ['Pending', 'Preparing', 'OutForDelivery', 'Completed'];

String? nextStep(Map o) {
  final steps = orderSteps(o['deliveryType']);
  final i = steps.indexOf('${o['status']}');
  return i >= 0 && i < steps.length - 1 ? steps[i + 1] : null;
}

const _nextLabel = {
  'Preparing': 'ابدأ التحضير',
  'OutForDelivery': 'خرج للتوصيل',
  'ReadyForPickup': 'جاهز للاستلام',
  'Completed': 'تم التسليم',
};

Future<bool> setOrderStatus(BuildContext c, dynamic id, String status) async {
  final ok = await guard(c, () => Api.i.put('/orders/$id/status', {'status': status}), ok: 'الطلب #$id: ${statusAr[status]}');
  if (ok) refreshAll();
  return ok;
}

class OrdersPage extends StatefulWidget {
  final String initialStatus;
  const OrdersPage({super.key, this.initialStatus = ''});
  @override
  State<OrdersPage> createState() => _OrdersPageState();
}

class _OrdersPageState extends State<OrdersPage> {
  late String status = widget.initialStatus;
  String search = '';

  @override
  Widget build(BuildContext context) => Column(children: [
        SearchBox(hint: 'رقم الطلب أو اسم العميل أو الموبايل', onSearch: (v) => setState(() => search = v)),
        ChipsRow(options: const {'': 'الكل', ...statusAr}, value: status, onChanged: (v) => setState(() => status = v)),
        Expanded(
          child: PagedView(
            path: '/orders',
            params: {'status': status, 'search': search},
            emptyText: 'مفيش طلبات هنا',
            builder: (c, o) => OrderTile(o),
          ),
        ),
      ]);
}

class OrderTile extends StatefulWidget {
  final Map<String, dynamic> o;
  OrderTile(this.o) : super(key: ValueKey(o['id']));
  @override
  State<OrderTile> createState() => _OrderTileState();
}

class _OrderTileState extends State<OrderTile> {
  bool busy = false;

  @override
  Widget build(BuildContext context) {
    final o = widget.o;
    final next = nextStep(o);
    return Box(
      onTap: () => openOrder(n(o['id']).toInt()),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          Expanded(
              child: Text('${o['customerName'] ?? ''}',
                  maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16))),
          const SizedBox(width: 8),
          StatusChip('${o['status']}'),
        ]),
        const SizedBox(height: 4),
        Text('#${o['id']}  •  ${deliveryAr[o['deliveryType']] ?? ''}  •  ${ago(o['createdAt'])}',
            style: const TextStyle(color: kMuted, fontSize: 13)),
        const SizedBox(height: 8),
        Row(children: [
          Text(money(o['total']), style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 18)),
          const Spacer(),
          if (next != null)
            FilledButton.tonal(
              style: FilledButton.styleFrom(minimumSize: const Size(0, 42), backgroundColor: kBrandSoft, foregroundColor: kBrand),
              onPressed: busy
                  ? null
                  : () async {
                      setState(() => busy = true);
                      await setOrderStatus(context, o['id'], next);
                      if (mounted) setState(() => busy = false);
                    },
              child: Text(_nextLabel[next]!),
            ),
        ]),
      ]),
    );
  }
}

class OrderDetailPage extends StatefulWidget {
  final int id;
  const OrderDetailPage(this.id, {super.key});
  @override
  State<OrderDetailPage> createState() => _OrderDetailPageState();
}

class _OrderDetailPageState extends State<OrderDetailPage> {
  bool busy = false;

  Future<void> change(Map m, String status) async {
    if (status == 'Cancelled' &&
        !await confirm(context, 'إلغاء الطلب #${widget.id}؟\nالكميات هترجع للمخزون، ومش هينفع ترجّع الطلب تاني.', yes: 'إلغاء الطلب', danger: true)) {
      return;
    }
    if (!mounted) return;
    setState(() => busy = true);
    final ok = await setOrderStatus(context, widget.id, status);
    if (!mounted) return;
    setState(() => busy = false);
    final wa = m['whatsAppUrl'];
    if (ok && status == 'ReadyForPickup' && wa != null) {
      if (await confirm(context, 'تبعت للعميل رسالة واتساب إن الطلب جاهز؟', yes: 'افتح واتساب') && mounted) {
        await openLink(context, Uri.parse('$wa'));
      }
    }
  }

  Future<void> pickStatus(Map m) async {
    final s = await showModalBottomSheet<String>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (c) => SafeArea(
        child: SingleChildScrollView(
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            for (final s in statusAr.keys)
              ListTile(
                leading: Icon(Icons.circle, color: statusColor(s), size: 14),
                title: Text(statusAr[s]!),
                trailing: s == m['status'] ? const Icon(Icons.check, color: kGood) : null,
                onTap: () => Navigator.pop(c, s),
              ),
          ]),
        ),
      ),
    );
    if (s != null && s != m['status'] && mounted) await change(m, s);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text('طلب #${widget.id}')),
        body: Loader(
          load: () => Api.i.get('/orders/${widget.id}'),
          builder: (c, d, reload) {
            final m = d as Map;
            final customer = (m['customer'] as Map?) ?? {};
            final address = (m['address'] as Map?) ?? {};
            final items = ((m['items'] as List?) ?? []).cast<Map>();
            final phone = '${customer['phone'] ?? ''}'.replaceAll(RegExp(r'[^\d+]'), '');
            final addressText = ['street', 'city', 'state', 'zipCode', 'country']
                .map((k) => '${address[k] ?? ''}'.trim())
                .where((v) => v.isNotEmpty)
                .join('، ');
            final cancelled = m['status'] == 'Cancelled';
            final next = nextStep(m);
            final coupon = '${m['couponCode'] ?? ''}';

            Widget line(String t, String v, {Color? color, bool big = false}) => Padding(
                  padding: const EdgeInsets.symmetric(vertical: 4),
                  child: Row(children: [
                    Expanded(child: Text(t, style: TextStyle(color: big ? kInk : kMuted, fontSize: big ? 17 : 15, fontWeight: big ? FontWeight.w800 : null))),
                    Text(v, style: TextStyle(color: color, fontSize: big ? 20 : 15, fontWeight: big ? FontWeight.w900 : FontWeight.w600)),
                  ]),
                );

            return RefreshIndicator(
              onRefresh: reload,
              child: ListView(padding: const EdgeInsets.fromLTRB(16, 4, 16, 32), children: [
                Box(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                    Row(children: [
                      StatusChip('${m['status']}'),
                      const Spacer(),
                      Text(fmtDate(m['createdAt']), style: const TextStyle(color: kMuted, fontSize: 13)),
                    ]),
                    if (next != null) ...[
                      const SizedBox(height: 14),
                      SaveButton(busy: busy, onPressed: () => change(m, next), label: _nextLabel[next]!),
                    ],
                    if (!cancelled) ...[
                      const SizedBox(height: 8),
                      Row(children: [
                        Expanded(child: OutlinedButton(onPressed: busy ? null : () => pickStatus(m), child: const Text('حالة تانية'))),
                        const SizedBox(width: 10),
                        Expanded(
                            child: OutlinedButton(
                                style: OutlinedButton.styleFrom(foregroundColor: kBad),
                                onPressed: busy ? null : () => change(m, 'Cancelled'),
                                child: const Text('إلغاء الطلب'))),
                      ]),
                    ],
                  ]),
                ),
                const SectionTitle('العميل'),
                Box(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text('${customer['fullName'] ?? ''}', style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 17)),
                    InkWell(
                      onLongPress: () {
                        Clipboard.setData(ClipboardData(text: phone));
                        toast(c, 'تم نسخ الرقم');
                      },
                      child: Text('${customer['phone'] ?? ''}', textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 16)),
                    ),
                    if ('${customer['email'] ?? ''}'.isNotEmpty) Text('${customer['email']}', style: const TextStyle(color: kMuted)),
                    if (customer['isGuest'] == true) const Text('طلب من غير حساب', style: TextStyle(color: kMuted)),
                    const SizedBox(height: 12),
                    Row(children: [
                      if (phone.isNotEmpty)
                        Expanded(
                            child: OutlinedButton.icon(
                                onPressed: () => openLink(c, Uri(scheme: 'tel', path: phone)),
                                icon: const Icon(Icons.call_outlined, size: 20),
                                label: const Text('اتصال'))),
                      if (m['whatsAppUrl'] != null) ...[
                        const SizedBox(width: 10),
                        Expanded(
                            child: OutlinedButton.icon(
                                // من غير النص الجاهز إلا لو الطلب فعلاً جاهز
                                onPressed: () {
                                  final u = Uri.parse('${m['whatsAppUrl']}');
                                  openLink(c, m['status'] == 'ReadyForPickup' ? u : Uri(scheme: u.scheme, host: u.host, path: u.path));
                                },
                                icon: const Icon(Icons.chat_outlined, size: 20),
                                label: const Text('واتساب'))),
                      ],
                    ]),
                  ]),
                ),
                SectionTitle(deliveryAr[m['deliveryType']] ?? 'الاستلام'),
                if (m['deliveryType'] != 'Pickup' || '${m['notes'] ?? ''}'.isNotEmpty)
                  Box(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      if (addressText.isNotEmpty) SelectableText(addressText, style: const TextStyle(fontSize: 16, height: 1.5)),
                      if ('${m['notes'] ?? ''}'.isNotEmpty)
                        Padding(
                          padding: const EdgeInsets.only(top: 6),
                          child: Text('ملاحظات: ${m['notes']}', style: const TextStyle(color: kBrand, fontWeight: FontWeight.w600, height: 1.5)),
                        ),
                      if (m['latitude'] != null && m['longitude'] != null) ...[
                        const SizedBox(height: 12),
                        SizedBox(
                          width: double.infinity,
                          child: OutlinedButton.icon(
                              onPressed: () => openLink(
                                  c, Uri.https('www.google.com', '/maps/search/', {'api': '1', 'query': '${m['latitude']},${m['longitude']}'})),
                              icon: const Icon(Icons.location_on_outlined, size: 20),
                              label: const Text('افتح المكان على الخريطة')),
                        ),
                      ],
                    ]),
                  ),
                SectionTitle('المنتجات (${items.length})'),
                Box(
                  child: Column(children: [
                    for (final it in items)
                      Padding(
                        padding: const EdgeInsets.symmetric(vertical: 6),
                        child: Row(children: [
                          ImgThumb(it['imageUrl'] as String?, size: 48),
                          const SizedBox(width: 12),
                          Expanded(
                            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                              Text('${it['productName'] ?? ''}', style: const TextStyle(fontWeight: FontWeight.w700)),
                              Text('${fmtNum(it['quantity'])} × ${money(it['unitPrice'])}', style: const TextStyle(color: kMuted)),
                            ]),
                          ),
                          Text(money(it['lineTotal']), style: const TextStyle(fontWeight: FontWeight.w700)),
                        ]),
                      ),
                    const Divider(height: 24),
                    line('المنتجات', money(m['subtotal'])),
                    line('التوصيل', n(m['shippingFee']) == 0 ? 'مجاناً' : money(m['shippingFee'])),
                    if (n(m['discountAmount']) > 0) line('خصم', '- ${money(m['discountAmount'])}', color: kGood),
                    if (n(m['welcomeDiscountAmount']) > 0) line('خصم أول طلب', '- ${money(m['welcomeDiscountAmount'])}', color: kGood),
                    if (coupon.isNotEmpty) line('كوبون', coupon),
                    line('الإجمالي', money(m['total']), big: true),
                  ]),
                ),
              ]),
            );
          },
        ),
      );
}
