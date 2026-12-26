import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import '../ui.dart';

/// استدعاءات الـ API الجديدة للأدوار (شوف ADMIN_API_FLUTTER_additions.md)
class RolesApi {
  final Dio dio;
  RolesApi(this.dio);

  Future<List<String>> getRoles() async {
    final r = await dio.get('/roles');
    return (r.data as List).cast<String>();
  }

  /// بتستبدل أدوار اليوزر بالقائمة الجديدة، وبترجّع الأدوار بعد التعديل.
  Future<List<String>> setUserRoles(Object userId, List<String> roles) async {
    final r = await dio.put('/users/$userId/roles', data: {'roles': roles});
    return (r.data['roles'] as List).cast<String>();
  }
}

/// بتفتح ديالوج فيه كل الأدوار كـ checkboxes. بترجّع الأدوار الجديدة
/// بعد ما يتحفظوا على السيرفر، أو null لو اتلغى.
Future<List<String>?> showRolesDialog(
  BuildContext context, {
  required RolesApi api,
  required Object userId,
  required String userName,
  required List<String> currentRoles,
}) {
  return showDialog<List<String>>(
    context: context,
    builder: (_) => _RolesDialog(
      api: api,
      userId: userId,
      userName: userName,
      currentRoles: currentRoles,
    ),
  );
}

class _RolesDialog extends StatefulWidget {
  final RolesApi api;
  final Object userId;
  final String userName;
  final List<String> currentRoles;

  const _RolesDialog({
    required this.api,
    required this.userId,
    required this.userName,
    required this.currentRoles,
  });

  @override
  State<_RolesDialog> createState() => _RolesDialogState();
}

class _RolesDialogState extends State<_RolesDialog> {
  late final Set<String> _selected = {...widget.currentRoles};
  List<String>? _all;
  bool _saving = false;
  String? _error;

  @override
  void initState() {
    super.initState();
    widget.api.getRoles().then((v) {
      if (mounted) setState(() => _all = v);
    }).catchError((_) {
      if (mounted) setState(() => _error = 'تعذر تحميل الأدوار');
    });
  }

  String _messageFrom(Object e) {
    if (e is DioException) {
      final data = e.response?.data;
      if (data is Map && data['title'] is String) return data['title'] as String;
      if (e.response?.statusCode == 403) return 'مش مسموحلك تعمل ده';
    }
    return 'حصل خطأ، حاول تاني';
  }

  Future<void> _save() async {
    setState(() {
      _saving = true;
      _error = null;
    });
    try {
      final updated = await widget.api.setUserRoles(widget.userId, _selected.toList());
      if (mounted) Navigator.pop(context, updated);
    } catch (e) {
      if (mounted) {
        setState(() {
          _saving = false;
          _error = _messageFrom(e);
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: Text('أدوار ${widget.userName}'),
      content: _all == null
          ? SizedBox(
              height: 80,
              child: Center(
                child: _error != null ? Text(_error!) : const CircularProgressIndicator(),
              ),
            )
          : Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                for (final role in _all!)
                  CheckboxListTile(
                    value: _selected.contains(role),
                    title: Text(roleAr[role] ?? role),
                    onChanged: _saving
                        ? null
                        : (v) => setState(() {
                              v == true ? _selected.add(role) : _selected.remove(role);
                            }),
                  ),
                if (_error != null)
                  Padding(
                    padding: const EdgeInsets.only(top: 8),
                    child: Text(_error!, style: const TextStyle(color: kBad)),
                  ),
              ],
            ),
      actions: [
        TextButton(
          onPressed: _saving ? null : () => Navigator.pop(context),
          child: const Text('إلغاء'),
        ),
        FilledButton(
          onPressed: (_all == null || _saving) ? null : _save,
          child: _saving
              ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2))
              : const Text('حفظ'),
        ),
      ],
    );
  }
}

// الاستخدام في شاشة المستخدمين (مثلاً من زرار على كل يوزر):
//
//   final updated = await showRolesDialog(
//     context,
//     api: RolesApi(dio),
//     userId: user['id'],
//     userName: user['fullName'],
//     currentRoles: (user['roles'] as List).cast<String>(),
//   );
//   if (updated != null) setState(() => user['roles'] = updated);
