(function () {
  "use strict";
  var main = document.getElementById('mainImage');
  document.querySelectorAll('.fs-thumb').forEach(function (t) {
    t.addEventListener('click', function () {
      main.src = t.dataset.src;
      document.querySelectorAll('.fs-thumb').forEach(function (o) { o.classList.toggle('active', o === t); });
    });
  });

  var form = document.getElementById('pdForm');
  if (!form) return;
  var price = parseFloat(form.dataset.price), stock = parseFloat(form.dataset.stock), unit = form.dataset.unit;
  var qty = document.getElementById('qty'), amount = document.getElementById('amount'), hint = document.getElementById('qtyHint');
  var byAmount = false;

  function line(before, strong, after) {
    hint.textContent = before;
    var b = document.createElement('strong');
    b.textContent = strong;
    hint.append(b, after || '');
  }

  function update() {
    var v = parseFloat(byAmount ? amount.value : qty.value) || 0;
    if (v <= 0) { hint.textContent = ''; return; }
    if (byAmount) {
      var q = v / price;
      if (q > stock) line('أقصى مبلغ متاح حالياً: ', window.fsStore.money(stock * price));
      else line('هتاخد حوالي ', q.toFixed(2) + ' ' + unit);
    } else line('السعر: ', window.fsStore.money(v * price));
  }

  form.querySelectorAll('[data-step]').forEach(function (b) {
    b.addEventListener('click', function () {
      var v = (parseFloat(qty.value) || 0) + parseFloat(b.dataset.step);
      qty.value = Math.round(Math.min(stock, Math.max(Math.min(0.5, stock), v)) * 1000) / 1000;
      update();
    });
  });
  form.querySelectorAll('[data-mode]').forEach(function (b) {
    b.addEventListener('click', function () {
      byAmount = b.dataset.mode === 'amount';
      form.querySelectorAll('[data-mode]').forEach(function (o) {
        o.classList.toggle('active', o === b);
        o.setAttribute('aria-pressed', String(o === b));
      });
      form.querySelectorAll('[data-pane]').forEach(function (p) { p.hidden = p.dataset.pane !== b.dataset.mode; });
      qty.disabled = byAmount;      // only the visible field is posted
      amount.disabled = !byAmount;
      if (byAmount && !amount.value) amount.value = Math.round((parseFloat(qty.value) || 1) * price);
      update();
    });
  });
  qty.addEventListener('input', update);
  amount.addEventListener('input', update);
  update();
})();
