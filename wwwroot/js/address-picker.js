(function(){
    // Guard so this initializer only runs once even if the partial is
    // accidentally rendered more than once on the same page.
    if (window.__fsAddrPickerInit) { window.__fsAddrPickerInit(); return; }

    window.__fsAddrPickerInit = function initAll(){
        document.querySelectorAll('.fs-addr-picker').forEach(function(root){
            if (root.dataset.fsInit) return; // already wired
            root.dataset.fsInit = '1';
            initPicker(root);
        });
    };

    function fieldsFor(uid){
        // Fields live in the same <form> as the picker, not necessarily as
        // direct siblings — so search the closest form.
        var form = document.querySelector('[data-uid="' + uid + '"]').closest('form') || document;
        function f(name){ return form.querySelector('[name="' + name + '"]'); }
        return {
            street: f('Street'), city: f('City'), state: f('State'),
            zip: f('ZipCode'), country: f('Country'),
            lat: f('Latitude'), lng: f('Longitude')
        };
    }

    function setStatus(uid, text, kind){
        var el = document.querySelector('.fs-addr-status[data-uid="' + uid + '"]');
        if (!el) return;
        el.textContent = text || '';
        el.classList.remove('error','ok');
        if (kind) el.classList.add(kind);
    }

    async function reverseGeocode(uid, lat, lng){
        setStatus(uid, 'جارِ تحديد العنوان...', null);
        try {
            const r = await fetch(`https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat=${lat}&lon=${lng}&accept-language=ar`);
            const d = await r.json();
            const a = d.address || {};
            const fx = fieldsFor(uid);
            if (fx.street) fx.street.value = [a.road, a.house_number].filter(Boolean).join(' ') || a.neighbourhood || a.suburb || '';
            if (fx.city)   fx.city.value   = a.city || a.town || a.village || a.county || '';
            if (fx.state)  fx.state.value  = a.state || a.region || '';
            if (fx.zip && a.postcode) fx.zip.value = a.postcode;
            if (fx.country) fx.country.value = a.country || fx.country.value || '';
            if (fx.lat) fx.lat.value = lat;
            if (fx.lng) fx.lng.value = lng;
            setStatus(uid, 'تم تحديد العنوان من الموقع', 'ok');
        } catch (e) {
            console.error(e);
            const fx = fieldsFor(uid);
            if (fx.lat) fx.lat.value = lat;
            if (fx.lng) fx.lng.value = lng;
            setStatus(uid, 'تم تحديد الموقع، يرجى إكمال العنوان يدوياً.', null);
        }
    }

    function initPicker(root){
        var uid = root.dataset.uid;
        var mapWrap = root.querySelector('.fs-addr-map-wrap[data-uid="' + uid + '"]');
        var map = null, marker = null, mapReady = false;

        function ensureMap(){
            if (mapReady) { setTimeout(function(){ map.invalidateSize(); }, 50); return; }
            mapReady = true;
            var start = [30.0444, 31.2357]; // Cairo, Egypt — sensible default center
            var fx = fieldsFor(uid);
            if (fx.lat && fx.lng && fx.lat.value && fx.lng.value) {
                start = [parseFloat(fx.lat.value), parseFloat(fx.lng.value)];
            }
            map = L.map('map-' + uid).setView(start, 13);
            L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
                attribution: '&copy; OpenStreetMap contributors',
                maxZoom: 19
            }).addTo(map);
            marker = L.marker(start, { draggable: true }).addTo(map);

            marker.on('dragend', function(){
                var p = marker.getLatLng();
                pendingLatLng = p;
            });
            map.on('click', function(e){
                marker.setLatLng(e.latlng);
                pendingLatLng = e.latlng;
            });
            var p0 = marker.getLatLng();
            pendingLatLng = p0;
            setTimeout(function(){ map.invalidateSize(); }, 50);
        }

        var pendingLatLng = null;

        root.querySelectorAll('[data-action="toggle-map"]').forEach(function(btn){
            btn.addEventListener('click', function(){
                var hidden = mapWrap.classList.contains('d-none');
                mapWrap.classList.toggle('d-none');
                if (hidden) ensureMap();
            });
        });

        root.querySelectorAll('[data-action="confirm-map"]').forEach(function(btn){
            btn.addEventListener('click', function(){
                if (!pendingLatLng) return;
                reverseGeocode(uid, pendingLatLng.lat, pendingLatLng.lng);
            });
        });

        root.querySelectorAll('[data-action="locate"]').forEach(function(btn){
            btn.addEventListener('click', async function(){
                if (!navigator.geolocation) {
                    setStatus(uid, 'المتصفح لا يدعم تحديد الموقع.', 'error');
                    return;
                }

                // If the browser exposes the Permissions API, check the current state
                // first so we can give a clear, specific message — e.g. telling the
                // person exactly how to re-enable location if they'd blocked it before,
                // rather than a generic failure after the fact.
                if (navigator.permissions && navigator.permissions.query) {
                    try {
                        var status = await navigator.permissions.query({ name: 'geolocation' });
                        if (status.state === 'denied') {
                            setStatus(uid, 'إذن الموقع محظور من إعدادات المتصفح. لتفعيله: اضغط على أيقونة القفل بجانب رابط الموقع في المتصفح ← اسمح بالوصول للموقع ← أعد تحميل الصفحة.', 'error');
                            return;
                        }
                    } catch (e) { /* Permissions API not fully supported — fall through and let getCurrentPosition prompt normally */ }
                }

                setStatus(uid, 'جارِ طلب إذن الوصول لموقعك...', null);
                navigator.geolocation.getCurrentPosition(function(pos){
                    var lat = pos.coords.latitude, lng = pos.coords.longitude;
                    mapWrap.classList.remove('d-none');
                    ensureMap();
                    map.setView([lat, lng], 16);
                    marker.setLatLng([lat, lng]);
                    pendingLatLng = { lat: lat, lng: lng };
                    reverseGeocode(uid, lat, lng);
                }, function(err){
                    // GeolocationPositionError codes: 1 = PERMISSION_DENIED, 2 = POSITION_UNAVAILABLE, 3 = TIMEOUT
                    if (err.code === 1) {
                        setStatus(uid, 'تم رفض إذن الموقع. لتفعيله: اضغط على أيقونة القفل بجانب رابط الموقع في المتصفح ← اسمح بالوصول للموقع ← أعد تحميل الصفحة، ثم حاول مجدداً. يمكنك أيضاً اختيار موقعك يدوياً من الخريطة.', 'error');
                    } else if (err.code === 2) {
                        setStatus(uid, 'تعذّر تحديد موقعك حالياً. تأكد من تفعيل خدمة الموقع (GPS) على جهازك، أو اختر موقعك من الخريطة.', 'error');
                    } else if (err.code === 3) {
                        setStatus(uid, 'استغرق تحديد الموقع وقتاً طويلاً. حاول مجدداً أو اختر موقعك من الخريطة.', 'error');
                    } else {
                        setStatus(uid, 'تعذّر الوصول لموقعك. يمكنك اختيار موقعك يدوياً من الخريطة.', 'error');
                    }
                    console.error(err);
                }, { enableHighAccuracy: true, timeout: 10000 });
            });
        });
    }

    window.__fsAddrPickerInit();
})();
