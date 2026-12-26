import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';
import 'api.dart';
import 'nav.dart';

// نفس ألوان الموقع
const kBrand = Color(0xFFC04C18);
const kBrandSoft = Color(0xFFF9EDE6);
const kInk = Color(0xFF26221F);
const kMuted = Color(0xFF6B635C);
const kLine = Color(0xFFE6E2DB);
const kSoft = Color(0xFFF6F5F1);
const kSoft2 = Color(0xFFEFECE5);
const kGood = Color(0xFF2F7D4F);
const kBad = Color(0xFFB3352A);

ThemeData appTheme() {
  OutlineInputBorder border(Color c, [double w = 1]) =>
      OutlineInputBorder(borderRadius: BorderRadius.circular(14), borderSide: BorderSide(color: c, width: w));
  return ThemeData(
    useMaterial3: true,
    colorScheme: ColorScheme.fromSeed(seedColor: kBrand, primary: kBrand, surface: Colors.white, onSurface: kInk, error: kBad),
    scaffoldBackgroundColor: kSoft,
    appBarTheme: const AppBarTheme(
        backgroundColor: kSoft,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        centerTitle: true,
        foregroundColor: kInk,
        titleTextStyle: TextStyle(color: kInk, fontSize: 20, fontWeight: FontWeight.w800)),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: Colors.white,
      border: border(kLine),
      enabledBorder: border(kLine),
      focusedBorder: border(kBrand, 1.6),
    ),
    filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
            minimumSize: const Size(0, 52), shape: const StadiumBorder(), textStyle: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700))),
    outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
            minimumSize: const Size(0, 48),
            shape: const StadiumBorder(),
            foregroundColor: kInk,
            backgroundColor: Colors.white,
            side: const BorderSide(color: kLine))),
    chipTheme: const ChipThemeData(
        backgroundColor: Colors.white, selectedColor: kInk, side: BorderSide(color: kLine), shape: StadiumBorder(), showCheckmark: false),
    switchTheme: SwitchThemeData(
      thumbColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? Colors.white : null),
      trackColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? kGood : null),
    ),
    navigationBarTheme: const NavigationBarThemeData(
        backgroundColor: Colors.white, surfaceTintColor: Colors.transparent, indicatorColor: kBrandSoft),
    dividerTheme: const DividerThemeData(color: kLine),
  );
}

const statusAr = {
  'Pending': 'قيد المراجعة',
  'Preparing': 'جاري التحضير',
  'OutForDelivery': 'في الطريق',
  'ReadyForPickup': 'جاهز للاستلام',
  'Completed': 'مكتمل',
  'Cancelled': 'ملغي',
};
const deliveryAr = {'Delivery': 'توصيل', 'Pickup': 'استلام من المحل'};
const paymentAr = {
  'None': 'الدفع عند الاستلام',
  'AwaitingTransfer': 'في انتظار التحويل',
  'AwaitingReview': 'تحويل محتاج مراجعة',
  'Confirmed': 'مدفوع',
  'Rejected': 'التحويل ما اتأكدش',
  'Refunded': 'الفلوس رجعت',
};
const roleAr = {'Admin': 'مدير', 'Customer': 'عميل'};

Color statusColor(String s) => switch (s) {
      'Pending' => const Color(0xFF8A6200),
      'Preparing' => const Color(0xFF2E5F8A),
      'OutForDelivery' => const Color(0xFF5B4A8A),
      'ReadyForPickup' => const Color(0xFF1F6F70),
      'Completed' => kGood,
      _ => kBad,
    };

num n(dynamic v) => v is num ? v : (num.tryParse('$v') ?? 0);

/// 10.0 → "10" ، 2.500 → "2.5"
String fmtNum(dynamic v) {
  if (v == null || '$v'.isEmpty) return '';
  final s = n(v).toStringAsFixed(3);
  return s.replaceFirst(RegExp(r'\.?0+$'), '');
}

