import 'package:flutter/material.dart';
import '../api.dart';
import '../nav.dart';
import '../ui.dart';

class GamePage extends StatelessWidget {
  const GamePage({super.key});

  Future<void> _do(BuildContext c, Future<void> Function() f, String ok) async {
    if (await guard(c, f, ok: ok)) refreshAll();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('الفكهاني الشاطر'), actions: [
          IconButton(tooltip: 'افتح اللعبة', icon: const Icon(Icons.sports_esports_outlined), onPressed: () => openLink(context, Uri.parse('${Api.baseUrl}/game'))),
        ]),
        body: Loader(
          load: () => Api.i.get('/game'),
          builder: (c, d, reload) {
            final g = d as Map;
            final now = g['current'] as Map;
            return RefreshIndicator(
              onRefresh: reload,
              child: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 32), children: [
                for (final w in (g['waiting'] as List).cast<Map>()) ..._waiting(c, w),
                _Settings(g['settings'] as Map),
                SectionTitle('ترتيب الأسبوع ده (${now['name']})'),
                Text('${_modeName(now['mode'])}${(g['settings'] as Map)['rewards'] == true ? '، وعليها الجوايز' : ''}', style: const TextStyle(fontWeight: FontWeight.w700)),
                Text('${g['players']} لاعب، ${g['rounds']} دور', style: const TextStyle(color: kMuted)),
                const SizedBox(height: 8),
                if ((now['top'] as List).isEmpty) const Box(child: Text('لسه محدش لعب.', style: TextStyle(color: kMuted))),
                for (final e in (now['top'] as List).cast<Map>()) _entry(c, e, '${now['week']}'),
                if (g['other'] is Map && (g['other']['top'] as List).isNotEmpty) ...[
                  Text(_modeName(g['other']['mode']), style: const TextStyle(fontWeight: FontWeight.w700)),
                  const SizedBox(height: 8),
                  for (final e in (g['other']['top'] as List).cast<Map>()) _entry(c, e, '${now['week']}'),
                ],
                const SectionTitle('لاعبين معيّنين'),
                const Text('اقفل اللعبة على حد، أو اسمح لحد يلعب وهي مقفولة على الباقي.', style: TextStyle(color: kMuted)),
                const SizedBox(height: 8),
                for (final p in (g['rules'] as List).cast<Map>()) PlayerTile(p),
                OutlinedButton(
                    onPressed: () => Navigator.push(c, MaterialPageRoute(builder: (_) => const FindPlayerPage())), child: const Text('ابحث عن لاعب')),
                if ((g['winners'] as List).isNotEmpty) const SectionTitle('الفايزين اللي اتعلنوا'),
                for (final w in (g['winners'] as List).cast<Map>()) _winner(w),
              ]),
            );
          },
        ),
      );

  List<Widget> _waiting(BuildContext c, Map w) => [
        SectionTitle('مستني الفايزين: ${w['name']} (${_modeName(w['mode'])})'),
        for (final e in (w['top'] as List).cast<Map>()) _entry(c, e, '${w['week']}'),
        const Text('لو حد شكله بيغش، شيله الأول واللي بعده هياخد مكانه.', style: TextStyle(color: kMuted)),
        const SizedBox(height: 10),
        FilledButton(
            onPressed: () async {
              if (!await confirm(c, 'هتعلن أول 3 وتفعّل جوايزهم دلوقتي؟ مش هتقدر ترجع فيها.', yes: 'أعلن') || !c.mounted) return;
              await _do(c, () => Api.i.post('/game/announce', {'week': w['week']}), 'الفايزين اتعلنوا');
            },
            child: const Text('أعلن الفايزين')),
        const SizedBox(height: 14),
      ];

  Widget _entry(BuildContext c, Map e, String week) => Box(
        padding: const EdgeInsets.fromLTRB(14, 10, 4, 10),
        child: Row(children: [
          _Medal(n(e['rank']).toInt()),
          const SizedBox(width: 12),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text('${e['name']}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
              Text('${_score(e['score'])} ${_unit(e['mode'])}، ${e['served']} زبون', style: const TextStyle(color: kMuted, fontSize: 13)),
              if (e['suspicious'] == true)
                Text('سرعة مش طبيعية (${e['tapsPerSecond']} دوسة في الثانية)', style: const TextStyle(color: kBad, fontSize: 13, fontWeight: FontWeight.w600)),
            ]),
          ),
          IconButton(
            tooltip: 'شيله من الترتيب',
            icon: const Icon(Icons.person_remove_outlined, color: kBad),
            onPressed: () async {
              if (!await confirm(c, 'تشيل ${e['name']} من ترتيب الأسبوع؟ مش هترجع تاني.', yes: 'شيله', danger: true) || !c.mounted) return;
              await _do(c, () => Api.i.post('/game/exclude', {'week': week, 'userId': e['userId']}), 'اتشال من الترتيب');
            },
          ),
        ]),
      );

  Widget _winner(Map w) => Box(
        child: Row(children: [
          _Medal(n(w['rank']).toInt()),
          const SizedBox(width: 12),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text('${w['name']}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
              Text('${w['weekName']}، ${_score(w['score'])} ${_unit(w['mode'])}', style: const TextStyle(color: kMuted, fontSize: 13)),
              Text(w['prize'] == null ? 'من غير جايزة' : '${w['prize']}، استخدم ${w['used']}، لحد ${fmtDay(parseDate(w['validUntil']))}',
                  style: const TextStyle(color: kMuted, fontSize: 13)),
            ]),
          ),
        ]),
      );
}

