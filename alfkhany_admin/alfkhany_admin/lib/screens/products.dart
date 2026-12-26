import 'dart:io';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';
import '../api.dart';
import '../nav.dart';
import '../ui.dart';
import 'camera_page.dart';
import 'image_preview.dart';

/// بيفتح شاشة تعديل المنتج بأحدث بياناته من السيرفر.
void openProduct(BuildContext context, dynamic id) => Navigator.push(
    context,
    MaterialPageRoute(
        builder: (_) => Loader(
              autoRefresh: false,
              load: () => Api.i.get('/products/$id'),
              builder: (c, d, _) => ProductFormPage(product: Map<String, dynamic>.from(d as Map)),
            )));

/// كل بيانات المنتج زي ما السيرفر عايزها، علشان التعديل السريع مايمسحش حاجة.
Map<String, String> productFields(Map p) => {
      'Name': '${p['name']}',
      'Description': '${p['description'] ?? ''}',
      'Price': '${p['price']}',
      'StockQuantity': '${p['stockQuantity']}',
      'Unit': '${p['unit'] ?? ''}',
      'Category': '${p['category'] ?? ''}',
      'IsActive': '${p['isActive'] == true}',
      'OfferPrice': '${p['offerPrice'] ?? ''}',
      'OfferStartDate': '${p['offerStartDate'] ?? ''}',
      'OfferEndDate': '${p['offerEndDate'] ?? ''}',
    };

class ProductsPage extends StatefulWidget {
  final String initialFilter;
  const ProductsPage({super.key, this.initialFilter = ''});
  @override
  State<ProductsPage> createState() => _ProductsPageState();
}

class _ProductsPageState extends State<ProductsPage> {
  // الفلتر والتصنيف في صف واحد: "f:low" فلتر، "c:حمضيات" تصنيف
  late String choice = widget.initialFilter.isEmpty ? '' : 'f:${widget.initialFilter}';
  String search = '';
  List<String> cats = [];

  @override
  void initState() {
    super.initState();
    live.addListener(_loadCats);
    _loadCats();
  }

  @override
  void dispose() {
    live.removeListener(_loadCats);
    super.dispose();
  }

  Future<void> _loadCats() async {
    try {
      final r = await Api.i.get('/products/categories') as List;
      if (mounted) setState(() => cats = r.map((e) => '$e').where((e) => e.isNotEmpty).toList());
    } catch (_) {}
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        backgroundColor: Colors.transparent,
        floatingActionButton: FloatingActionButton.extended(
          heroTag: null,
          onPressed: () => Navigator.push(context, MaterialPageRoute(builder: (_) => const ProductFormPage())),
          backgroundColor: kBrand,
          foregroundColor: Colors.white,
          icon: const Icon(Icons.add),
          label: const Text('منتج جديد'),
        ),
        body: Column(children: [
          SearchBox(hint: 'ابحث عن منتج', onSearch: (v) => setState(() => search = v)),
          ChipsRow(
            options: {'': 'الكل', 'f:low': 'قرب يخلص', 'f:hidden': 'مخفي', for (final c in cats) 'c:$c': c},
            value: choice,
            onChanged: (v) => setState(() => choice = v),
          ),
          Expanded(
            child: PagedView(
              path: '/products',
              params: {
                'search': search,
                'filter': choice.startsWith('f:') ? choice.substring(2) : '',
                'category': choice.startsWith('c:') ? choice.substring(2) : '',
              },
              emptyText: 'مفيش منتجات هنا',
              builder: (c, p) => ProductTile(p, key: ValueKey(p['id'])),
            ),
          ),
        ]),
      );
}

class ProductTile extends StatelessWidget {
  final Map<String, dynamic> p;
  const ProductTile(this.p, {super.key});

  Future<void> toggle(BuildContext context, bool v) async {
    if (await guard(context, () => Api.i.put('/products/${p['id']}/active', {'isActive': v}),
        ok: v ? '"${p['name']}" ظاهر في الموقع' : '"${p['name']}" اتخفى من الموقع')) {
      refreshAll();
    }
  }