String money(dynamic v) {
  final parts = fmtNum((n(v) * 100).round() / 100).split('.');
  final whole = parts[0].replaceAllMapped(RegExp(r'(\d)(?=(\d{3})+$)'), (m) => '${m[1]},');
  return '${parts.length > 1 ? '$whole.${parts[1]}' : whole} ج';
}

/// بيقبل الأرقام العربية والفاصلة العربية. بيرجّع null لو مش رقم.
num? parseNum(String s) {
  const ar = '٠١٢٣٤٥٦٧٨٩';
  final t = s.trim().split('').map((c) => ar.contains(c) ? '${ar.indexOf(c)}' : c).join().replaceAll(RegExp('[,،٫]'), '.');
  return num.tryParse(t);
}

String _two(int x) => x.toString().padLeft(2, '0');
String fmtDay(DateTime? d) => d == null ? '' : '${d.year}/${_two(d.month)}/${_two(d.day)}';
String fmtTime(DateTime? d) => d == null ? '' : '${_two(d.hour)}:${_two(d.minute)}';
DateTime? parseDate(dynamic s) => DateTime.tryParse('$s')?.toLocal();
String fmtDate(dynamic s) {
  final d = parseDate(s);
  return d == null ? '' : '${fmtDay(d)}  ${fmtTime(d)}';
}

String ago(dynamic s) {
  final d = parseDate(s);
  if (d == null) return '';
  final m = DateTime.now().difference(d).inMinutes;
  if (m < 1) return 'دلوقتي';
  if (m < 60) return 'من $m دقيقة';
  if (m < 60 * 24) return 'من ${m ~/ 60} ساعة';
  return fmtDate(s);
}

void toast(BuildContext c, String m) => ScaffoldMessenger.of(c)
  ..hideCurrentSnackBar()
  ..showSnackBar(SnackBar(content: Text(m), behavior: SnackBarBehavior.floating));

Future<bool> guard(BuildContext c, Future<void> Function() f, {String? ok}) async {
  try {
    await f();
    if (ok != null && c.mounted) toast(c, ok);
    return true;
  } catch (e) {
    if (c.mounted) toast(c, errMsg(e));
    return false;
  }
}

Future<bool> confirm(BuildContext c, String msg, {String yes = 'تأكيد', bool danger = false}) async {
  final r = await showDialog<bool>(
    context: c,
    builder: (d) => AlertDialog(
      content: Text(msg, style: const TextStyle(fontSize: 16, height: 1.5)),
      actions: [
        TextButton(onPressed: () => Navigator.pop(d, false), child: const Text('رجوع')),
        TextButton(
            onPressed: () => Navigator.pop(d, true),
            style: TextButton.styleFrom(foregroundColor: danger ? kBad : kBrand),
            child: Text(yes)),
      ],
    ),
  );
  return r == true;
}

/// اتصال / واتساب / خريطة
Future<void> openLink(BuildContext c, Uri uri) async {
  var ok = false;
  if (uri.scheme == 'https' || uri.scheme == 'tel') {
    try {
      ok = await launchUrl(uri, mode: LaunchMode.externalApplication);
    } catch (_) {}
  }
  if (!ok && c.mounted) toast(c, 'مفيش تطبيق على الموبايل يفتح ده');
}

class Box extends StatelessWidget {
  final Widget child;
  final VoidCallback? onTap;
  final EdgeInsets padding;
  final Color? color;
  const Box({super.key, required this.child, this.onTap, this.padding = const EdgeInsets.all(14), this.color});
  @override
  Widget build(BuildContext context) => Card(
        elevation: 0,
        color: color ?? Colors.white,
        surfaceTintColor: Colors.transparent,
        margin: const EdgeInsets.only(bottom: 10),
        clipBehavior: Clip.antiAlias,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18), side: const BorderSide(color: kLine)),
        child: InkWell(onTap: onTap, child: Padding(padding: padding, child: child)),
      );
}

