(function () {
  "use strict";
  document.addEventListener('submit', function (e) {
    var text = e.target.getAttribute('data-confirm');
    if (text && !window.confirm(text)) { e.preventDefault(); e.stopImmediatePropagation(); }
  }, true);

  document.querySelectorAll('form[data-busy]').forEach(function (form) {
    form.addEventListener('submit', function () { form.querySelectorAll('button[type=submit]').forEach(function (b) { b.disabled = true; }); });
  });
  window.addEventListener('pageshow', function () {
    document.querySelectorAll('form[data-busy] button[type=submit]').forEach(function (b) { b.disabled = false; });
  });

  document.querySelectorAll('[data-toggles]').forEach(function (box) {
    box.addEventListener('change', function () { document.querySelector(box.dataset.toggles).hidden = !box.checked; });
  });

  // "Ready for pickup": save the status first, then open WhatsApp with the message ready.
  // Nothing is sent automatically; the admin presses Send there.
  document.querySelectorAll('form.ad-ready').forEach(function (form) {
    form.addEventListener('submit', function (e) {
      e.preventDefault();
      form.querySelector('button').disabled = true;
      var tab = window.open('', '_blank');   // opened during the click, or the browser blocks it
      if (tab) tab.opener = null;
      fetch(form.action, { method: 'POST', headers: { 'X-Requested-With': 'XMLHttpRequest' }, body: new URLSearchParams(new FormData(form)) })
        .then(function (r) { if (!r.ok) throw new Error(); return r.json(); })
        .then(function (d) {
          if (d.whatsAppUrl && tab) tab.location.href = d.whatsAppUrl;
          else if (tab) tab.close();
          if (d.whatsAppError) window.alert(d.whatsAppError);
          window.location.reload();
        })
        .catch(function () { if (tab) tab.close(); form.submit(); });
    });
  });
})();
