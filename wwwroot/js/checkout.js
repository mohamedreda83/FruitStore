(function () {
  "use strict";
  var form = document.getElementById('checkoutForm');
  var money = window.fsStore.money;
  var subtotal = parseFloat(form.dataset.subtotal), shipping = parseFloat(form.dataset.shipping), welcome = parseFloat(form.dataset.welcome);
  var promo = form.dataset.promo === '1', couponOk = false;
  var addressCard = document.getElementById('addressCard'), couponBox = document.getElementById('couponBox');
  var token = form.querySelector('input[name=__RequestVerificationToken]').value;

  function isPickup() { return form.querySelector('input[name=DeliveryType]:checked').value === 'Pickup'; }

  function refresh() {
    var pickup = isPickup(), free = pickup || promo || couponOk;
    addressCard.hidden = pickup;
    addressCard.querySelectorAll('[data-req]').forEach(function (i) { i.required = !pickup; });
    if (couponBox) {
      couponBox.hidden = pickup || promo;   // a coupon only waives delivery
      form.querySelector('[name=CouponCode]').disabled = pickup || promo;
    }
    var cell = document.getElementById('sumShipping');
    cell.textContent = '';
    if (free && !pickup && shipping > 0) {
      var s = document.createElement('s');
      s.className = 'text-muted fw-normal me-1';
      s.textContent = money(shipping);
      cell.append(s);
    }
    cell.append(free || shipping === 0 ? 'مجاناً' : money(shipping));
    var total = Math.max(0, subtotal + (free ? 0 : shipping) - welcome);
    document.querySelectorAll('[data-total]').forEach(function (el) { el.textContent = money(total); });
  }
  form.querySelectorAll('input[name=DeliveryType]').forEach(function (r) { r.addEventListener('change', refresh); });

  var hint = document.getElementById('walletHint');
  if (hint) {
    var showHint = function () { hint.hidden = form.querySelector('input[name=PaymentMethod]:checked').value !== 'Wallet'; };
    form.querySelectorAll('input[name=PaymentMethod]').forEach(function (r) { r.addEventListener('change', showHint); });
    showHint();
  }

  function post(url, data) {
    data.__RequestVerificationToken = token;
    return fetch(url, { method: 'POST', headers: { 'X-Requested-With': 'XMLHttpRequest' }, body: new URLSearchParams(data) })
      .then(function (r) {
        if (r.status === 429) throw new Error('محاولات كتير، استنى شوية وجرّب تاني.');
        if (!r.ok) throw new Error('حصلت مشكلة، جرّب تاني.');
        return r.json();
      });
  }

  if (couponBox) {
    var code = form.querySelector('[name=CouponCode]'), msg = document.getElementById('couponMsg'), btn = document.getElementById('couponBtn');
    var say = function (text, ok) { msg.textContent = text; msg.className = 'small mt-1 fw-semibold ' + (ok ? 'text-success' : 'text-danger'); };
    var apply = function () {
      if (!code.value.trim()) { couponOk = false; say('اكتب الكود الأول.', false); refresh(); return; }
      btn.disabled = true;
      post('/Checkout/ValidateCoupon', { code: code.value.trim() })
        .then(function (d) { couponOk = d.isValid; say(d.message || (d.isValid ? 'التوصيل بقى مجاني.' : 'الكود غير صحيح.'), d.isValid); })
        .catch(function (e) { couponOk = false; say(e.message, false); })
        .then(function () { btn.disabled = false; refresh(); });
    };
    btn.addEventListener('click', apply);
    code.addEventListener('keydown', function (e) { if (e.key === 'Enter') { e.preventDefault(); apply(); } });
    code.addEventListener('input', function () { couponOk = false; msg.textContent = ''; refresh(); });
    if (code.value) apply();
  }

  function setField(name, value) { var el = form.querySelector('[name=' + name + ']'); if (el) el.value = value == null ? '' : value; }
  var saved = form.querySelectorAll('[data-address]');
  function pick(b) {
    post('/Checkout/LoadAddress', { addressId: b.dataset.address }).then(function (a) {
      setField('FullName', a.fullName); setField('Phone', a.phone); setField('Street', a.street); setField('City', a.city);
      setField('State', a.state); setField('ZipCode', a.zipCode); setField('Country', a.country);
      setField('Latitude', a.latitude); setField('Longitude', a.longitude); setField('SelectedAddressId', b.dataset.address);
      saved.forEach(function (o) { o.classList.toggle('active', o === b); });
    }).catch(function (e) { window.fsStore.toast(e.message, true); });
  }
  saved.forEach(function (b) { b.addEventListener('click', function () { pick(b); }); });
  if (saved.length && !form.querySelector('[name=Street]').value) pick(saved[0]);

  var sending = false;
  form.addEventListener('submit', function (e) { if (sending) e.preventDefault(); sending = true; });
  window.addEventListener('pageshow', function () { sending = false; });
  refresh();
})();