class SectionTitle extends StatelessWidget {
  final String text;
  final Widget? trailing;
  const SectionTitle(this.text, {super.key, this.trailing});
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(top: 10, bottom: 8),
        child: Row(children: [
          Expanded(child: Text(text, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 17))),
          if (trailing != null) trailing!,
        ]),
      );
}

class SaveButton extends StatelessWidget {
  final bool busy;
  final VoidCallback onPressed;
  final String label;
  const SaveButton({super.key, required this.busy, required this.onPressed, this.label = 'حفظ'});
  @override
  Widget build(BuildContext context) => SizedBox(
        width: double.infinity,
        child: FilledButton(
          onPressed: busy ? null : onPressed,
          child: busy
              ? const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.4))
              : Text(label),
        ),
      );
}

/// زرار اختيار يوم وساعة، ومعاه زرار مسح لو التاريخ اختياري.
class DateField extends StatelessWidget {
  final String label;
  final DateTime? value;
  final ValueChanged<DateTime?> onChanged;

  /// تاريخ النهاية بيبدأ على آخر دقيقة في اليوم، يعني اليوم كله داخل
  final bool endOfDay;
  const DateField({super.key, required this.label, required this.value, required this.onChanged, this.endOfDay = false});
  @override
  Widget build(BuildContext context) => InkWell(
        borderRadius: BorderRadius.circular(14),
        onTap: () async {
          final old = value;
          final d = await showDatePicker(
              context: context, initialDate: old ?? DateTime.now(), firstDate: DateTime(2020), lastDate: DateTime(2100));
          if (d == null || !context.mounted) return;
          final start = old != null
              ? TimeOfDay.fromDateTime(old)
              : (endOfDay ? const TimeOfDay(hour: 23, minute: 59) : const TimeOfDay(hour: 0, minute: 0));
          final t = await showTimePicker(context: context, initialTime: start, helpText: 'الساعة') ?? start;
          onChanged(DateTime(d.year, d.month, d.day, t.hour, t.minute, endOfDay ? 59 : 0));
        },
        child: InputDecorator(
          isEmpty: value == null,
          decoration: InputDecoration(
            labelText: label,
            suffixIcon: value == null
                ? const Icon(Icons.event_outlined)
                : IconButton(tooltip: 'مسح التاريخ', icon: const Icon(Icons.close), onPressed: () => onChanged(null)),
          ),
          child: value == null ? null : Text('${fmtDay(value)}\n${fmtTime(value)}'),
        ),
      );
}

class SearchBox extends StatefulWidget {
  final String hint;
  final ValueChanged<String> onSearch;
  const SearchBox({super.key, required this.hint, required this.onSearch});
  @override
  State<SearchBox> createState() => _SearchBoxState();
}

class _SearchBoxState extends State<SearchBox> {
  final c = TextEditingController();
  @override
  void dispose() {
    c.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.fromLTRB(16, 4, 16, 8),
        child: TextField(
          controller: c,
          textInputAction: TextInputAction.search,
          onChanged: (_) => setState(() {}),
          onSubmitted: (v) => widget.onSearch(v.trim()),
          decoration: InputDecoration(
            hintText: widget.hint,
            isDense: true,
            prefixIcon: IconButton(tooltip: 'بحث', icon: const Icon(Icons.search), onPressed: () => widget.onSearch(c.text.trim())),
            suffixIcon: c.text.isEmpty
                ? null
                : IconButton(
                    tooltip: 'مسح البحث',
                    icon: const Icon(Icons.close),
                    onPressed: () {
                      setState(c.clear);
                      widget.onSearch('');
                    }),
          ),
        ),
      );
}

