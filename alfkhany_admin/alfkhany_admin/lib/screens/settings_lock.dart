import 'package:flutter/material.dart';
import '../api.dart';
import '../ui.dart';
import 'settings.dart';

/// الإعدادات كلها ورا باسورد خاص، غير باسورد الحساب.
class SettingsHomePage extends StatefulWidget {
  const SettingsHomePage({super.key});
  @override
  State<SettingsHomePage> createState() => _SettingsHomePageState();
}

class _SettingsHomePageState extends State<SettingsHomePage> {
  final pass = TextEditingController();
  bool busy = false;

  @override
  void dispose() {
    pass.dispose();
    super.dispose();
  }

  Future<void> unlock() async {
    if (pass.text.isEmpty) return toast(context, 'اكتب باسورد الإعدادات');
    setState(() => busy = true);
    await guard(context, () => Api.i.unlockSettings(pass.text));
    if (!mounted) return;
    pass.clear();
    setState(() => busy = false);
  }

  Future<void> open(Widget page) async {
    // الباسورد بينتهي بعد ربع ساعة من غير استخدام: اتأكد قبل ما تفتح
    try {
      await Api.i.get('/settings/ai');
    } catch (e) {
      if (!mounted) return;
      if (isSettingsLocked(e)) {
        setState(() => Api.i.settingsToken = null);
        return toast(context, 'الإعدادات اتقفلت، اكتب الباسورد تاني');
      }
      return toast(context, errMsg(e));
    }
    if (mounted) await Navigator.push(context, MaterialPageRoute(builder: (_) => page));
  }

  @override
  Widget build(BuildContext context) {
    Widget item(IconData ic, String title, String sub, Widget page) => Box(
          onTap: () => open(page),
          child: Row(children: [
            Icon(ic, color: kBrand),
            const SizedBox(width: 14),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                Text(sub, style: const TextStyle(color: kMuted, fontSize: 13)),
              ]),
            ),
            const Icon(Icons.chevron_right, color: kMuted),
          ]),
        );
    final open_ = Api.i.settingsToken != null;
    return Scaffold(
      appBar: AppBar(title: const Text('الإعدادات'), actions: [
        if (open_) IconButton(tooltip: 'اقفل الإعدادات', icon: const Icon(Icons.lock_outline), onPressed: () => setState(() => Api.i.settingsToken = null)),
      ]),
      body: ListView(
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
        children: open_
            ? [
                item(Icons.storefront_outlined, 'المتجر', 'الاسم واللوجو والتوصيل والتواصل', const SettingsPage()),
                item(Icons.account_balance_wallet_outlined, 'الدفع بالمحفظة', 'الرقم اللي العملاء بيحوّلوا عليه', const WalletSettingsPage()),
                item(Icons.mail_outline, 'الإيميل', 'الحساب اللي بيبعت للعملاء', const EmailSettingsPage()),
                item(Icons.auto_awesome_outlined, 'المساعد الذكي', 'مفتاح OpenRouter والموديل', const AiSettingsPage()),
                Box(
                  onTap: () => openLink(context, Uri.parse('${Api.baseUrl}/Admin/Settings/App')),
                  child: const Row(children: [
                    Icon(Icons.android, color: kBrand),
                    SizedBox(width: 14),
                    Expanded(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text('تطبيق العملاء', style: TextStyle(fontWeight: FontWeight.w600, fontSize: 16)),
                      Text('رفع نسخة جديدة، بيفتح لوحة الموقع', style: TextStyle(color: kMuted, fontSize: 13)),
                    ])),
                    Icon(Icons.open_in_new, color: kMuted),
                  ]),
                ),
                item(Icons.key_outlined, 'باسورد الإعدادات', 'غيّر الباسورد اللي بيفتح الصفحة دي', const SettingsPasswordPage()),
              ]
            : [
                const Text('اكتب باسورد الإعدادات. ده غير باسورد حسابك.', style: TextStyle(color: kMuted, height: 1.6)),
                const SizedBox(height: 14),
                TextField(
                    controller: pass,
                    obscureText: true,
                    enableSuggestions: false,
                    autocorrect: false,
                    textDirection: TextDirection.ltr,
                    onSubmitted: (_) => unlock(),
                    decoration: const InputDecoration(labelText: 'باسورد الإعدادات')),
                const SizedBox(height: 14),
                SaveButton(busy: busy, onPressed: unlock, label: 'فتح الإعدادات'),
              ],
      ),
    );
  }
}

