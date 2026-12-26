import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import '../api.dart';
import '../nav.dart';
import '../ui.dart';

/// خطوات الطلب الطبيعية حسب نوع الاستلام (نفس ترتيب الموقع).
List<String> orderSteps(dynamic deliveryType) => deliveryType == 'Pickup'
    ? const ['Pending', 'Preparing', 'ReadyForPickup', 'Completed']
    : const ['Pending', 'Preparing', 'OutForDelivery', 'Completed'];

/// الطلب المدفوع بالتحويل ما بيتحضّرش غير لما المبلغ يتأكد (السيرفر بيمنعه كمان).
bool paymentWaiting(Map o) {
  final p = o['payment'];
  final method = p is Map ? p['method'] : o['paymentMethod'];
  final status = p is Map ? p['status'] : o['paymentStatus'];
  return method == 'Wallet' && status != 'Confirmed';
}

String? nextStep(Map o) {
  final later = laterSteps(o);
  return later.isEmpty ? null : later.first;
}

/// الطلب بيمشي لقدام بس، زي لوحة الإدارة على الموقع.
List<String> laterSteps(Map o) {
  if (paymentWaiting(o)) return const [];
  final steps = orderSteps(o['deliveryType']);
  final i = steps.indexOf('${o['status']}');
  return i < 0 ? const [] : steps.sublist(i + 1);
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

const transfersFilter = 'transfers';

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
        ChipsRow(options: const {'': 'الكل', transfersFilter: 'تحويلات للمراجعة', ...statusAr}, value: status, onChanged: (v) => setState(() => status = v)),
        Expanded(
          child: PagedView(
            path: '/orders',
            params: {if (status == transfersFilter) 'paymentReview': true else 'status': status, 'search': search},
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
        if (o['paymentMethod'] == 'Wallet')
          Text(paymentAr[o['paymentStatus']] ?? '',
              style: TextStyle(color: o['paymentStatus'] == 'AwaitingReview' ? kBad : kMuted, fontSize: 13, fontWeight: FontWeight.w600)),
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

  Future<void> decide(String decision, String question, {String? reason, bool danger = false}) async {
    if (!await confirm(context, question, danger: danger) || !mounted) return;
    setState(() => busy = true);
    final ok = await guard(context, () => Api.i.post('/orders/${widget.id}/payment', {'decision': decision, if (reason != null) 'reason': reason}), ok: 'اتسجّل');
    if (ok) refreshAll();
    if (mounted) setState(() => busy = false);
  }

  Future<void> reject() async {
    final reason = await showDialog<String>(context: context, builder: (_) => const _RejectDialog());
    if (reason != null && mounted) await decide('Reject', 'المبلغ ما وصلش؟ العميل هيتبلّغ ويقدر يبعت صورة تانية.', reason: reason, danger: true);
  }

  Widget paymentBox(Map m, Map p) {
    final status = '${p['status']}';
    final waiting = status == 'AwaitingTransfer' || status == 'Rejected';
    final open = m['status'] != 'Cancelled';
    final total = money(m['total']);
    final proof = '${Api.baseUrl}/api/admin/orders/${widget.id}/payment-proof?v=${Uri.encodeComponent('${p['submittedAt']}')}';
    final headers = {'Authorization': 'Bearer ${Api.i.token}'};
    return Box(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(paymentAr[status] ?? status, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16)),
        const SizedBox(height: 6),
        Text('المبلغ: $total', style: const TextStyle(fontSize: 15)),
        if (p['sender'] != null) SelectableText('حوّل من: ${p['sender']}', style: const TextStyle(fontSize: 15)),
        if (p['submittedAt'] != null) Text('بعت الصورة: ${fmtDate(p['submittedAt'])}', style: const TextStyle(color: kMuted)),
        if (p['rejectReason'] != null) Text('سبب الرفض: ${p['rejectReason']}', style: const TextStyle(color: kBad)),
        if (p['hasProof'] == true) ...[
          const SizedBox(height: 12),
          GestureDetector(
            onTap: () => showDialog<void>(
                context: context,
                builder: (d) => Dialog.fullscreen(
                      backgroundColor: Colors.black,
                      child: Stack(children: [
                        Positioned.fill(child: InteractiveViewer(maxScale: 5, child: Image.network(proof, headers: headers))),
                        SafeArea(child: IconButton(tooltip: 'إغلاق', color: Colors.white, icon: const Icon(Icons.close), onPressed: () => Navigator.pop(d))),
                      ]),
                    )),
            child: ClipRRect(
              borderRadius: BorderRadius.circular(14),
              child: Image.network(proof,
                  headers: headers,
                  height: 240,
                  fit: BoxFit.cover,
                  alignment: Alignment.topCenter,
                  errorBuilder: (_, __, ___) => const Padding(padding: EdgeInsets.all(20), child: Text('الصورة ما اتحملتش', textAlign: TextAlign.center))),
            ),
          ),
        ],
        if (status == 'AwaitingReview') ...[
          const SizedBox(height: 10),
          const Text('اتأكد إن المبلغ وصل محفظتك من الرقم ده. الصورة لوحدها ممكن تتزوّر.', style: TextStyle(color: kMuted, height: 1.5)),
        ],
        if (p['refundDue'] == true) ...[
          const SizedBox(height: 10),
          Text('الطلب ملغي والعميل دافع. رجّعله $total وبعدها سجّل هنا.', style: const TextStyle(color: kBad, height: 1.5)),
          const SizedBox(height: 10),
          SaveButton(busy: busy, label: 'رجّعت المبلغ', onPressed: () => decide('Refunded', 'رجّعت للعميل $total؟')),
        ],
        if (status == 'AwaitingReview' || (waiting && open)) ...[
          const SizedBox(height: 12),
          SaveButton(busy: busy, label: 'المبلغ وصل', onPressed: () => decide('Confirm', 'المبلغ $total وصل محفظتك فعلاً؟')),
        ],
        if (status == 'AwaitingReview') ...[
          const SizedBox(height: 8),
          OutlinedButton(
              style: OutlinedButton.styleFrom(foregroundColor: kBad), onPressed: busy ? null : reject, child: const Text('المبلغ ما وصلش')),
        ],
        if (waiting && open) ...[
          const SizedBox(height: 8),
          OutlinedButton(
              onPressed: busy ? null : () => decide('Cash', 'تخلّي الطلب ده الدفع عند الاستلام؟'), child: const Text('خلّيه عند الاستلام')),
        ],
      ]),
    );
  }

  Future<void> pickStatus(Map m) async {
    final s = await showModalBottomSheet<String>(
      context: context,
      showDragHandle: true,
      isScrollControlled: true,
      builder: (c) => SafeArea(
        child: SingleChildScrollView(
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            for (final s in laterSteps(m))
              ListTile(
                leading: Icon(Icons.circle, color: statusColor(s), size: 14),
                title: Text(statusAr[s]!),
                onTap: () => Navigator.pop(c, s),
              ),
          ]),
        ),
      ),
    );
    if (s != null && mounted) await change(m, s);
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
            final payment = (m['payment'] as Map?) ?? {};
            final items = ((m['items'] as List?) ?? []).cast<Map>();
            final phone = '${customer['phone'] ?? ''}'.replaceAll(RegExp(r'[^\d+]'), '');
            final addressText = ['street', 'city', 'state', 'zipCode', 'country']
                .map((k) => '${address[k] ?? ''}'.trim())
                .where((v) => v.isNotEmpty)
                .join('، ');
            final open = m['status'] != 'Cancelled' && m['status'] != 'Completed';
            final more = laterSteps(m).length > 1;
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
                    if (open) ...[
                      const SizedBox(height: 8),
                      Row(children: [
                        if (more) ...[
                          Expanded(child: OutlinedButton(onPressed: busy ? null : () => pickStatus(m), child: const Text('حالة تانية'))),
                          const SizedBox(width: 10),
                        ],
                        Expanded(
                            child: OutlinedButton(
                                style: OutlinedButton.styleFrom(foregroundColor: kBad),
                                onPressed: busy ? null : () => change(m, 'Cancelled'),
                                child: const Text('إلغاء الطلب'))),
                      ]),
                    ],
                  ]),
                ),
                if (payment['method'] == 'Wallet') ...[
                  const SectionTitle('الدفع بالتحويل'),
                  paymentBox(m, payment),
                ],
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

class _RejectDialog extends StatefulWidget {
  const _RejectDialog();
  @override
  State<_RejectDialog> createState() => _RejectDialogState();
}

class _RejectDialogState extends State<_RejectDialog> {
  final reason = TextEditingController();

  @override
  void dispose() {
    reason.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
        title: const Text('سبب الرفض'),
        content: TextField(controller: reason, maxLength: 200, decoration: const InputDecoration(hintText: 'هيظهر للعميل (اختياري)')),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context), child: const Text('رجوع')),
          TextButton(onPressed: () => Navigator.pop(context, reason.text.trim()), child: const Text('كمّل')),
        ],
      );
}
