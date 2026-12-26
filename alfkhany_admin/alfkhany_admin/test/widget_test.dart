import 'package:alfkhany_admin/nav.dart';
import 'package:alfkhany_admin/screens/orders.dart';
import 'package:alfkhany_admin/ui.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('numbers from the server lose their padding', () {
    expect(fmtNum(10.0), '10');
    expect(fmtNum('2.500'), '2.5');
    expect(fmtNum(100), '100');
    expect(fmtNum(0), '0');
    expect(fmtNum(null), '');
    expect(money(1234.5), '1,234.5 ج');
    expect(money(20), '20 ج');
  });

  test('Arabic digits and separators are accepted', () {
    expect(parseNum('١٢٫٥'), 12.5);
    expect(parseNum(' 7,25 '), 7.25);
    expect(parseNum('abc'), isNull);
    expect(parseNum(''), isNull);
  });

  test('order steps follow the delivery type', () {
    expect(nextStep({'deliveryType': 'Pickup', 'status': 'Preparing'}), 'ReadyForPickup');
    expect(nextStep({'deliveryType': 'Delivery', 'status': 'Preparing'}), 'OutForDelivery');
    expect(nextStep({'deliveryType': 'Delivery', 'status': 'Completed'}), isNull);
    expect(nextStep({'deliveryType': 'Delivery', 'status': 'Cancelled'}), isNull);
  });

  test('an order only moves forward', () {
    expect(laterSteps({'deliveryType': 'Pickup', 'status': 'Pending'}), ['Preparing', 'ReadyForPickup', 'Completed']);
    expect(laterSteps({'deliveryType': 'Delivery', 'status': 'Completed'}), isEmpty);
    expect(laterSteps({'deliveryType': 'Delivery', 'status': 'Cancelled'}), isEmpty);
  });

  test('a transfer must be confirmed before the next step', () {
    expect(nextStep({'deliveryType': 'Pickup', 'status': 'Pending', 'paymentMethod': 'Wallet', 'paymentStatus': 'AwaitingReview'}), isNull);
    expect(nextStep({'deliveryType': 'Pickup', 'status': 'Pending', 'payment': {'method': 'Wallet', 'status': 'Confirmed'}}), 'Preparing');
    expect(nextStep({'deliveryType': 'Pickup', 'status': 'Pending', 'paymentMethod': 'Cash', 'paymentStatus': 'None'}), 'Preparing');
  });

  test('a notification leads to its order', () {
    expect(orderIdFromUrl('/Admin/OrderDetails/45'), 45);
    expect(orderIdFromUrl('/Admin/Users'), isNull);
    expect(orderIdFromUrl(null), isNull);
  });

  testWidgets('order tile shows the next action', (t) async {
    await t.pumpWidget(MaterialApp(
      theme: appTheme(),
      home: Directionality(
        textDirection: TextDirection.rtl,
        child: Scaffold(
          body: OrderTile(const {'id': 7, 'customerName': 'سارة', 'status': 'Pending', 'deliveryType': 'Delivery', 'total': 81.0}),
        ),
      ),
    ));
    expect(find.text('سارة'), findsOneWidget);
    expect(find.text('ابدأ التحضير'), findsOneWidget);
    expect(find.text('81 ج'), findsOneWidget);
  });
}
