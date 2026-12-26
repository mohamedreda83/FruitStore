import 'package:flutter/material.dart';
import '../api.dart';
import '../nav.dart';
import '../ui.dart';

const _typeAr = {'Question': 'سؤال', 'Complaint': 'شكوى', 'Suggestion': 'اقتراح'};
const _stateAr = {'New': 'جديدة', 'Replied': 'اترد عليها', 'Closed': 'مقفولة'};

Widget _state(dynamic s) => Text(_stateAr['$s'] ?? '',
    style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13, color: s == 'New' ? kBrand : (s == 'Replied' ? kGood : kMuted)));

class SupportPage extends StatefulWidget {
  const SupportPage({super.key});
  @override
  State<SupportPage> createState() => _SupportPageState();
}

class _SupportPageState extends State<SupportPage> {
  String? status;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('الشكاوى والأسئلة')),
        body: Column(children: [
          SizedBox(
            height: 56,
            child: ListView(scrollDirection: Axis.horizontal, padding: const EdgeInsets.symmetric(horizontal: 16), children: [
              for (final s in <String?>[null, 'New', 'Replied', 'Closed'])
                Padding(
                  padding: const EdgeInsetsDirectional.only(end: 8),
                  child: ChoiceChip(
                    label: Text(s == null ? 'الكل' : _stateAr[s]!),
                    selected: status == s,
                    labelStyle: TextStyle(color: status == s ? Colors.white : kInk),
                    onSelected: (_) => setState(() => status = s),
                  ),
                ),
            ]),
          ),
          Expanded(
            child: Loader(
              key: ValueKey(status),
              load: () => Api.i.get('/support', {'pageSize': 100, if (status != null) 'status': status}),
              builder: (c, d, reload) {
                final items = ((d as Map)['items'] as List).cast<Map>();
                if (items.isEmpty) return const Center(child: Text('مفيش رسايل هنا', style: TextStyle(color: kMuted, fontSize: 16)));
                return RefreshIndicator(
                  onRefresh: reload,
                  child: ListView.builder(
                    padding: const EdgeInsets.fromLTRB(16, 4, 16, 24),
                    itemCount: items.length,
                    itemBuilder: (c, i) {
                      final m = items[i];
                      return Box(
                        onTap: () => openSupport(m['id'] as int),
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                          Row(children: [
                            Expanded(child: Text('${m['name']}', style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16))),
                            _state(m['status']),
                          ]),
                          const SizedBox(height: 4),
                          Text('${m['message']}', maxLines: 2, overflow: TextOverflow.ellipsis),
                          const SizedBox(height: 6),
                          Text('${_typeAr['${m['type']}'] ?? ''}، ${ago(m['createdAt'])}', style: const TextStyle(color: kMuted, fontSize: 13)),
                        ]),
                      );
                    },
                  ),
                );
              },
            ),
          ),
        ]),
      );
}

class SupportDetailPage extends StatelessWidget {
  final int id;
  const SupportDetailPage(this.id, {super.key});
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text('رسالة رقم $id')),
        // من غير تحديث تلقائي: ميمسحش الرد وانت بتكتبه
        body: Loader(autoRefresh: false, load: () => Api.i.get('/support/$id'), builder: (c, d, reload) => _Message(d as Map, reload)),
      );
}

class _Message extends StatefulWidget {
  final Map m;
  final Future<void> Function() reload;
  const _Message(this.m, this.reload);
  @override
  State<_Message> createState() => _MessageState();
}

class _MessageState extends State<_Message> {
  late final reply = TextEditingController(text: '${widget.m['reply'] ?? ''}');
  bool busy = false;

  @override
  void dispose() {
    reply.dispose();
    super.dispose();
  }

  Future<void> run(Future<void> Function() f, String ok) async {
    setState(() => busy = true);
    final done = await guard(context, f, ok: ok);
    if (!mounted) return;
    setState(() => busy = false);
    if (done) {
      refreshAll();
      await widget.reload();
    }
  }

  @override
  Widget build(BuildContext context) {
    final m = widget.m;
    final phone = '${m['phone'] ?? ''}'.replaceAll(RegExp(r'[^0-9+]'), '');
    final wa = m['whatsAppUrl'];
    return ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 32), children: [
      Box(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            Expanded(child: Text('${m['name']}', style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 18))),
            _state(m['status']),
          ]),
          Text('${_typeAr['${m['type']}'] ?? ''}، ${fmtDate(m['createdAt'])}', style: const TextStyle(color: kMuted, fontSize: 13)),
          if (m['email'] != null) Text('${m['email']}', style: const TextStyle(color: kMuted)),
          const SizedBox(height: 10),
          SelectableText('${m['message']}', style: const TextStyle(fontSize: 16, height: 1.6)),
        ]),
      ),
      Wrap(spacing: 8, runSpacing: 8, children: [
        if (phone.isNotEmpty) OutlinedButton(onPressed: () => openLink(context, Uri(scheme: 'tel', path: phone)), child: const Text('اتصال')),
        if (wa != null) OutlinedButton(onPressed: () => openLink(context, Uri.parse('$wa')), child: const Text('واتساب')),
        if (m['orderId'] is int) OutlinedButton(onPressed: () => openOrder(m['orderId'] as int), child: Text('الطلب ${m['orderId']}')),
      ]),
      const SectionTitle('الرد'),
      TextField(controller: reply, minLines: 4, maxLines: 8, maxLength: 2000, decoration: const InputDecoration(hintText: 'اكتب ردك هنا')),
      Text(m['email'] == null ? 'العميل ما سابش إيميل، فاحفظ الرد وابعته واتساب.' : 'الرد هيوصل لإيميل العميل لو إعدادات الإيميل شغّالة.',
          style: const TextStyle(color: kMuted, fontSize: 13)),
      const SizedBox(height: 14),
      SaveButton(
          busy: busy,
          label: 'حفظ وإرسال الرد',
          onPressed: () {
            if (reply.text.trim().isEmpty) return toast(context, 'اكتب الرد الأول');
            run(() => Api.i.post('/support/${m['id']}/reply', {'reply': reply.text.trim()}), 'الرد اتحفظ');
          }),
      if (m['status'] != 'Closed')
        TextButton(onPressed: busy ? null : () => run(() => Api.i.post('/support/${m['id']}/close'), 'الرسالة اتقفلت'), child: const Text('اقفل الرسالة')),
    ]);
  }
}
