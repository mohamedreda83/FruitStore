import 'package:flutter/material.dart';
import '../api.dart';
import '../nav.dart';
import '../ui.dart';
import 'user_roles.dart';

class UsersPage extends StatefulWidget {
  const UsersPage({super.key});
  @override
  State<UsersPage> createState() => _UsersPageState();
}

class _UsersPageState extends State<UsersPage> {
  String search = '';

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('العملاء والمديرين')),
        body: Column(children: [
          SearchBox(hint: 'الاسم أو البريد أو الموبايل', onSearch: (v) => setState(() => search = v)),
          Expanded(
            child: PagedView(
              path: '/users',
              params: {'search': search},
              emptyText: 'مفيش مستخدمين',
              builder: (ctx, u) {
                final name = _name(u);
                final admin = _roles(u).contains('Admin');
                return Box(
                  onTap: () => Navigator.push(ctx, MaterialPageRoute(builder: (_) => UserPage(u))),
                  child: Row(children: [
                    CircleAvatar(
                        backgroundColor: admin ? kBrandSoft : kSoft2,
                        child: Text(name.isEmpty ? '?' : name.characters.first,
                            style: TextStyle(color: admin ? kBrand : kInk, fontWeight: FontWeight.bold))),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(name, style: const TextStyle(fontWeight: FontWeight.w700)),
                        Text('${u['phoneNumber'] ?? u['email'] ?? ''}', style: const TextStyle(color: kMuted, fontSize: 13)),
                      ]),
                    ),
                    if (u['isLocked'] == true)
                      const Text('محظور', style: TextStyle(color: kBad, fontWeight: FontWeight.w700))
                    else if (admin)
                      const Text('مدير', style: TextStyle(color: kBrand, fontWeight: FontWeight.w700)),
                    const Icon(Icons.chevron_right, color: kMuted),
                  ]),
                );
              },
            ),
          ),
        ]),
      );
}

String _name(Map u) {
  final s = '${u['fullName'] ?? ''}'.trim();
  return s.isEmpty ? '${u['email'] ?? u['userName'] ?? ''}' : s;
}

List<String> _roles(Map u) => ((u['roles'] as List?) ?? []).map((e) => '$e').toList();

class UserPage extends StatefulWidget {
  final Map<String, dynamic> user;
  const UserPage(this.user, {super.key});
  @override
  State<UserPage> createState() => _UserPageState();
}

class _UserPageState extends State<UserPage> {
  late Map<String, dynamic> u = widget.user;
  late final first = TextEditingController(text: '${u['firstName'] ?? ''}');
  late final last = TextEditingController(text: '${u['lastName'] ?? ''}');
  late final email = TextEditingController(text: '${u['email'] ?? ''}');
  late final phone = TextEditingController(text: '${u['phoneNumber'] ?? ''}');
  bool busy = false;

  bool get isSelf => u['id'] == Api.i.userId;

  @override
  void dispose() {
    first.dispose();
    last.dispose();
    email.dispose();
    phone.dispose();
    super.dispose();
  }

  void _updated(dynamic r) {
    if (r is Map && mounted) setState(() => u = Map<String, dynamic>.from(r));
    refreshAll();
  }

  Future<void> save() async {
    if (first.text.trim().isEmpty || email.text.trim().isEmpty) return toast(context, 'الاسم الأول والبريد مطلوبين');
    setState(() => busy = true);
    await guard(context, () async {
      _updated(await Api.i.put('/users/${u['id']}', {
        'firstName': first.text.trim(),
        'lastName': last.text.trim(),
        'email': email.text.trim(),
        'phoneNumber': phone.text.trim(),
      }));
    }, ok: 'تم الحفظ');
    if (mounted) setState(() => busy = false);
  }

  Future<void> toggleLock() async {
    final locked = u['isLocked'] == true;
    if (!await confirm(context, locked ? 'فك الحظر عن ${_name(u)}؟' : 'حظر ${_name(u)}؟\nمش هيقدر يدخل حسابه لحد ما تفك الحظر.',
        yes: locked ? 'فك الحظر' : 'حظر', danger: !locked)) {
      return;
    }
    if (!mounted) return;
    await guard(context, () async => _updated(await Api.i.post('/users/${u['id']}/toggle-lock')), ok: locked ? 'تم فك الحظر' : 'تم الحظر');
  }

  Future<void> roles() async {
    final r = await showRolesDialog(context, api: RolesApi(Api.i.dio), userId: '${u['id']}', userName: _name(u), currentRoles: _roles(u));
    if (r == null || !mounted) return;
    _updated({...u, 'roles': r});
    toast(context, 'تم تحديث الصلاحيات');
  }

  @override
  Widget build(BuildContext context) {
    final locked = u['isLocked'] == true;
    final tel = '${u['phoneNumber'] ?? ''}'.replaceAll(RegExp(r'[^\d+]'), '');
    return Scaffold(
      appBar: AppBar(title: Text(_name(u)), actions: [
        if (tel.isNotEmpty)
          IconButton(tooltip: 'اتصال', icon: const Icon(Icons.call_outlined), onPressed: () => openLink(context, Uri(scheme: 'tel', path: tel))),
      ]),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        Row(children: [
          Expanded(child: TextField(controller: first, decoration: const InputDecoration(labelText: 'الاسم الأول *'))),
          const SizedBox(width: 10),
          Expanded(child: TextField(controller: last, decoration: const InputDecoration(labelText: 'اسم العائلة'))),
        ]),
        const SizedBox(height: 12),
        TextField(
            controller: email,
            textDirection: TextDirection.ltr,
            keyboardType: TextInputType.emailAddress,
            decoration: const InputDecoration(labelText: 'البريد الإلكتروني *')),
        const SizedBox(height: 12),
        TextField(
            controller: phone,
            textDirection: TextDirection.ltr,
            keyboardType: TextInputType.phone,
            decoration: const InputDecoration(labelText: 'رقم الموبايل')),
        const SizedBox(height: 16),
        SaveButton(busy: busy, onPressed: save),
        const SizedBox(height: 8),
        if ('${u['userName'] ?? ''}'.isNotEmpty && u['userName'] != u['email']) Text('اسم الدخول: ${u['userName']}', style: const TextStyle(color: kMuted)),
        Text('مسجّل من ${fmtDate(u['createdAt'])}', style: const TextStyle(color: kMuted)),
        const SectionTitle('الصلاحيات'),
        if (isSelf)
          const Text('ده حسابك إنت، فمينفعش تحظره أو تغيّر صلاحياته من هنا.', style: TextStyle(color: kMuted))
        else ...[
          Box(
            onTap: roles,
            child: Row(children: [
              const Icon(Icons.admin_panel_settings_outlined, color: kBrand),
              const SizedBox(width: 12),
              Expanded(child: Text('الدور: ${_roles(u).map((r) => roleAr[r] ?? r).join('، ')}', style: const TextStyle(fontWeight: FontWeight.w600))),
              const Icon(Icons.chevron_right, color: kMuted),
            ]),
          ),
          Box(
            onTap: toggleLock,
            child: Row(children: [
              Icon(locked ? Icons.lock_open : Icons.block, color: locked ? kGood : kBad),
              const SizedBox(width: 12),
              Text(locked ? 'فك الحظر' : 'حظر المستخدم', style: TextStyle(fontWeight: FontWeight.w600, color: locked ? kGood : kBad)),
            ]),
          ),
        ],
      ]),
    );
  }
}
