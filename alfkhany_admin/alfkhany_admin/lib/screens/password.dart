import 'package:flutter/material.dart';
import '../api.dart';
import '../ui.dart';

class PasswordPage extends StatefulWidget {
  const PasswordPage({super.key});
  @override
  State<PasswordPage> createState() => _PasswordPageState();
}

class _PasswordPageState extends State<PasswordPage> {
  final cur = TextEditingController(), nw = TextEditingController(), conf = TextEditingController();
  bool busy = false;

  @override
  void dispose() {
    cur.dispose();
    nw.dispose();
    conf.dispose();
    super.dispose();
  }

  Future<void> save() async {
    if (cur.text.isEmpty || nw.text.isEmpty) return toast(context, 'اكتب كلمة المرور الحالية والجديدة');
    if (nw.text.length < 8) return toast(context, 'كلمة المرور الجديدة 8 أحرف على الأقل');
    if (nw.text != conf.text) return toast(context, 'كلمتا المرور غير متطابقتين');
    setState(() => busy = true);
    final ok = await guard(context, () async {
      final r = await Api.i.post('/auth/change-password', {
        'currentPassword': cur.text,
        'newPassword': nw.text,
        'confirmNewPassword': conf.text,
      });
      await Api.i.saveAuth(r as Map);
    }, ok: 'تم تغيير كلمة المرور');
    if (!mounted) return;
    setState(() => busy = false);
    if (ok) Navigator.pop(context);
  }

  Widget f(TextEditingController c, String l, {String? helper}) => Padding(
        padding: const EdgeInsets.only(bottom: 12),
        child: TextField(
            controller: c, obscureText: true, textDirection: TextDirection.ltr, decoration: InputDecoration(labelText: l, helperText: helper)),
      );

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('تغيير كلمة المرور')),
        body: ListView(padding: const EdgeInsets.all(16), children: [
          f(cur, 'كلمة المرور الحالية'),
          f(nw, 'كلمة المرور الجديدة', helper: '8 أحرف على الأقل: حرف كبير وحرف صغير ورقم'),
          f(conf, 'تأكيد كلمة المرور الجديدة'),
          const Text('أي موبايل تاني مسجّل بنفس الحساب هيخرج لوحده.', style: TextStyle(color: kMuted)),
          const SizedBox(height: 16),
          SaveButton(busy: busy, onPressed: save),
        ]),
      );
}
