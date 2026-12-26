import 'dart:io';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';
import '../api.dart';
import '../ui.dart';

class SettingsPage extends StatelessWidget {
  const SettingsPage({super.key});
  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('إعدادات المتجر')),
        body: Loader(autoRefresh: false, load: () => Api.i.get('/settings'), builder: (c, d, _) => _Form(Map<String, dynamic>.from(d as Map))),
      );
}

class _Form extends StatefulWidget {
  final Map<String, dynamic> s;
  const _Form(this.s);
  @override
  State<_Form> createState() => _FormState();
}

class _FormState extends State<_Form> {
  Map<String, dynamic> get s => widget.s;
  late final site = TextEditingController(text: '${s['siteName'] ?? ''}');
  late final slogan = TextEditingController(text: '${s['slogan'] ?? ''}');
  late final fee = TextEditingController(text: fmtNum(s['shippingFee'] ?? 0));
  late final welcomePct = TextEditingController(text: fmtNum(s['welcomeDiscountPercent'] ?? 10));
  late final email = TextEditingController(text: '${s['contactEmail'] ?? ''}');
  late final phone = TextEditingController(text: '${s['contactPhone'] ?? ''}');
  late final address = TextEditingController(text: '${s['address'] ?? ''}');
  late final google = TextEditingController(text: '${s['googleVerification'] ?? ''}');
  late bool welcome = s['welcomeDiscountEnabled'] == true;
  late bool free = s['freeDeliveryEnabled'] == true;
  late DateTime? freeStart = parseDate(s['freeDeliveryStart']);
  late DateTime? freeEnd = parseDate(s['freeDeliveryEnd']);
  late String logoUrl = '${s['logoUrl'] ?? ''}';
  bool removeLogo = false;
  XFile? logo;
  bool busy = false;