class SettingsPasswordPage extends StatefulWidget {
  const SettingsPasswordPage({super.key});
  @override
  State<SettingsPasswordPage> createState() => _SettingsPasswordPageState();
}

class _SettingsPasswordPageState extends State<SettingsPasswordPage> {
  final current = TextEditingController(), fresh = TextEditingController(), again = TextEditingController();
  bool busy = false;

  @override
  void dispose() {
    for (final c in [current, fresh, again]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> save() async {
    if (current.text.isEmpty) return toast(context, 'اكتب الباسورد الحالي');
    if (fresh.text.length < 8) return toast(context, 'الباسورد الجديد 8 حروف على الأقل');
    if (fresh.text != again.text) return toast(context, 'الباسوردين مش زي بعض');
    setState(() => busy = true);
    final ok = await guard(context, () => Api.i.changeSettingsPassword(current.text, fresh.text), ok: 'باسورد الإعدادات اتغيّر');
    if (!mounted) return;
    setState(() => busy = false);
    if (ok) Navigator.pop(context);
  }

  Widget field(TextEditingController c, String label) => Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: TextField(
            controller: c,
            obscureText: true,
            autocorrect: false,
            enableSuggestions: false,
            textDirection: TextDirection.ltr,
            decoration: InputDecoration(labelText: label)),
      );

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('باسورد الإعدادات')),
        body: ListView(padding: const EdgeInsets.all(16), children: [
          field(current, 'الباسورد الحالي'),
          field(fresh, 'الباسورد الجديد'),
          field(again, 'اكتبه تاني'),
          const Text('الباسورد ده بيفتح الإعدادات من الموقع ومن التطبيق.', style: TextStyle(color: kMuted)),
          const SizedBox(height: 16),
          SaveButton(busy: busy, onPressed: save),
        ]),
      );
}

class EmailSettingsPage extends StatelessWidget {
  const EmailSettingsPage({super.key});
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('إعدادات الإيميل')),
        body: Loader(autoRefresh: false, load: () => Api.i.get('/settings/email'), builder: (c, d, _) => _EmailForm(d as Map)),
      );
}

class _EmailForm extends StatefulWidget {
  final Map s;
  const _EmailForm(this.s);
  @override
  State<_EmailForm> createState() => _EmailFormState();
}

class _EmailFormState extends State<_EmailForm> {
  late final user = TextEditingController(text: '${widget.s['user'] ?? ''}');
  late final name = TextEditingController(text: '${widget.s['senderName'] ?? ''}');
  late final notify = TextEditingController(text: '${widget.s['notifyEmail'] ?? ''}');
  late final host = TextEditingController(text: '${widget.s['host'] ?? 'smtp.gmail.com'}');
  late final port = TextEditingController(text: '${widget.s['port'] ?? 587}');
  final pass = TextEditingController();
  late bool enabled = widget.s['enabled'] == true;
  late bool hasPassword = widget.s['hasPassword'] == true;
  bool busy = false;