  @override
  Widget build(BuildContext context) {
    final active = p['isActive'] == true;
    final offer = p['hasActiveOffer'] == true;
    final low = n(p['stockQuantity']) <= 10;
    return Box(
      onTap: () => openProduct(context, p['id']),
      child: Row(children: [
        Opacity(opacity: active ? 1 : .45, child: ImgThumb(p['primaryImageUrl'] as String?, size: 72)),
        const SizedBox(width: 12),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text('${p['name']}', maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w800, fontSize: 16)),
            Wrap(spacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
              Text(money(p['effectivePrice'] ?? p['price']), style: TextStyle(color: offer ? kBrand : kInk, fontWeight: FontWeight.w800)),
              if (offer) Text(money(p['price']), style: const TextStyle(decoration: TextDecoration.lineThrough, color: kMuted, fontSize: 13)),
            ]),
            Text('المتاح ${fmtNum(p['stockQuantity'])} ${p['unit'] ?? ''}',
                style: TextStyle(color: low ? kBad : kMuted, fontSize: 13, fontWeight: low ? FontWeight.w700 : null)),
          ]),
        ),
        Column(children: [
          Tooltip(message: active ? 'ظاهر في الموقع' : 'مخفي من الموقع', child: Switch(value: active, onChanged: (v) => toggle(context, v))),
          TextButton(
            style: TextButton.styleFrom(visualDensity: VisualDensity.compact),
            onPressed: () => showDialog<void>(context: context, builder: (_) => _QuickEdit(p)),
            child: const Text('سعر وكمية'),
          ),
        ]),
      ]),
    );
  }
}

/// تعديل السعر والكمية من القائمة على طول (أكتر حاجة بتتغيّر كل يوم).
class _QuickEdit extends StatefulWidget {
  final Map<String, dynamic> p;
  const _QuickEdit(this.p);
  @override
  State<_QuickEdit> createState() => _QuickEditState();
}

class _QuickEditState extends State<_QuickEdit> {
  late final price = TextEditingController(text: fmtNum(widget.p['price']));
  late final stock = TextEditingController(text: fmtNum(widget.p['stockQuantity']));
  bool busy = false;
  String? error;

  @override
  void dispose() {
    price.dispose();
    stock.dispose();
    super.dispose();
  }

  Future<void> save() async {
    final pr = parseNum(price.text), st = parseNum(stock.text);
    if (pr == null || pr <= 0) return setState(() => error = 'اكتب سعر صحيح');
    if (st == null || st < 0) return setState(() => error = 'اكتب كمية صحيحة');
    setState(() {
      busy = true;
      error = null;
    });
    try {
      // آخر بيانات من السيرفر: ممكن حد يكون عدّل المنتج من الموقع في نفس الوقت
      final now = await Api.i.get('/products/${widget.p['id']}') as Map;
      await Api.i.put('/products/${widget.p['id']}', FormData.fromMap({...productFields(now), 'Price': '$pr', 'StockQuantity': '$st'}));
      refreshAll();
      if (mounted) Navigator.pop(context);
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
  Widget build(BuildContext context) => AlertDialog(
        title: Text('${widget.p['name']}'),
        content: Column(mainAxisSize: MainAxisSize.min, children: [
          TextField(
              controller: price,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: const InputDecoration(labelText: 'السعر', suffixText: 'ج')),
          const SizedBox(height: 12),
          TextField(
              controller: stock,
              keyboardType: const TextInputType.numberWithOptions(decimal: true),
              decoration: InputDecoration(labelText: 'الكمية المتاحة', suffixText: '${widget.p['unit'] ?? ''}')),
          if (error != null) Padding(padding: const EdgeInsets.only(top: 10), child: Text(error!, style: const TextStyle(color: kBad))),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context), child: const Text('رجوع')),
          TextButton(onPressed: busy ? null : save, child: Text(busy ? 'بيحفظ…' : 'حفظ')),
        ],
      );
}

class ProductFormPage extends StatefulWidget {
  final Map<String, dynamic>? product;
  const ProductFormPage({super.key, this.product});
  @override
  State<ProductFormPage> createState() => _ProductFormPageState();
}

class _ProductFormPageState extends State<ProductFormPage> {
  Map<String, dynamic> get p => widget.product ?? {};
  bool get edit => widget.product != null;
  late final name = TextEditingController(text: '${p['name'] ?? ''}');
  late final desc = TextEditingController(text: '${p['description'] ?? ''}');
  late final price = TextEditingController(text: fmtNum(p['price']));
  late final stock = TextEditingController(text: fmtNum(p['stockQuantity']));
  late final unit = TextEditingController(text: '${p['unit'] ?? 'كجم'}');
  late final cat = TextEditingController(text: '${p['category'] ?? ''}');
  late final offerPrice = TextEditingController(text: fmtNum(p['offerPrice']));
  late bool active = edit ? p['isActive'] == true : true;
  DateTime? offerStart, offerEnd;
  final toDelete = <int>{};
  int? primaryId;
  final newImages = <XFile>[];
  bool busy = false;
  List<String> cats = [];
  static const units = ['كجم', 'قطعة', 'علبة', 'ربطة', 'كيس', 'صندوق'];

