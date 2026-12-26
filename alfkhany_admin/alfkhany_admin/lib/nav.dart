import 'package:flutter/material.dart';
import 'screens/orders.dart';

final navKey = GlobalKey<NavigatorState>();

/// بيزيد كل ما حاجة تتغيّر (طلب جديد، تعديل، رجوع للتطبيق): الشاشات المفتوحة بتتحدّث لوحدها من غير ما تضيع مكانك.
final live = ValueNotifier<int>(0);
void refreshAll() => live.value++;

/// عدد الإشعارات غير المقروءة (الجرس).
final unread = ValueNotifier<int>(0);

int? orderIdFromUrl(String? url) {
  final m = RegExp(r'/OrderDetails/(\d+)', caseSensitive: false).firstMatch(url ?? '');
  return m == null ? null : int.parse(m.group(1)!);
}

void openOrder(int id) =>
    navKey.currentState?.push(MaterialPageRoute(builder: (_) => OrderDetailPage(id)));