  @override
  void dispose() {
    for (final c in [user, name, notify, host, port, pass]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> run(Future<void> Function() f, String ok) async {
    setState(() => busy = true);
    await guard(context, f, ok: ok);
    if (mounted) setState(() => busy = false);
  }

  Future<void> save() async {
    final p = parseNum(port.text)?.toInt();
    if (user.text.trim().isEmpty || name.text.trim().isEmpty || host.text.trim().isEmpty || p == null) return toast(context, 'كمّل الخانات الأول');
    await run(() async {
      final r = await Api.i.put('/settings/email', {
        'enabled': enabled,
        'host': host.text.trim(),
        'port': p,
        'user': user.text.trim(),
        'senderName': name.text.trim(),
        if (notify.text.trim().isNotEmpty) 'notifyEmail': notify.text.trim(),
        if (pass.text.isNotEmpty) 'password': pass.text,
      }) as Map;
      hasPassword = r['hasPassword'] == true;
      pass.clear();
    }, 'اتحفظت');
  }

  @override
  Widget build(BuildContext context) {
    const gap = SizedBox(height: 12);
    TextField ltr(TextEditingController c, String label, {TextInputType? type, String? hint, bool secret = false}) => TextField(
        controller: c,
        obscureText: secret,
        autocorrect: false,
        enableSuggestions: !secret,
        textDirection: TextDirection.ltr,
        keyboardType: type,
        decoration: InputDecoration(labelText: label, hintText: hint));
    return ListView(padding: const EdgeInsets.fromLTRB(16, 4, 16, 32), children: [
      SwitchListTile(
          contentPadding: EdgeInsets.zero, value: enabled, title: const Text('شغّل إرسال الإيميلات'), onChanged: (v) => setState(() => enabled = v)),
      if ('${widget.s['lastError'] ?? ''}'.isNotEmpty)
        Padding(padding: const EdgeInsets.only(bottom: 12), child: Text('آخر رسالة ما اتبعتتش: ${widget.s['lastError']}', style: const TextStyle(color: kBad))),
      ltr(user, 'الإيميل اللي هيبعت', type: TextInputType.emailAddress),
      gap,
      ltr(pass, 'باسورد التطبيقات', secret: true, hint: hasPassword ? 'محفوظ، سيبه فاضي لو مش هتغيّره' : null),
      const Padding(
          padding: EdgeInsets.only(top: 6),
          child: Text('مع Gmail اعمل «باسورد تطبيقات» من حساب جوجل. الباسورد العادي مش هينفع.', style: TextStyle(color: kMuted, fontSize: 13, height: 1.5))),
      gap,
      TextField(controller: name, decoration: const InputDecoration(labelText: 'الاسم اللي هيظهر للعميل')),
      gap,
      ltr(notify, 'إيميل يوصله الطلبات والشكاوى', type: TextInputType.emailAddress),
      gap,
      Row(children: [
        Expanded(flex: 2, child: ltr(host, 'السيرفر')),
        const SizedBox(width: 10),
        Expanded(child: ltr(port, 'المنفذ', type: TextInputType.number)),
      ]),
      const SizedBox(height: 20),
      SaveButton(busy: busy, onPressed: save),
      if (hasPassword) ...[
        gap,
        OutlinedButton(
            onPressed: busy ? null : () => run(() => Api.i.post('/settings/email/test'), 'رسالة التجربة اتبعتت'), child: const Text('ابعت رسالة تجربة')),
      ],
    ]);
  }
}

class WalletSettingsPage extends StatelessWidget {
  const WalletSettingsPage({super.key});
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('الدفع بالمحفظة')),
        body: Loader(autoRefresh: false, load: () => Api.i.get('/settings/payment'), builder: (c, d, _) => _WalletForm(d as Map)),
      );
}

class _WalletForm extends StatefulWidget {
  final Map s;
  const _WalletForm(this.s);
  @override
  State<_WalletForm> createState() => _WalletFormState();
}

class _WalletFormState extends State<_WalletForm> {
  late final number = TextEditingController(text: '${widget.s['number'] ?? ''}');
  late final holder = TextEditingController(text: '${widget.s['holder'] ?? ''}');
  late final instaPay = TextEditingController(text: '${widget.s['instaPay'] ?? ''}');
  late bool enabled = widget.s['enabled'] == true;
  bool busy = false;