bool _isShop(dynamic mode) => mode == 1 || mode == 'Shop';
String _modeName(dynamic mode) => _isShop(mode) ? 'إدارة المحل' : 'الوردية السريعة';
String _unit(dynamic mode) => _isShop(mode) ? 'جنيه' : 'نقطة';

String _score(dynamic v) => n(v).toInt().toString().replaceAllMapped(RegExp(r'(\d)(?=(\d{3})+$)'), (m) => '${m[1]},');

class _Medal extends StatelessWidget {
  final int rank;
  const _Medal(this.rank);
  @override
  Widget build(BuildContext context) => CircleAvatar(
        radius: 17,
        backgroundColor: switch (rank) {
          1 => const Color(0xFFF0C050),
          2 => const Color(0xFFD3D6D9),
          3 => const Color(0xFFDBA878),
          _ => kSoft2,
        },
        child: Text('$rank', style: const TextStyle(color: kInk, fontWeight: FontWeight.w800)),
      );
}

class _Settings extends StatefulWidget {
  final Map s;
  const _Settings(this.s);
  @override
  State<_Settings> createState() => _SettingsState();
}

class _SettingsState extends State<_Settings> {
  late final Map<String, dynamic> v = Map<String, dynamic>.from(widget.s);
  late final message = TextEditingController(text: '${v['closedMessage'] ?? ''}');
  late final days = TextEditingController(text: '${v['rewardDays']}');
  bool busy = false;

  @override
  void dispose() {
    message.dispose();
    days.dispose();
    super.dispose();
  }

  Future<void> save() async {
    final d = parseNum(days.text)?.toInt();
    if (d == null || d < 1 || d > 60) return toast(context, 'الجايزة صالحة من يوم لـ 60 يوم');
    setState(() => busy = true);
    await guard(context, () => Api.i.put('/game/settings', {...v, 'closedMessage': message.text.trim(), 'rewardDays': d}), ok: 'إعدادات اللعبة اتحفظت');
    if (mounted) setState(() => busy = false);
  }

  Widget toggle(String key, String title, String hint) => SwitchListTile(
      contentPadding: EdgeInsets.zero,
      value: v[key] == true,
      title: Text(title, style: const TextStyle(fontWeight: FontWeight.w600)),
      subtitle: Text(hint, style: const TextStyle(color: kMuted, fontSize: 13)),
      onChanged: (x) => setState(() => v[key] = x));

