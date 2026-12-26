import 'dart:io';
import 'package:flutter/material.dart';

/// صورة واحدة: يا إما ملف لسه متاخد من الكاميرا/المعرض (file)،
/// يا إما صورة موجودة على السيرفر (serverId + url).
class ProductImageItem {
  final File? file;
  final int? serverId;
  final String? url;

  const ProductImageItem.local(File this.file)
      : serverId = null,
        url = null;

  const ProductImageItem.remote({required int this.serverId, required String this.url})
      : file = null;

  bool get isLocal => file != null;

  ImageProvider get provider =>
      isLocal ? FileImage(file!) : NetworkImage(url!) as ImageProvider;
}

/// صفوف الصور المصغرة. اضغط على أي صورة تفتح بحجم كامل،
/// ومن جواها زرار المسح (بعد رسالة تأكيد).
class ImagesPreviewStrip extends StatelessWidget {
  final List<ProductImageItem> items;
  final ValueChanged<ProductImageItem> onRemove;
  final double size;

  const ImagesPreviewStrip({
    super.key,
    required this.items,
    required this.onRemove,
    this.size = 90,
  });

  @override
  Widget build(BuildContext context) {
    if (items.isEmpty) return const SizedBox.shrink();
    return SizedBox(
      height: size,
      child: ListView.separated(
        scrollDirection: Axis.horizontal,
        itemCount: items.length,
        separatorBuilder: (_, __) => const SizedBox(width: 8),
        itemBuilder: (context, i) {
          final item = items[i];
          return GestureDetector(
            onTap: () async {
              final removed = await Navigator.of(context).push<ProductImageItem>(
                MaterialPageRoute(
                  fullscreenDialog: true,
                  builder: (_) => ImageViewerPage(items: items, initialIndex: i),
                ),
              );
              if (removed != null) onRemove(removed);
            },
            child: Stack(
              children: [
                Hero(
                  tag: _heroTag(item),
                  child: ClipRRect(
                    borderRadius: BorderRadius.circular(10),
                    child: Image(
                      image: item.provider,
                      width: size,
                      height: size,
                      fit: BoxFit.cover,
                      errorBuilder: (_, __, ___) => Container(
                        width: size,
                        height: size,
                        color: Colors.black12,
                        child: const Icon(Icons.broken_image),
                      ),
                    ),
                  ),
                ),
                if (i == 0)
                  Positioned(
                    left: 4,
                    bottom: 4,
                    child: Container(
                      padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
                      decoration: BoxDecoration(
                        color: Colors.black54,
                        borderRadius: BorderRadius.circular(6),
                      ),
                      child: const Text('الأساسية',
                          style: TextStyle(color: Colors.white, fontSize: 10)),
                    ),
                  ),
              ],
            ),
          );
        },
      ),
    );
  }
}

String _heroTag(ProductImageItem i) =>
    i.isLocal ? 'img-local-${i.file!.path}' : 'img-remote-${i.serverId}';

/// شاشة عرض الصورة بحجم كامل (تكبير بالإصبعين + سحب بين الصور) وزرار مسح.
/// بترجّع الصورة اللي اتمسحت (أو null لو رجعت من غير مسح).
class ImageViewerPage extends StatefulWidget {
  final List<ProductImageItem> items;
  final int initialIndex;

  const ImageViewerPage({super.key, required this.items, this.initialIndex = 0});

  @override
  State<ImageViewerPage> createState() => _ImageViewerPageState();
}

class _ImageViewerPageState extends State<ImageViewerPage> {
  late final PageController _controller;
  late int _index;

  @override
  void initState() {
    super.initState();
    _index = widget.initialIndex;
    _controller = PageController(initialPage: _index);
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  Future<void> _confirmDelete() async {
    final ok = await showDialog<bool>(
      context: context,
      builder: (ctx) => AlertDialog(
        title: const Text('مسح الصورة'),
        content: const Text('متأكد إنك عايز تمسح الصورة دي؟'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(ctx, false),
            child: const Text('إلغاء'),
          ),
          TextButton(
            onPressed: () => Navigator.pop(ctx, true),
            style: TextButton.styleFrom(foregroundColor: Colors.red),
            child: const Text('مسح'),
          ),
        ],
      ),
    );
    if (ok == true && mounted) {
      Navigator.of(context).pop(widget.items[_index]);
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: Colors.black,
      appBar: AppBar(
        backgroundColor: Colors.black,
        foregroundColor: Colors.white,
        title: Text('${_index + 1} / ${widget.items.length}'),
        actions: [
          IconButton(
            tooltip: 'مسح',
            icon: const Icon(Icons.delete_outline, color: Colors.redAccent),
            onPressed: _confirmDelete,
          ),
        ],
      ),
      body: PageView.builder(
        controller: _controller,
        itemCount: widget.items.length,
        onPageChanged: (i) => setState(() => _index = i),
        itemBuilder: (_, i) {
          final item = widget.items[i];
          return InteractiveViewer(
            minScale: 1,
            maxScale: 5,
            child: Center(
              child: Hero(
                tag: _heroTag(item),
                child: Image(
                  image: item.provider,
                  fit: BoxFit.contain,
                  loadingBuilder: (c, child, p) => p == null
                      ? child
                      : const Center(child: CircularProgressIndicator()),
                  errorBuilder: (_, __, ___) =>
                      const Icon(Icons.broken_image, color: Colors.white54, size: 64),
                ),
              ),
            ),
          );
        },
      ),
    );
  }
}

// ───────────────────────── طريقة الاستخدام في شاشة المنتج ─────────────────────────
//
// داخل الـ State بتاعت الشاشة:
//
//   final List<ProductImageItem> _images = [];   // الجديدة + اللي جاية من السيرفر
//   final List<int> _imagesToDelete = [];        // ids الصور اللي اتمسحت من السيرفر
//
// عند اختيار/تصوير صورة (عندك image_picker أصلاً):
//
//   final x = await ImagePicker().pickImage(source: ImageSource.gallery); // أو camera
//   if (x != null) setState(() => _images.add(ProductImageItem.local(File(x.path))));
//
// عند فتح منتج للتعديل (من رد الـ API: product['images']):
//
//   _images.addAll((product['images'] as List).map((e) =>
//       ProductImageItem.remote(serverId: e['id'], url: e['url'])));
//
// في الـ build:
//
//   ImagesPreviewStrip(
//     items: _images,
//     onRemove: (item) => setState(() {
//       _images.remove(item);
//       if (!item.isLocal) _imagesToDelete.add(item.serverId!);
//     }),
//   ),
//
// عند الحفظ (FormData):
//
//   final form = FormData();
//   // ...باقي الحقول
//   for (final img in _images.where((i) => i.isLocal)) {
//     form.files.add(MapEntry('NewImages', await MultipartFile.fromFile(img.file!.path)));
//   }
//   for (final id in _imagesToDelete) {
//     form.fields.add(MapEntry('ImagesToDelete', '$id')); // كرر المفتاح (في التعديل بس)
//   }