  @override
  void dispose() {
    for (final c in [number, holder, instaPay]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> save() async {
    String? value(TextEditingController c) => c.text.trim().isEmpty ? null : c.text.trim();
    setState(() => busy = true);
    await guard(
        context,
        () => Api.i.put('/settings/payment', {'enabled': enabled, 'number': value(number), 'holder': value(holder), 'instaPay': value(instaPay)}),
        ok: 'اتحفظت');
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => ListView(padding: const EdgeInsets.fromLTRB(16, 4, 16, 32), children: [
        SwitchListTile(
            contentPadding: EdgeInsets.zero, value: enabled, title: const Text('شغّل الدفع بالتحويل'), onChanged: (v) => setState(() => enabled = v)),
        const Text('راجع الرقم كويس: كل العملاء هيحوّلوا عليه.', style: TextStyle(color: kMuted, height: 1.6)),
        const SizedBox(height: 14),
        TextField(
            controller: number,
            keyboardType: TextInputType.phone,
            textDirection: TextDirection.ltr,
            decoration: const InputDecoration(labelText: 'رقم المحفظة', hintText: '01XXXXXXXXX')),
        const SizedBox(height: 12),
        TextField(controller: holder, decoration: const InputDecoration(labelText: 'الاسم المسجّل على المحفظة')),
        const SizedBox(height: 12),
        TextField(
            controller: instaPay,
            autocorrect: false,
            textDirection: TextDirection.ltr,
            decoration: const InputDecoration(labelText: 'عنوان إنستاباي (اختياري)', hintText: 'name@instapay')),
        const SizedBox(height: 20),
        SaveButton(busy: busy, onPressed: save),
      ]);
}

class AiSettingsPage extends StatelessWidget {
  const AiSettingsPage({super.key});
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('المساعد الذكي')),
        body: Loader(autoRefresh: false, load: () => Api.i.get('/settings/ai'), builder: (c, d, _) => _AiForm(d as Map)),
      );
}

class _AiForm extends StatefulWidget {
  final Map s;
  const _AiForm(this.s);
  @override
  State<_AiForm> createState() => _AiFormState();
}

class _AiFormState extends State<_AiForm> {
  final key_ = TextEditingController();
  late final model = TextEditingController(text: '${widget.s['model'] ?? ''}');
  late bool hasKey = widget.s['hasKey'] == true;
  bool busy = false;

  @override
  void dispose() {
    key_.dispose();
    model.dispose();
    super.dispose();
  }

  Future<void> run(Future<void> Function() f, String ok) async {
    setState(() => busy = true);
    await guard(context, f, ok: ok);
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 32), children: [
        const Text('المفتاح بيتخزن مشفّر على السيرفر ومش بيظهر تاني بعد الحفظ.', style: TextStyle(color: kMuted, height: 1.6)),
        const SizedBox(height: 14),
        TextField(
            controller: key_,
            obscureText: true,
            autocorrect: false,
            enableSuggestions: false,
            textDirection: TextDirection.ltr,
            decoration: InputDecoration(labelText: 'مفتاح OpenRouter', hintText: hasKey ? 'محفوظ، سيبه فاضي لو مش هتغيّره' : 'sk-or-v1-...')),
        const SizedBox(height: 12),
        TextField(controller: model, autocorrect: false, textDirection: TextDirection.ltr, decoration: const InputDecoration(labelText: 'الموديل')),
        const SizedBox(height: 20),
        SaveButton(
            busy: busy,
            onPressed: () {
              if (model.text.trim().isEmpty) return toast(context, 'اكتب اسم الموديل');
              run(() async {
                final r = await Api.i.put('/settings/ai',
                    {'modelName': model.text.trim(), if (key_.text.trim().isNotEmpty) 'apiKey': key_.text.trim()}) as Map;
                hasKey = r['hasKey'] == true;
                key_.clear();
              }, 'اتحفظت');
            }),
        if (hasKey) ...[
          const SizedBox(height: 12),
          OutlinedButton(
              onPressed: busy ? null : () => run(() => Api.i.post('/settings/ai/test'), 'المفتاح شغّال'), child: const Text('جرّب المفتاح')),
        ],
      ]);
}