  @override
  void initState() {
    super.initState();
    offerStart = parseDate(p['offerStartDate']);
    offerEnd = parseDate(p['offerEndDate']);
    Api.i.get('/products/categories').then((r) {
      if (mounted) setState(() => cats = (r as List).map((e) => '$e').where((e) => e.isNotEmpty).toList());
    }).catchError((_) {});
  }

  @override
  void dispose() {
    for (final c in [name, desc, price, stock, unit, cat, offerPrice]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> pickImages() async {
    final left = 10 - newImages.length;
    if (left <= 0) return toast(context, 'الحد الأقصى 10 صور');
    final r = await Navigator.push<List<XFile>>(
      context,
      MaterialPageRoute(fullscreenDialog: true, builder: (_) => CameraPage(maxCount: left)),
    );
    if (r != null && r.isNotEmpty) setState(() => newImages.addAll(r));
  }

  Future<void> save() async {
    final pr = parseNum(price.text);
    final st = parseNum(stock.text);
    if (name.text.trim().isEmpty) return toast(context, 'اسم المنتج مطلوب');
    if (cat.text.trim().isEmpty) return toast(context, 'اكتب التصنيف أو اختاره');
    if (pr == null || pr <= 0) return toast(context, 'السعر لازم يكون أكبر من صفر');
    if (st == null || st < 0) return toast(context, 'اكتب كمية المخزون');
    if (((st * 1000) - (st * 1000).round()).abs() > 1e-6) return toast(context, 'المخزون بحد أقصى 3 أرقام بعد الفاصلة');
    final op = parseNum(offerPrice.text);
    if (offerPrice.text.trim().isNotEmpty && (op == null || op <= 0 || op >= pr)) return toast(context, 'سعر العرض لازم يكون أقل من السعر الأصلي');
    if (op != null && (offerStart == null || offerEnd == null)) return toast(context, 'حدّد بداية ونهاية العرض');
    if (op != null && !offerEnd!.isAfter(offerStart!)) return toast(context, 'نهاية العرض لازم تكون بعد البداية');
    setState(() => busy = true);
    final ok = await guard(context, () async {
      final f = FormData();
      void add(String k, String v, {bool always = true}) {
        if (always || v.isNotEmpty) f.fields.add(MapEntry(k, v));
      }
      add('Name', name.text.trim());
      add('Description', desc.text.trim());
      add('Price', '$pr');
      add('StockQuantity', '$st');
      add('Unit', unit.text.trim());
      add('Category', cat.text.trim());
      add('IsActive', '$active');
      // مسح سعر العرض = إلغاء العرض كله
      add('OfferPrice', op == null ? '' : '$op', always: edit);
      add('OfferStartDate', op == null ? '' : offerStart!.toUtc().toIso8601String(), always: edit);
      add('OfferEndDate', op == null ? '' : offerEnd!.toUtc().toIso8601String(), always: edit);
      for (final id in toDelete) {
        add('ImagesToDelete', '$id');
      }
      if (primaryId != null) add('PrimaryImageId', '$primaryId');
      for (final x in newImages) {
        f.files.add(MapEntry('NewImages', await MultipartFile.fromFile(x.path, filename: x.name)));
      }
      if (edit) {
        await Api.i.put('/products/${p['id']}', f);
      } else {
        await Api.i.post('/products', f);
      }
    }, ok: 'تم الحفظ');
    if (!mounted) return;
    setState(() => busy = false);
    if (ok) {
      refreshAll();
      Navigator.pop(context);
    }
  }

  Future<void> delete() async {
    if (!await confirm(context, 'حذف «${p['name']}»؟\nهيختفي من المتجر، والطلبات القديمة هتفضل زي ما هي.', yes: 'حذف', danger: true) || !mounted) return;
    setState(() => busy = true);
    final ok = await guard(context, () => Api.i.delete('/products/${p['id']}'), ok: 'تم الحذف');
    if (!mounted) return;
    setState(() => busy = false);
    if (ok) {
      refreshAll();
      Navigator.pop(context);
    }
  }

  // ---- معاينة الصور: القائمة الحالية (صور السيرفر اللي لسه ماتمسحتش + الصور الجديدة)
  List<ProductImageItem> _previewItems(List<Map<String, dynamic>> imgs) => [
        for (final im in imgs)
          if (!toDelete.contains(im['id'])) ProductImageItem.remote(serverId: im['id'] as int, url: '${im['url']}'),
        for (final x in newImages) ProductImageItem.local(File(x.path)),
      ];

  bool _same(ProductImageItem a, ProductImageItem b) =>
      a.isLocal == b.isLocal && (a.isLocal ? a.file!.path == b.file!.path : a.serverId == b.serverId);

  void _removeImage(ProductImageItem it) => setState(() {
        if (it.isLocal) {
          newImages.removeWhere((x) => x.path == it.file!.path);
        } else {
          toDelete.add(it.serverId!);
          if (primaryId == it.serverId) primaryId = null;
        }
      });

  Future<void> _confirmRemove(ProductImageItem it) async {
    if (await confirm(context, 'متأكد إنك عايز تمسح الصورة دي؟') && mounted) _removeImage(it);
  }

  Future<void> _openViewer(List<ProductImageItem> items, ProductImageItem tapped) async {
    final idx = items.indexWhere((e) => _same(e, tapped));
    if (idx < 0) return;
    // زرار المسح جوه الشاشة بيطلع رسالة التأكيد بنفسه، وبيرجّع الصورة اللي اتمسحت
    final removed = await Navigator.push<ProductImageItem>(
      context,
      MaterialPageRoute(fullscreenDialog: true, builder: (_) => ImageViewerPage(items: items, initialIndex: idx)),
    );
    if (removed != null) _removeImage(removed);
  }

  /// اختيارات جاهزة تحت الخانة بدل الكتابة كل مرة
  Widget suggestions(List<String> values, TextEditingController c) => Padding(
        padding: const EdgeInsets.only(top: 6),
        child: Wrap(spacing: 6, children: [
          for (final v in values)
            ChoiceChip(
              label: Text(v),
              visualDensity: VisualDensity.compact,
              selected: c.text.trim() == v,
              labelStyle: TextStyle(color: c.text.trim() == v ? Colors.white : kInk),
              onSelected: (_) => setState(() => c.text = v),
            ),
        ]),
      );

  @override
  Widget build(BuildContext context) {
    final imgs = ((p['images'] as List?) ?? []).map((e) => Map<String, dynamic>.from(e as Map)).toList();
    return Scaffold(
      appBar: AppBar(title: Text(edit ? 'تعديل منتج' : 'منتج جديد'), actions: [
        if (edit && p['isActive'] == true)
          IconButton(tooltip: 'حذف المنتج', icon: const Icon(Icons.delete_outline, color: kBad), onPressed: busy ? null : delete),
      ]),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        TextField(controller: name, decoration: const InputDecoration(labelText: 'اسم المنتج *')),
        const SizedBox(height: 10),
        TextField(controller: desc, maxLines: 3, decoration: const InputDecoration(labelText: 'الوصف')),
        const SizedBox(height: 10),
        Row(children: [
          Expanded(child: TextField(controller: price, keyboardType: const TextInputType.numberWithOptions(decimal: true), decoration: const InputDecoration(labelText: 'السعر *'))),
          const SizedBox(width: 10),
          Expanded(child: TextField(controller: stock, keyboardType: const TextInputType.numberWithOptions(decimal: true), decoration: const InputDecoration(labelText: 'المخزون *'))),
        ]),
        const SizedBox(height: 10),
        TextField(controller: cat, onChanged: (_) => setState(() {}), decoration: const InputDecoration(labelText: 'التصنيف *')),
        if (cats.isNotEmpty) suggestions(cats, cat),
        const SizedBox(height: 10),
        TextField(controller: unit, onChanged: (_) => setState(() {}), decoration: const InputDecoration(labelText: 'بيتباع بـ')),
        suggestions(units, unit),
        SwitchListTile(contentPadding: EdgeInsets.zero, value: active, title: const Text('ظاهر في الموقع'), onChanged: (v) => setState(() => active = v)),
        const SectionTitle('عرض بسعر أقل (اختياري)'),
        TextField(
            controller: offerPrice,
            keyboardType: const TextInputType.numberWithOptions(decimal: true),
            decoration: const InputDecoration(labelText: 'سعر العرض', helperText: 'سيبها فاضية لو مفيش عرض')),
        const SizedBox(height: 10),
        Row(children: [
          Expanded(child: DateField(label: 'من', value: offerStart, onChanged: (d) => setState(() => offerStart = d))),
          const SizedBox(width: 10),
          Expanded(child: DateField(label: 'لحد', value: offerEnd, endOfDay: true, onChanged: (d) => setState(() => offerEnd = d))),
        ]),
        const Divider(height: 28),
        Row(children: [
          const Text('الصور', style: TextStyle(fontWeight: FontWeight.bold)),
          const Spacer(),
          TextButton.icon(onPressed: pickImages, icon: const Icon(Icons.photo_camera_outlined), label: const Text('إضافة صور')),
        ]),
        Builder(builder: (_) {
          final items = _previewItems(imgs);
          final primary = primaryId ?? imgs.where((e) => e['isPrimary'] == true).map((e) => e['id']).firstOrNull;
          return SizedBox(
            height: 96,
            child: ListView(scrollDirection: Axis.horizontal, children: [
              for (final it in items)
                Padding(
                  padding: const EdgeInsets.only(left: 8),
                  child: Stack(children: [
                    GestureDetector(
                      onTap: () => _openViewer(items, it),
                      child: it.isLocal
                          ? ClipRRect(
                              borderRadius: BorderRadius.circular(14),
                              child: Image.file(it.file!, width: 90, height: 90, fit: BoxFit.cover, cacheWidth: 270))
                          : ImgThumb(it.url, size: 90),
                    ),
                    Positioned(
                      top: 2, right: 2,
                      child: InkWell(
                        onTap: () => _confirmRemove(it),
                        child: const CircleAvatar(radius: 12, backgroundColor: kBad, child: Icon(Icons.close, size: 14, color: Colors.white)),
                      ),
                    ),
                    if (!it.isLocal)
                      Positioned(
                        bottom: 2, right: 2,
                        child: InkWell(
                          onTap: () => setState(() => primaryId = it.serverId),
                          child: CircleAvatar(
                              radius: 12,
                              backgroundColor: primary == it.serverId ? kBrand : Colors.white,
                              child: Icon(Icons.star, size: 15, color: primary == it.serverId ? Colors.white : kInk)),
                        ),
                      ),
                  ]),
                ),
            ]),
          );
        }),
        const Text('اضغط على الصورة لعرضها أو مسحها • النجمة = الصورة الأساسية • الحد الأقصى 10 صور، 5MB للصورة', style: TextStyle(color: kMuted, fontSize: 11)),
        const SizedBox(height: 20),
        SaveButton(busy: busy, onPressed: save),
      ]),
    );
  }
}
