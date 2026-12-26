/* فكهاني العبد — سلوك صفحات المتجر. No inline handlers anywhere: the CSP blocks them. */
(function () {
  "use strict";

  var reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  function money(v) {
    return (Math.round(Number(v) * 100) / 100).toLocaleString('en-US', { maximumFractionDigits: 2 }) + ' ج';
  }

  function toast(text, isError) {
    document.querySelectorAll('.fs-toast').forEach(function (t) { t.remove(); });
    var el = document.createElement('div');
    el.className = 'fs-toast' + (isError ? ' error' : '');
    el.setAttribute('role', isError ? 'alert' : 'status');
    el.textContent = text;
    document.body.appendChild(el);
    setTimeout(function () { el.remove(); }, 4000);
  }

  window.fsStore = { money: money, toast: toast };

  document.addEventListener('DOMContentLoaded', function () {
    initHeader();
    initFlash();
    initConfirm();
    initBusyForms();
    initCopy();
    initPasswordToggles();
    initAddToCart();
    initCartPriceEdit();
    initFavorites();
    initAIAssistant();
  });

  function initHeader() {
    var header = document.getElementById('siteHeader');
    if (!header) return;
    var onScroll = function () { header.classList.toggle('scrolled', window.scrollY > 40); };
    onScroll();
    window.addEventListener('scroll', onScroll, { passive: true });
  }

  function initFlash() {
    document.querySelectorAll('.fs-flash').forEach(function (el) {
      setTimeout(function () { bootstrap.Alert.getOrCreateInstance(el).close(); }, el.classList.contains('alert-danger') ? 9000 : 4500);
    });
  }

  // <form data-confirm="..."> asks before submitting.
  function initConfirm() {
    document.addEventListener('submit', function (e) {
      var text = e.target.getAttribute('data-confirm');
      if (text && !window.confirm(text)) { e.preventDefault(); e.stopImmediatePropagation(); }
    }, true);
  }

  // <button data-copy="...">: copies a number the customer needs in another app.
  function initCopy() {
    document.addEventListener('click', function (e) {
      var btn = e.target.closest('[data-copy]');
      if (!btn) return;
      var done = function () { btn.textContent = 'اتنسخ'; setTimeout(function () { btn.textContent = 'نسخ'; }, 1800); };
      var fail = function () { window.getSelection().selectAllChildren(btn.previousElementSibling); };
      if (navigator.clipboard) navigator.clipboard.writeText(btn.dataset.copy).then(done, fail); else fail();
    });
  }

  // <form data-busy>: block a double submit while the page is loading.
  function initBusyForms() {
    document.querySelectorAll('form[data-busy]').forEach(function (form) {
      form.addEventListener('submit', function () {
        var btn = form.querySelector('button[type=submit]');
        if (btn) btn.disabled = true;
      });
    });
    window.addEventListener('pageshow', function () {
      document.querySelectorAll('form[data-busy] button[type=submit]').forEach(function (b) { b.disabled = false; });
    });
  }

  function initPasswordToggles() {
    document.querySelectorAll('.fs-pw-toggle').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var input = btn.parentElement.querySelector('input');
        var show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        btn.firstElementChild.className = 'bi ' + (show ? 'bi-eye-slash' : 'bi-eye');
        btn.setAttribute('aria-label', show ? 'إخفاء كلمة المرور' : 'إظهار كلمة المرور');
      });
    });
  }

  function setCartCount(count) {
    document.querySelectorAll('.fs-cart-badge').forEach(function (b) {
      b.textContent = count;
      b.hidden = !count;
      b.classList.remove('bump'); void b.offsetWidth; b.classList.add('bump');
    });
  }

  function initAddToCart() {
    document.querySelectorAll('form.fs-add-form').forEach(function (form) {
      form.addEventListener('submit', function (e) {
        e.preventDefault();
        var btn = form.querySelector('button[type=submit]');
        if (btn.disabled) return;
        btn.disabled = true;
        fetch(form.action, { method: 'POST', body: new FormData(form), headers: { 'X-Requested-With': 'XMLHttpRequest' } })
          .then(function (r) {
            return r.json().catch(function () { return {}; }).then(function (data) {
              if (!r.ok) throw new Error(data.message || 'المنتج ما اتضافش، جرّب تاني.');
              return data;
            });
          })
          .then(function (data) {
            flyToCart(btn);
            setCartCount(data.count);
            var icon = btn.querySelector('i');
            if (!btn.fsIcon) btn.fsIcon = icon.className;
            var label = btn.querySelector('span');
            btn.classList.add('added');
            icon.className = 'bi bi-check-lg';
            if (label) label.textContent = 'اتضاف';
            if (navigator.vibrate) navigator.vibrate(12);
            clearTimeout(btn.fsTimer);
            btn.fsTimer = setTimeout(function () {
              btn.classList.remove('added');
              icon.className = btn.fsIcon;
              if (label) label.textContent = 'أضف للسلة';
            }, 1500);
          })
          .catch(function (err) { toast(err instanceof TypeError ? 'الاتصال وقع، جرّب تاني.' : err.message, true); })
          .then(function () { btn.disabled = false; });
      });
    });
  }

  function flyToCart(from) {
    if (reduceMotion) return;
    var target = document.querySelector('.fs-cart-target');
    if (!target) return;
    var a = from.getBoundingClientRect(), b = target.getBoundingClientRect();
    var dot = document.createElement('div');
    dot.className = 'fs-fly';
    dot.style.left = a.left + a.width / 2 - 11 + 'px';
    dot.style.top = a.top + 'px';
    document.body.appendChild(dot);
    requestAnimationFrame(function () {
      requestAnimationFrame(function () {
        dot.style.left = b.left + b.width / 2 - 11 + 'px';
        dot.style.top = b.top + b.height / 2 - 11 + 'px';
        dot.style.transform = 'scale(.4)';
      });
    });
    setTimeout(function () { dot.remove(); }, 650);
  }

  // Cart: set a line by the amount to spend instead of the weight.
  function initCartPriceEdit() {
    document.querySelectorAll('.fs-edit-price').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var form = document.getElementById(btn.dataset.target);
        form.hidden = !form.hidden;
        btn.setAttribute('aria-expanded', String(!form.hidden));
        if (!form.hidden) form.querySelector('input[name=amount]').select();
      });
    });
    document.querySelectorAll('.fs-price-form').forEach(function (form) {
      form.addEventListener('submit', function (e) {
        e.preventDefault();
        var error = form.querySelector('[data-error]');
        error.textContent = '';
        fetch(form.action, { method: 'POST', body: new FormData(form), headers: { 'X-Requested-With': 'XMLHttpRequest' } })
          .then(function (r) { return r.json(); })
          .then(function (data) {
            if (data.success) window.location.reload();
            else error.textContent = data.message || 'المبلغ ما اتغيرش.';
          })
          .catch(function () { error.textContent = 'الاتصال وقع، جرّب تاني.'; });
      });
    });
  }

  // Favourites live in this browser only.
  function initFavorites() {
    var KEY = 'fs_favorites', favs;
    try { favs = JSON.parse(localStorage.getItem(KEY) || '[]'); } catch (e) { favs = []; }
    if (!Array.isArray(favs)) favs = [];
    function paint(btn) {
      var on = favs.indexOf(btn.dataset.productId) > -1;
      btn.classList.toggle('active', on);
      btn.setAttribute('aria-pressed', String(on));
      btn.firstElementChild.className = 'bi ' + (on ? 'bi-heart-fill' : 'bi-heart');
    }
    document.querySelectorAll('.fs-fav-btn').forEach(function (btn) {
      paint(btn);
      btn.addEventListener('click', function () {
        var i = favs.indexOf(btn.dataset.productId);
        if (i > -1) favs.splice(i, 1); else favs.push(btn.dataset.productId);
        try { localStorage.setItem(KEY, JSON.stringify(favs)); } catch (e) { /* private mode */ }
        paint(btn);
      });
    });
  }

  // The conversation is kept in the server session; this only draws it.
  function initAIAssistant() {
    var panel = document.getElementById('fsAiPanel');
    if (!panel) return;

    var closeBtn = document.getElementById('fsAiClose');
    var resetBtn = document.getElementById('fsAiReset');
    var body = document.getElementById('fsAiBody');
    var input = document.getElementById('fsAiInput');
    var sendBtn = document.getElementById('fsAiSend');

    var opened = false;
    var historyLoaded = false;
    var sending = false; // guards against double-submit while a request is in flight

    function toggle(open) {
      opened = open !== undefined ? open : !opened;
      panel.classList.toggle('open', opened);
      if (opened) {
        loadHistoryOnce();
        // Bring the panel's own stacking context to the front and make sure
        // focus lands inside it — keeps it reliably interactive/selectable
        // even if something else on the page briefly grabbed focus.
        setTimeout(function () { if (input) input.focus(); }, 260);
      }
    }
    document.querySelectorAll('[data-ai-open]').forEach(function (b) {
      b.addEventListener('click', function () { toggle(); });
    });
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && opened) toggle(false); });
    if (closeBtn) closeBtn.addEventListener('click', function () { toggle(false); });
    if (resetBtn) {
      resetBtn.addEventListener('click', function () {
        var token = getToken();
        fetch('/AIAssistant/Reset', {
          method: 'POST',
          headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'X-Requested-With': 'XMLHttpRequest' },
          body: '__RequestVerificationToken=' + encodeURIComponent(token)
        }).catch(function () {}).then(function () {
          if (body) body.innerHTML = '';
          historyLoaded = false;
          seedGreeting();
        });
      });
    }

    function getToken() {
      var tokenInput = document.querySelector('#fsAiPanel input[name="__RequestVerificationToken"]');
      return tokenInput ? tokenInput.value : '';
    }

    function addMsg(text, who) {
      var el = document.createElement('div');
      el.className = 'fs-msg ' + (who === 'user' ? 'user' : 'bot');
      el.textContent = text;
      body.appendChild(el);
      body.scrollTop = body.scrollHeight;
      return el;
    }

    function addChips(options) {
      var row = document.createElement('div');
      row.className = 'fs-chip-row';
      options.forEach(function (opt) {
        var chip = document.createElement('button');
        chip.type = 'button';
        chip.className = 'fs-sugg-chip';
        chip.textContent = opt;
        // pointerup fires reliably on both mouse and touch even inside a
        // scrollable flex container, which is what previously made these
        // chips (and the panel's other selectable options) hard to tap
        // on some mobile browsers when a scroll gesture was in progress.
        chip.addEventListener('click', function () { handleUserMessage(opt); });
        row.appendChild(chip);
      });
      body.appendChild(row);
      body.scrollTop = body.scrollHeight;
    }

    function seedGreeting() {
      addMsg('أهلاً بيك. اسألني عن أي فاكهة وهساعدك تختار.', 'bot');
      addChips(['إيه المتوفر النهارده؟', 'رشحلي فاكهة للعصير', 'في عروض دلوقتي؟']);
    }

    // Rebuilds the visible transcript from the server-side conversation the
    // first time the panel is opened on this page load. If there's no prior
    // history (new session / just reset), falls back to the greeting.
    function loadHistoryOnce() {
      if (historyLoaded) return;
      historyLoaded = true;

      if (!window.fetch) { seedGreeting(); return; }

      fetch('/AIAssistant/History', { headers: { 'X-Requested-With': 'XMLHttpRequest' } })
        .then(function (r) { return r.ok ? r.json() : Promise.reject(); })
        .then(function (data) {
          var turns = (data && data.turns) || [];
          if (!turns.length) { seedGreeting(); return; }
          body.innerHTML = '';
          turns.forEach(function (t) {
            addMsg(t.text, t.role === 'user' ? 'user' : 'bot');
          });
        })
        .catch(function () { seedGreeting(); });
    }

    function typingIndicator() {
      var t = document.createElement('div');
      t.className = 'fs-typing';
      t.innerHTML = '<span></span><span></span><span></span>';
      body.appendChild(t);
      body.scrollTop = body.scrollHeight;
      return t;
    }

    function addProductCards(products) {
      var wrap = document.createElement('div');
      wrap.className = 'fs-ai-products';
      products.forEach(function (p) {
        var a = document.createElement('a');
        a.className = 'fs-ai-pcard';
        a.href = '/Products/Details/' + encodeURIComponent(p.id);

        var price = p.hasOffer ? '<s>' + money(p.price) + '</s><em>' + money(p.offerPrice) + '</em>' : '<em>' + money(p.price) + '</em>';
        a.innerHTML = '<img alt="">' +
          '<div class="flex-grow-1"><b></b>' + price + (p.inStock ? '' : ' <small>نفد</small>') + '</div><i class="bi bi-chevron-left"></i>';
        var img = a.querySelector('img');
        img.src = p.image || '/img/logo.svg';
        if (!p.image) img.className = 'ph';
        a.querySelector('b').textContent = p.name;
        wrap.appendChild(a);
      });
      body.appendChild(wrap);
      body.scrollTop = body.scrollHeight;
    }

    function handleUserMessage(text) {
      if (!text || !text.trim() || sending) return;
      sending = true;
      if (sendBtn) sendBtn.disabled = true;

      addMsg(text, 'user');
      if (input) input.value = '';
      var typing = typingIndicator();

      function done() {
        sending = false;
        if (sendBtn) sendBtn.disabled = false;
      }

      if (!window.fetch) {
        typing.remove();
        addMsg('المتصفح ده قديم، جرّب متصفح أحدث.', 'bot');
        done();
        return;
      }

      var token = getToken();
      var body_ = 'message=' + encodeURIComponent(text) + '&__RequestVerificationToken=' + encodeURIComponent(token);

      fetch('/AIAssistant/Ask', {
        method: 'POST',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded', 'X-Requested-With': 'XMLHttpRequest' },
        body: body_
      })
        .then(function (r) { return r.ok ? r.json() : Promise.reject(); })
        .then(function (data) {
          typing.remove();
          addMsg(data.reply || 'تمام!', 'bot');
          if (data.products && data.products.length) addProductCards(data.products);
          done();
        })
        .catch(function () {
          typing.remove();
          addMsg('الاتصال وقع. جرّب تاني كمان شوية.', 'bot');
          done();
        });
    }

    if (sendBtn) sendBtn.addEventListener('click', function () { handleUserMessage(input.value); });
    if (input) {
      input.addEventListener('keydown', function (e) {
        // isComposing guards against submitting mid-IME-composition (Arabic
        // input methods / predictive keyboards on mobile) which previously
        // could swallow the Enter keystroke or submit garbled text.
        if (e.key === 'Enter' && !e.isComposing) {
          e.preventDefault();
          handleUserMessage(input.value);
        }
      });
    }
  }

})();

// A product photo whose file is gone shows the shop's logo instead of a broken-image icon.
(() => {
    const fix = img => {
        if (!(img instanceof HTMLImageElement) || !img.src.includes('/images/products/')) return;
        img.removeAttribute('srcset');
        img.src = '/img/logo.svg';
        img.classList.add('ph');
    };
    document.addEventListener('error', e => fix(e.target), true);
    document.querySelectorAll('img').forEach(i => { if (i.complete && !i.naturalWidth && i.currentSrc) fix(i); });
})();
