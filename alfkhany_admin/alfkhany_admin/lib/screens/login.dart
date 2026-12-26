import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import '../api.dart';
import '../ui.dart';
import 'home.dart';

class LoginPage extends StatefulWidget {
  final String? message;
  const LoginPage({super.key, this.message});
  @override
  State<LoginPage> createState() => _LoginPageState();
}

class _LoginPageState extends State<LoginPage> {
  final login = TextEditingController(text: Api.i.savedLogin);
  final pass = TextEditingController();
  bool busy = false, hide = true;
  late String? error = widget.message;

  @override
  void dispose() {
    login.dispose();
    pass.dispose();
    super.dispose();
  }

  Future<void> go() async {
    if (busy) return;
    if (login.text.trim().isEmpty || pass.text.isEmpty) {
      return setState(() => error = 'اكتب اسم المستخدم وكلمة المرور');
    }
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await Api.i.login(login.text, pass.text);
      TextInput.finishAutofillContext(); // مدير كلمات المرور في الموبايل يعرض الحفظ
      if (mounted) Navigator.pushReplacement(context, MaterialPageRoute(builder: (_) => const HomePage()));
    } catch (e) {
      if (mounted) {
        setState(() {
          busy = false;
          error = errMsg(e);
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        body: SafeArea(
          child: Center(
            child: SingleChildScrollView(
              padding: const EdgeInsets.all(24),
              child: ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 420),
                child: AutofillGroup(
                  child: Column(children: [
                    ClipRRect(
                        borderRadius: BorderRadius.circular(28),
                        child: Image.asset('assets/icon/app_icon.png', width: 112, height: 112)),
                    const SizedBox(height: 18),
                    const Text.rich(
                      TextSpan(children: [TextSpan(text: 'فكهاني '), TextSpan(text: 'العبد', style: TextStyle(color: kBrand))]),
                      style: TextStyle(fontSize: 32, fontWeight: FontWeight.w900, color: kInk),
                    ),
                    const Text('إدارة المتجر', style: TextStyle(color: kMuted, fontSize: 16)),
                    const SizedBox(height: 28),
                    if (error != null)
                      Container(
                        width: double.infinity,
                        margin: const EdgeInsets.only(bottom: 14),
                        padding: const EdgeInsets.all(12),
                        decoration: BoxDecoration(color: kBad.withAlpha(20), borderRadius: BorderRadius.circular(14)),
                        child: Text(error!, style: const TextStyle(color: kBad, fontWeight: FontWeight.w600)),
                      ),
                    TextField(
                        controller: login,
                        autofillHints: const [AutofillHints.username],
                        textInputAction: TextInputAction.next,
                        autocorrect: false,
                        decoration: const InputDecoration(labelText: 'اسم المستخدم أو البريد', prefixIcon: Icon(Icons.person_outline))),
                    const SizedBox(height: 12),
                    TextField(
                        controller: pass,
                        autofillHints: const [AutofillHints.password],
                        obscureText: hide,
                        textDirection: TextDirection.ltr,
                        textInputAction: TextInputAction.done,
                        onSubmitted: (_) => go(),
                        decoration: InputDecoration(
                            labelText: 'كلمة المرور',
                            prefixIcon: const Icon(Icons.lock_outline),
                            suffixIcon: IconButton(
                                tooltip: hide ? 'إظهار كلمة المرور' : 'إخفاء كلمة المرور',
                                icon: Icon(hide ? Icons.visibility_outlined : Icons.visibility_off_outlined),
                                onPressed: () => setState(() => hide = !hide)))),
                    const SizedBox(height: 20),
                    SaveButton(busy: busy, onPressed: go, label: 'تسجيل الدخول'),
                  ]),
                ),
              ),
            ),
          ),
        ),
      );
}
