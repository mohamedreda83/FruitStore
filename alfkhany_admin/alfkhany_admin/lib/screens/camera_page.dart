import 'dart:io';
import 'package:camera/camera.dart';
import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';
import '../ui.dart';

/// شاشة التصوير: بتفتح على الكاميرا، وزرار المعرض تحت على الشمال.
/// بعد التصوير بتظهر الصورة ومعاها "موافق" و"إضافة صورة أخرى".
/// بترجّع قائمة الصور (List<XFile>) لما تخلص.
class CameraPage extends StatefulWidget {
  final int maxCount;
  const CameraPage({super.key, this.maxCount = 10});
  @override
  State<CameraPage> createState() => _CameraPageState();
}

class _CameraPageState extends State<CameraPage> with WidgetsBindingObserver {
  final List<XFile> shots = [];
  List<CameraDescription> cams = [];
  CameraController? ctrl;
  int camIndex = 0;
  FlashMode flash = FlashMode.off;
  XFile? pending;
  String? error;
  bool busy = false;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _init();
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    ctrl?.dispose();
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    final c = ctrl;
    if (state == AppLifecycleState.inactive) {
      if (c != null) {
        ctrl = null;
        if (mounted) setState(() {});
        c.dispose();
      }
    } else if (state == AppLifecycleState.resumed && ctrl == null && error == null) {
      _init(camIndex);
    }
  }

  Future<void> _init([int? index]) async {
    try {
      if (cams.isEmpty) cams = await availableCameras();
      if (cams.isEmpty) {
        if (mounted) setState(() => error = 'لا توجد كاميرا في هذا الجهاز');
        return;
      }
      var i = index ?? cams.indexWhere((c) => c.lensDirection == CameraLensDirection.back);
      if (i < 0) i = 0;
      camIndex = i;
      final old = ctrl;
      ctrl = null;
      if (mounted) setState(() {});
      await old?.dispose();
      final c = CameraController(cams[camIndex], ResolutionPreset.veryHigh,
          enableAudio: false, imageFormatGroup: ImageFormatGroup.jpeg);
      await c.initialize();
      try {
        await c.setFlashMode(flash);
      } catch (_) {}
      if (!mounted) {
        await c.dispose();
        return;
      }
      setState(() => ctrl = c);
    } on CameraException catch (e) {
      if (!mounted) return;
      setState(() => error = e.code.startsWith('CameraAccess')
          ? 'اسمح للتطبيق باستخدام الكاميرا من إعدادات الموبايل'
          : 'تعذر تشغيل الكاميرا');
    } catch (_) {
      if (mounted) setState(() => error = 'تعذر تشغيل الكاميرا');
    }
  }

  Future<void> _shoot() async {
    final c = ctrl;
    if (c == null || !c.value.isInitialized || busy || c.value.isTakingPicture) return;
    setState(() => busy = true);
    try {
      final f = await c.takePicture();
      if (mounted) setState(() => pending = f);
    } on CameraException {
      if (mounted) toast(context, 'تعذر التقاط الصورة');
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _gallery() async {
    final left = widget.maxCount - shots.length;
    if (left <= 0) return toast(context, 'وصلت للحد الأقصى من الصور');
    final r = await ImagePicker().pickMultiImage(imageQuality: 80, maxWidth: 1600);
    if (!mounted || r.isEmpty) return;
    shots.addAll(r.take(left));
    Navigator.pop(context, shots);
  }

  Future<void> _toggleFlash() async {
    final next = flash == FlashMode.off
        ? FlashMode.auto
        : flash == FlashMode.auto
            ? FlashMode.always
            : FlashMode.off;
    try {
      await ctrl?.setFlashMode(next);
      setState(() => flash = next);
    } catch (_) {}
  }

  void _flip() {
    if (cams.length < 2) return;
    final dir = cams[camIndex].lensDirection;
    final n = cams.indexWhere((x) => x.lensDirection != dir);
    if (n >= 0) _init(n);
  }

  void _accept({required bool more}) {
    final p = pending;
    if (p == null) return;
    shots.add(p);
    if (!more || shots.length >= widget.maxCount) {
      if (more) toast(context, 'وصلت للحد الأقصى من الصور');
      Navigator.pop(context, shots);
      return;
    }
    setState(() => pending = null);
  }

  void _back() {
    if (pending != null) {
      setState(() => pending = null); // إعادة التصوير
    } else {
      Navigator.pop(context, shots);
    }
  }

  @override
  Widget build(BuildContext context) {
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) _back();
      },
      child: Scaffold(
        backgroundColor: Colors.black,
        body: SafeArea(child: pending != null ? _review() : _camera()),
      ),
    );
  }

  Widget _roundBtn(IconData i, VoidCallback? onTap) => Material(
        color: Colors.white24,
        shape: const CircleBorder(),
        child: InkWell(
          customBorder: const CircleBorder(),
          onTap: onTap,
          child: Padding(padding: const EdgeInsets.all(12), child: Icon(i, color: Colors.white)),
        ),
      );

  Widget _galleryBtn() => GestureDetector(
        onTap: _gallery,
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Container(
            width: 56,
            height: 56,
            decoration: BoxDecoration(
              color: Colors.white24,
              borderRadius: BorderRadius.circular(14),
              border: Border.all(color: Colors.white54, width: 1.5),
            ),
            child: const Icon(Icons.photo_library_outlined, color: Colors.white),
          ),
          const SizedBox(height: 4),
          const Text('المعرض', style: TextStyle(color: Colors.white, fontSize: 12)),
        ]),
      );

  Widget _shutter() => GestureDetector(
        onTap: _shoot,
        child: Container(
          width: 78,
          height: 78,
          padding: const EdgeInsets.all(5),
          decoration: BoxDecoration(shape: BoxShape.circle, border: Border.all(color: Colors.white, width: 4)),
          child: Container(
            decoration: BoxDecoration(shape: BoxShape.circle, color: busy ? Colors.white54 : Colors.white),
          ),
        ),
      );

  Widget _camera() {
    final c = ctrl;
    final ready = c != null && c.value.isInitialized;
    final flashIcon = flash == FlashMode.off
        ? Icons.flash_off
        : flash == FlashMode.auto
            ? Icons.flash_auto
            : Icons.flash_on;
    return Stack(children: [
      Positioned.fill(
        child: Center(
          child: error != null
              ? Padding(
                  padding: const EdgeInsets.all(32),
                  child: Text(error!, textAlign: TextAlign.center, style: const TextStyle(color: Colors.white, fontSize: 16)),
                )
              : ready
                  ? AspectRatio(aspectRatio: 1 / c.value.aspectRatio, child: CameraPreview(c))
                  : const CircularProgressIndicator(color: Colors.white),
        ),
      ),
      Positioned.fill(
        child: Directionality(
          textDirection: TextDirection.ltr,
          child: Column(children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(12, 8, 12, 0),
              child: Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
                _roundBtn(Icons.close, _back),
                if (shots.isNotEmpty)
                  Container(
                    padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
                    decoration: BoxDecoration(color: kBrand, borderRadius: BorderRadius.circular(20)),
                    child: Text('${shots.length} / ${widget.maxCount}',
                        style: const TextStyle(color: Colors.white, fontWeight: FontWeight.bold)),
                  ),
                ready ? _roundBtn(flashIcon, _toggleFlash) : const SizedBox(width: 48),
              ]),
            ),
            const Spacer(),
            Padding(
              padding: const EdgeInsets.fromLTRB(24, 0, 24, 24),
              child: Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, crossAxisAlignment: CrossAxisAlignment.end, children: [
                _galleryBtn(),
                if (error == null) _shutter() else const SizedBox(width: 78),
                cams.length > 1 && error == null ? _roundBtn(Icons.cameraswitch_outlined, _flip) : const SizedBox(width: 48),
              ]),
            ),
          ]),
        ),
      ),
    ]);
  }

  Widget _review() {
    return Stack(children: [
      Positioned.fill(child: Image.file(File(pending!.path), fit: BoxFit.contain)),
      Positioned(
        top: 8,
        left: 12,
        child: _roundBtn(Icons.close, _back),
      ),
      Positioned(
        left: 16,
        right: 16,
        bottom: 20,
        child: Row(children: [
          Expanded(
            child: ElevatedButton.icon(
              onPressed: () => _accept(more: false),
              icon: const Icon(Icons.check),
              label: const Text('موافق'),
              style: ElevatedButton.styleFrom(
                backgroundColor: kBrand,
                foregroundColor: Colors.white,
                padding: const EdgeInsets.symmetric(vertical: 16),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(30)),
              ),
            ),
          ),
          const SizedBox(width: 12),
          Expanded(
            child: OutlinedButton.icon(
              onPressed: () => _accept(more: true),
              icon: const Icon(Icons.add_a_photo_outlined),
              label: const Text('إضافة صورة أخرى'),
              style: OutlinedButton.styleFrom(
                foregroundColor: Colors.white,
                side: const BorderSide(color: Colors.white, width: 1.5),
                padding: const EdgeInsets.symmetric(vertical: 16),
                shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(30)),
              ),
            ),
          ),
        ]),
      ),
    ]);
  }
}