/// صف اختيارات بيتحرك بالعرض. المفتاح هو القيمة، والقيمة هي الاسم المعروض.
class ChipsRow extends StatelessWidget {
  final Map<String, String> options;
  final String value;
  final ValueChanged<String> onChanged;
  const ChipsRow({super.key, required this.options, required this.value, required this.onChanged});
  @override
  Widget build(BuildContext context) => SizedBox(
        height: 50,
        child: ListView(scrollDirection: Axis.horizontal, padding: const EdgeInsets.symmetric(horizontal: 12), children: [
          for (final e in options.entries)
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 4),
              child: ChoiceChip(
                label: Text(e.value),
                selected: value == e.key,
                labelStyle: TextStyle(color: value == e.key ? Colors.white : kInk, fontWeight: FontWeight.w600),
                onSelected: (_) => onChanged(e.key),
              ),
            ),
        ]),
      );
}

class StatusChip extends StatelessWidget {
  final String status;
  const StatusChip(this.status, {super.key});
  @override
  Widget build(BuildContext context) {
    final c = statusColor(status);
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 5),
      decoration: BoxDecoration(color: c.withAlpha(26), borderRadius: BorderRadius.circular(20)),
      child: Text(statusAr[status] ?? status, style: TextStyle(color: c, fontSize: 13, fontWeight: FontWeight.bold)),
    );
  }
}

class ImgThumb extends StatelessWidget {
  final String? url;
  final double size;
  const ImgThumb(this.url, {super.key, this.size = 60});
  @override
  Widget build(BuildContext context) {
    final empty = Container(color: kSoft2, child: const Icon(Icons.image_outlined, color: kMuted));
    return ClipRRect(
      borderRadius: BorderRadius.circular(14),
      child: SizedBox(
        width: size,
        height: size,
        child: (url == null || url!.isEmpty)
            ? empty
            : Image.network(url!, fit: BoxFit.cover, cacheWidth: (size * 3).toInt(), errorBuilder: (_, __, ___) => empty),
      ),
    );
  }
}

class ErrorRetry extends StatelessWidget {
  final String msg;
  final VoidCallback onRetry;
  const ErrorRetry(this.msg, this.onRetry, {super.key});
  @override
  Widget build(BuildContext context) => Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(mainAxisSize: MainAxisSize.min, children: [
            const Icon(Icons.cloud_off_outlined, size: 48, color: kMuted),
            const SizedBox(height: 12),
            Text(msg, textAlign: TextAlign.center),
            const SizedBox(height: 16),
            FilledButton(onPressed: onRetry, child: const Text('إعادة المحاولة')),
          ]),
        ),
      );
}

/// يجيب بيانات ويعرضها. التحديث بعد أول مرة بيحصل من غير ما الشاشة تختفي.
class Loader extends StatefulWidget {
  final Future<dynamic> Function() load;
  final Widget Function(BuildContext, dynamic, Future<void> Function()) builder;

  /// false لشاشات التعديل: مينفعش تتحدّث والمستخدم بيكتب
  final bool autoRefresh;
  const Loader({super.key, required this.load, required this.builder, this.autoRefresh = true});
  @override
  State<Loader> createState() => _LoaderState();
}

class _LoaderState extends State<Loader> {
  dynamic data;
  Object? error;
  bool ready = false;
  int _seq = 0;

  @override
  void initState() {
    super.initState();
    if (widget.autoRefresh) live.addListener(reload);
    reload();
  }

  @override
  void dispose() {
    live.removeListener(reload);
    super.dispose();
  }