  Widget prize(String key, String label) {
    const options = {0: 'من غير جايزة', 1: 'توصيل مجاني على أوردر', 2: 'توصيل مجاني على أوردرين', 3: 'على 3 أوردرات', 5: 'على 5 أوردرات', -1: 'على كل الأوردرات'};
    final value = n(v[key]).toInt();
    return Padding(
      padding: const EdgeInsets.only(bottom: 12),
      child: InputDecorator(
        decoration: InputDecoration(labelText: label),
        child: DropdownButtonHideUnderline(
          child: DropdownButton<int>(
            isExpanded: true,
            isDense: true,
            value: value,
            items: [
              for (final o in options.entries) DropdownMenuItem(value: o.key, child: Text(o.value)),
              if (!options.containsKey(value)) DropdownMenuItem(value: value, child: Text('على $value أوردر')),
            ],
            onChanged: (x) => setState(() => v[key] = x),
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) => Box(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          toggle('open', 'اللعبة مفتوحة للكل', 'لو قفلتها، محدش يلعب غير اللي تسمحله'),
          toggle('shopPlay', 'إدارة المحل', 'أسبوع كامل جوه المحل: شرا وتسعير ورصّ وحساب'),
          toggle('quickPlay', 'الوردية السريعة', 'جهّز الطلب قبل ما الزبون يزهق'),
          toggle('publicPlay', 'اللعب العام', 'اللعب على ترتيب الأسبوع والجوايز'),
          toggle('friendsPlay', 'اللعب مع الصحاب', 'روابط التحدّي على واتساب'),
          toggle('showBoard', 'اعرض الترتيب للناس', 'لو قفلته، انت بس اللي هتشوفه من هنا'),
          toggle('rewards', 'جوايز توصيل مجاني', 'بتتفعّل لما تعلن الفايزين'),
          const SizedBox(height: 10),
          if (v['rewards'] == true) ...[
            const Text('الجوايز على ترتيب أنهي لعبة؟', style: TextStyle(fontWeight: FontWeight.w600)),
            const SizedBox(height: 6),
            Wrap(spacing: 8, children: [
              for (final shop in const [true, false])
                ChoiceChip(
                  label: Text(_modeName(shop ? 1 : 0)),
                  selected: _isShop(v['prizeMode']) == shop,
                  labelStyle: TextStyle(color: _isShop(v['prizeMode']) == shop ? Colors.white : kInk, fontWeight: FontWeight.w600),
                  onSelected: (_) => setState(() => v['prizeMode'] = v['prizeMode'] is String ? (shop ? 'Shop' : 'Quick') : (shop ? 1 : 0)),
                ),
            ]),
            const Text('لو حد لعب الأسبوع ده، التغيير بيبدأ من السبت الجاي.', style: TextStyle(color: kMuted, fontSize: 13)),
            const SizedBox(height: 12),
            prize('prize1', 'المركز الأول'),
            prize('prize2', 'المركز التاني'),
            prize('prize3', 'المركز التالت'),
            TextField(controller: days, keyboardType: TextInputType.number, decoration: const InputDecoration(labelText: 'الجايزة صالحة كام يوم')),
            const SizedBox(height: 12),
          ],
          TextField(controller: message, maxLength: 200, decoration: const InputDecoration(labelText: 'الرسالة لما اللعبة تكون مقفولة')),
          const SizedBox(height: 8),
          SaveButton(busy: busy, onPressed: save),
        ]),
      );
}

/// لاعب، والتلات اختيارات بتوعه: زي الباقي، مسموحله دايماً، مقفولة عليه.
class PlayerTile extends StatelessWidget {
  final Map p;
  final VoidCallback? onChanged;
  const PlayerTile(this.p, {super.key, this.onChanged});

  @override
  Widget build(BuildContext context) => Box(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text('${p['name']}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
          Text('${p['email'] ?? ''}', style: const TextStyle(color: kMuted, fontSize: 13)),
          const SizedBox(height: 8),
          Wrap(spacing: 8, runSpacing: 4, children: [
            for (final (label, value) in const [('زي الباقي', null), ('مسموحله دايماً', true), ('مقفولة عليه', false)])
              ChoiceChip(
                label: Text(label),
                selected: p['allowed'] == value,
                labelStyle: TextStyle(color: p['allowed'] == value ? Colors.white : kInk, fontWeight: FontWeight.w600),
                onSelected: (_) async {
                  if (await guard(context, () => Api.i.put('/game/access', {'userId': p['userId'], 'allowed': value}), ok: 'تم')) {
                    refreshAll();
                    onChanged?.call();
                  }
                },
              ),
          ]),
        ]),
      );
}

class FindPlayerPage extends StatefulWidget {
  const FindPlayerPage({super.key});
  @override
  State<FindPlayerPage> createState() => _FindPlayerPageState();
}

class _FindPlayerPageState extends State<FindPlayerPage> {
  String search = '';
  List<Map>? found;

  Future<void> find(String s) async {
    search = s;
    if (s.isEmpty) return setState(() => found = null);
    await guard(context, () async {
      final r = (await Api.i.get('/game/players', {'search': s}) as List).cast<Map>();
      if (mounted && s == search) setState(() => found = r);
    });
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('ابحث عن لاعب')),
        body: Column(children: [
          SearchBox(hint: 'الاسم أو الإيميل أو التليفون', onSearch: find),
          Expanded(
            child: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 24), children: [
              if (found != null && found!.isEmpty) const Center(child: Text('مفيش حد بالاسم ده', style: TextStyle(color: kMuted))),
              for (final p in found ?? const <Map>[]) PlayerTile(p, onChanged: () => find(search)),
            ]),
          ),
        ]),
      );
}
