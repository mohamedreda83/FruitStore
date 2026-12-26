import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import '../api.dart';
import '../nav.dart';
import '../ui.dart';

class CouponsPage extends StatelessWidget {
  const CouponsPage({super.key});

  @override
  Widget build(BuildContext context) {
    void open([Map<String, dynamic>? k]) => Navigator.push(context, MaterialPageRoute(builder: (_) => CouponForm(coupon: k)));
    return Scaffold(
      appBar: AppBar(title: const Text('كوبونات التوصيل المجاني')),
      floatingActionButton: FloatingActionButton.extended(
          onPressed: open, backgroundColor: kBrand, foregroundColor: Colors.white, icon: const Icon(Icons.add), label: const Text('كوبون جديد')),
      body: Loader(
        load: () => Api.i.get('/coupons'),
        builder: (c, d, reload) {
          final list = (d as List).map((e) => Map<String, dynamic>.from(e as Map)).toList();
          return RefreshIndicator(
            onRefresh: reload,
            child: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 90), children: [
              const Padding(
                padding: EdgeInsets.only(bottom: 12),
                child: Text('العميل اللي يكتب الكوبون يوصله الطلب من غير رسوم توصيل.', style: TextStyle(color: kMuted)),
              ),
              if (list.isEmpty) const Padding(padding: EdgeInsets.only(top: 80), child: Center(child: Text('لسه مفيش كوبونات'))),
              for (final k in list) _tile(c, k, () => open(k)),
            ]),
          );
        },
      ),
    );
  }

  Widget _tile(BuildContext c, Map<String, dynamic> k, VoidCallback onTap) {
    final exp = parseDate(k['expirationDate']);
    final (label, color) = k['isActive'] != true
        ? ('متوقف', kMuted)
        : k['isValid'] == true
            ? ('شغّال', kGood)
            : (exp != null && exp.isBefore(DateTime.now()) ? 'منتهي' : 'خلص', kBad);
    return Box(
      onTap: onTap,
      child: Row(children: [
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('${k['code']}', style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 17)),
            Text('اتستخدم ${k['usedCount'] ?? 0} من ${k['maxUsageCount']}  •  ${exp == null ? 'من غير تاريخ انتهاء' : 'لحد ${fmtDate(k['expirationDate'])}'}',
                style: const TextStyle(color: kMuted, fontSize: 13)),
          ]),
        ),
        Text(label, style: TextStyle(color: color, fontWeight: FontWeight.w700)),
        IconButton(
          tooltip: 'نسخ الكود',
          icon: const Icon(Icons.copy_outlined, size: 20, color: kMuted),
          onPressed: () {
            Clipboard.setData(ClipboardData(text: '${k['code']}'));
            toast(c, 'تم نسخ الكود');
          },
        ),
      ]),
    );
  }
}

class CouponForm extends StatefulWidget {
  final Map<String, dynamic>? coupon;
  const CouponForm({super.key, this.coupon});
  @override
  State<CouponForm> createState() => _CouponFormState();
}

class _CouponFormState extends State<CouponForm> {
  Map<String, dynamic> get k => widget.coupon ?? {};
  bool get edit => widget.coupon != null;
  late final code = TextEditingController(text: '${k['code'] ?? ''}');
  late final desc = TextEditingController(text: '${k['description'] ?? ''}');
  late final maxUse = TextEditingController(text: '${k['maxUsageCount'] ?? 100}');
  late DateTime? exp = parseDate(k['expirationDate']);
  late bool active = edit ? k['isActive'] == true : true;
  bool busy = false;

  @override
  void dispose() {
    code.dispose();
    desc.dispose();
    maxUse.dispose();
    super.dispose();
  }

  Future<void> save() async {
    final mu = parseNum(maxUse.text)?.toInt();
    if (!RegExp(r'^[A-Za-z0-9]+$').hasMatch(code.text.trim())) return toast(context, 'الكود حروف إنجليزي وأرقام بس، من غير مسافات');
    if (mu == null || mu < 1) return toast(context, 'اكتب عدد مرات الاستخدام');
    setState(() => busy = true);
    final body = {
      'code': code.text.trim().toUpperCase(),
      'description': desc.text.trim(),
      'maxUsageCount': mu,
      'expirationDate': exp?.toUtc().toIso8601String(),
      'isActive': active,
    };
    final ok = await guard(context, () => edit ? Api.i.put('/coupons/${k['id']}', body) : Api.i.post('/coupons', body), ok: 'تم الحفظ');
    if (!mounted) return;
    setState(() => busy = false);
    if (ok) _done();
  }

  void _done() {
    refreshAll();
    Navigator.pop(context);
  }

  Future<void> delete() async {
    if (!await confirm(context, 'حذف الكوبون ${k['code']} نهائياً؟', yes: 'حذف', danger: true) || !mounted) return;
    if (await guard(context, () => Api.i.delete('/coupons/${k['id']}'), ok: 'تم الحذف') && mounted) _done();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(edit ? 'تعديل كوبون' : 'كوبون جديد'), actions: [
          if (edit) IconButton(tooltip: 'حذف الكوبون', icon: const Icon(Icons.delete_outline, color: kBad), onPressed: delete),
        ]),
        body: ListView(padding: const EdgeInsets.all(16), children: [
          TextField(
              controller: code,
              textDirection: TextDirection.ltr,
              textCapitalization: TextCapitalization.characters,
              autocorrect: false,
              decoration: const InputDecoration(labelText: 'الكود *', helperText: 'مثال: FREE2026')),
          const SizedBox(height: 12),
          TextField(controller: desc, maxLength: 200, decoration: const InputDecoration(labelText: 'وصف ليك إنت')),
          const SizedBox(height: 12),
          TextField(controller: maxUse, keyboardType: TextInputType.number, decoration: const InputDecoration(labelText: 'يتستخدم كام مرة *')),
          const SizedBox(height: 12),
          DateField(label: 'ينتهي في (اختياري)', value: exp, endOfDay: true, onChanged: (d) => setState(() => exp = d)),
          SwitchListTile(contentPadding: EdgeInsets.zero, value: active, title: const Text('شغّال'), onChanged: (v) => setState(() => active = v)),
          const SizedBox(height: 12),
          SaveButton(busy: busy, onPressed: save),
        ]),
      );
}