  Future<void> reload() async {
    final seq = ++_seq;
    if (error != null) setState(() => error = null);
    try {
      final d = await widget.load();
      if (!mounted || seq != _seq) return;
      setState(() {
        data = d;
        ready = true;
      });
    } catch (e) {
      if (!mounted || seq != _seq) return;
      if (ready) {
        toast(context, errMsg(e));
      } else {
        setState(() => error = e);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    if (ready) return widget.builder(context, data, reload);
    if (error != null) return ErrorRetry(errMsg(error!), reload);
    return const Center(child: CircularProgressIndicator());
  }
}

/// قائمة بصفحات (تحميل تلقائي عند النزول)
class PagedView extends StatefulWidget {
  final String path;
  final Map<String, dynamic> params;
  final String emptyText;
  final Widget Function(BuildContext, Map<String, dynamic>) builder;
  const PagedView({super.key, required this.path, this.params = const {}, this.emptyText = 'لا توجد بيانات', required this.builder});
  @override
  State<PagedView> createState() => PagedViewState();
}

class PagedViewState extends State<PagedView> {
  static const _size = 20;
  final items = <Map<String, dynamic>>[];
  int total = 0, _seq = 0;
  bool loading = false;
  String? error;
  final sc = ScrollController();

  bool get _more => items.length < total;

  @override
  void initState() {
    super.initState();
    live.addListener(refresh);
    sc.addListener(() {
      if (sc.position.pixels > sc.position.maxScrollExtent - 300 && _more && !loading && error == null) _load(append: true);
    });
    _load();
  }

  @override
  void didUpdateWidget(PagedView old) {
    super.didUpdateWidget(old);
    if ('${old.params}' != '${widget.params}' || old.path != widget.path) {
      items.clear();
      _load();
    }
  }

  @override
  void dispose() {
    live.removeListener(refresh);
    sc.dispose();
    super.dispose();
  }

  /// بيحدّث كل اللي ظاهر (مش أول صفحة بس) علشان مكان النزول مايضيعش.
  Future<void> refresh() => _load();

  Future<void> _load({bool append = false}) async {
    final seq = ++_seq;
    setState(() {
      loading = true;
      error = null;
    });
    try {
      final q = <String, dynamic>{};
      widget.params.forEach((k, v) {
        if ('$v'.isNotEmpty) q[k] = v;
      });
      final fresh = <Map<String, dynamic>>[];
      final first = append ? items.length ~/ _size + 1 : 1;
      final last = append ? first : (items.length / _size).ceil().clamp(1, 5);
      var count = 0;
      for (var p = first; p <= last; p++) {
        final r = await Api.i.get(widget.path, {...q, 'page': p, 'pageSize': _size}) as Map;
        count = n(r['totalCount']).toInt();
        final list = (r['items'] as List).map((e) => Map<String, dynamic>.from(e as Map)).toList();
        fresh.addAll(list);
        if (list.length < _size) break;
      }
      if (!mounted || seq != _seq) return;
      setState(() {
        if (!append) items.clear();
        // طلب جديد وصل أثناء النزول بيزق القائمة: متكررش نفس العنصر
        final seen = items.map((e) => e['id']).toSet();
        final before = items.length;
        items.addAll(fresh.where((e) => seen.add(e['id'])));
        // صفحة مفيهاش جديد = وصلنا للآخر
        total = append && items.length == before ? before : count;
        loading = false;
      });
    } catch (e) {
      if (!mounted || seq != _seq) return;
      setState(() {
        loading = false;
        error = errMsg(e);
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    if (items.isEmpty) {
      if (loading) return const Center(child: CircularProgressIndicator());
      if (error != null) return ErrorRetry(error!, refresh);
      return RefreshIndicator(
        onRefresh: refresh,
        child: ListView(children: [
          const SizedBox(height: 140),
          const Icon(Icons.inbox_outlined, size: 48, color: kMuted),
          const SizedBox(height: 10),
          Center(child: Text(widget.emptyText, style: const TextStyle(color: kMuted, fontSize: 16))),
        ]),
      );
    }
    final extra = (_more || error != null) ? 1 : 0;
    return RefreshIndicator(
      onRefresh: refresh,
      child: ListView.builder(
        controller: sc,
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 90),
        itemCount: items.length + extra,
        itemBuilder: (c, i) {
          if (i < items.length) return widget.builder(c, items[i]);
          if (error != null) return TextButton(onPressed: () => _load(append: true), child: Text('$error\nإعادة المحاولة', textAlign: TextAlign.center));
          return const Padding(padding: EdgeInsets.all(16), child: Center(child: CircularProgressIndicator()));
        },
      ),
    );
  }
}