  @override
  void dispose() {
    for (final c in [site, slogan, fee, welcomePct, email, phone, address, google]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> pickLogo() async {
    final x = await ImagePicker().pickImage(source: ImageSource.gallery, imageQuality: 90, maxWidth: 800);
    if (x != null && mounted) {
      setState(() {
        logo = x;
        removeLogo = false;
      });
    }
  }

  Future<void> save() async {
    if (site.text.trim().isEmpty) return toast(context, 'اكتب اسم الموقع');
    final wp = parseNum(welcomePct.text);
    if (welcome && (wp == null || wp < 1 || wp > 100)) return toast(context, 'نسبة خصم أول طلب من 1 إلى 100');
    final fe = parseNum(fee.text);
    if (fe == null || fe < 0) return toast(context, 'اكتب رسوم التوصيل بشكل صحيح');
    if (free && freeStart != null && freeEnd != null && !freeEnd!.isAfter(freeStart!)) {
      return toast(context, 'نهاية التوصيل المجاني لازم تكون بعد البداية');
    }
    setState(() => busy = true);
    final ok = await guard(context, () async {
      final f = FormData.fromMap({
        'SiteName': site.text.trim(),
        'Slogan': slogan.text.trim(),
        'ShippingFee': '$fe',
        'WelcomeDiscountEnabled': '$welcome',
        'WelcomeDiscountPercent': (wp != null && wp >= 1 && wp <= 100) ? '$wp' : '10',
        'ContactEmail': email.text.trim(),
        'ContactPhone': phone.text.trim(),
        'Address': address.text.trim(),
        'GoogleVerification': google.text.trim(),
        'FreeDeliveryEnabled': '$free',
        if (freeStart != null) 'FreeDeliveryStart': freeStart!.toUtc().toIso8601String(),
        if (freeEnd != null) 'FreeDeliveryEnd': freeEnd!.toUtc().toIso8601String(),
        'RemoveLogo': '$removeLogo',
      });
      if (logo != null) f.files.add(MapEntry('LogoFile', await MultipartFile.fromFile(logo!.path, filename: logo!.name)));
      await Api.i.put('/settings', f);
    }, ok: 'تم حفظ الإعدادات');
    if (!mounted) return;
    setState(() => busy = false);
    if (ok) Navigator.pop(context);
  }

  @override
  Widget build(BuildContext context) {
    const gap = SizedBox(height: 12);
    final hasLogo = logo != null || (logoUrl.isNotEmpty && !removeLogo);
    return ListView(padding: const EdgeInsets.fromLTRB(16, 4, 16, 32), children: [
      const SectionTitle('المتجر'),
      Row(children: [
        ClipRRect(
          borderRadius: BorderRadius.circular(18),
          child: logo != null
              ? Image.file(File(logo!.path), width: 76, height: 76, fit: BoxFit.contain)
              : hasLogo
                  ? ImgThumb(logoUrl, size: 76)
                  : Image.asset('assets/icon/app_icon.png', width: 76, height: 76),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            OutlinedButton(onPressed: pickLogo, child: const Text('تغيير اللوجو')),
            if (hasLogo)
              TextButton(
                  onPressed: () => setState(() {
                        logo = null;
                        removeLogo = true;
                      }),
                  child: const Text('رجوع للوجو الأساسي')),
          ]),
        ),
      ]),
      gap,
      TextField(controller: site, decoration: const InputDecoration(labelText: 'اسم الموقع *')),
      gap,
      TextField(controller: slogan, decoration: const InputDecoration(labelText: 'الجملة التعريفية')),
      const SectionTitle('التوصيل'),
      TextField(
          controller: fee,
          keyboardType: const TextInputType.numberWithOptions(decimal: true),
          decoration: const InputDecoration(labelText: 'رسوم التوصيل', suffixText: 'ج')),
      SwitchListTile(
          contentPadding: EdgeInsets.zero,
          value: free,
          title: const Text('توصيل مجاني لكل العملاء'),
          subtitle: Text(s['freeDeliveryActiveNow'] == true ? 'شغّال دلوقتي' : 'عرض لفترة محددة'),
          onChanged: (v) => setState(() => free = v)),
      if (free) ...[
        Row(children: [
          Expanded(child: DateField(label: 'من', value: freeStart, onChanged: (d) => setState(() => freeStart = d))),
          const SizedBox(width: 10),
          Expanded(child: DateField(label: 'لحد', value: freeEnd, endOfDay: true, onChanged: (d) => setState(() => freeEnd = d))),
        ]),
        const Padding(
            padding: EdgeInsets.only(top: 6), child: Text('من غير تواريخ يفضل شغّال لحد ما توقفه.', style: TextStyle(color: kMuted, fontSize: 13))),
      ],
      const SectionTitle('العروض'),
      SwitchListTile(contentPadding: EdgeInsets.zero, value: welcome, title: const Text('خصم على أول طلب'), onChanged: (v) => setState(() => welcome = v)),
      if (welcome)
        TextField(
            controller: welcomePct,
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            decoration: const InputDecoration(labelText: 'نسبة الخصم', suffixText: '%')),
      const SectionTitle('التواصل'),
      TextField(
          controller: phone,
          textDirection: TextDirection.ltr,
          keyboardType: TextInputType.phone,
          decoration: const InputDecoration(labelText: 'رقم المحل')),
      gap,
      TextField(
          controller: email,
          textDirection: TextDirection.ltr,
          keyboardType: TextInputType.emailAddress,
          decoration: const InputDecoration(labelText: 'البريد')),
      gap,
      TextField(controller: address, maxLines: 2, decoration: const InputDecoration(labelText: 'العنوان')),
      const SectionTitle('الظهور في جوجل'),
      TextField(
          controller: google,
          textDirection: TextDirection.ltr,
          autocorrect: false,
          decoration: const InputDecoration(labelText: 'كود التحقق من Search Console', helperText: 'الصق سطر HTML tag زي ما هو')),
      const SizedBox(height: 20),
      SaveButton(busy: busy, onPressed: save),
    ]);
  }
}
