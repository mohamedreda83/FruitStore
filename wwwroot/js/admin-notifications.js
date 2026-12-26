// Admin real-time notifications: new orders, new users, user-side errors.
// Talks to /hubs/admin-notifications (SignalR) for live push, and to
// /Admin/RecentNotifications + /Admin/MarkNotificationRead(All) for the
// persisted history so the bell still shows the right count after a reload.
(function () {
    "use strict";

    var ICONS = {
        NewOrder: { icon: "bi-bag-check-fill", color: "text-success" },
        NewUser: { icon: "bi-person-plus-fill", color: "text-primary" },
        UserSideError: { icon: "bi-exclamation-triangle-fill", color: "text-danger" },
        SupportMessage: { icon: "bi-chat-dots-fill", color: "text-primary" },
        Payment: { icon: "bi-phone-fill", color: "text-success" },
        Game: { icon: "bi-trophy-fill", color: "text-warning" },
        OrderFailed: { icon: "bi-x-circle-fill", color: "text-danger" }
    };

    function iconFor(type) {
        return ICONS[type] || { icon: "bi-bell-fill", color: "text-secondary" };
    }

    function timeAgo(iso) {
        // The database returns UTC times without a zone marker.
        if (!/(Z|[+-]\d\d:\d\d)$/.test(iso)) iso += "Z";
        var diffMs = Date.now() - new Date(iso).getTime();
        var mins = Math.floor(diffMs / 60000);
        if (mins < 1) return "الآن";
        if (mins < 60) return mins + " د";
        var hrs = Math.floor(mins / 60);
        if (hrs < 24) return hrs + " س";
        return Math.floor(hrs / 24) + " ي";
    }

    function getToken() {
        var el = document.querySelector('.notif-token input[name="__RequestVerificationToken"]');
        return el ? el.value : "";
    }

    function postForm(url, data) {
        var body = new URLSearchParams(data || {});
        body.append("__RequestVerificationToken", getToken());
        return fetch(url, {
            method: "POST",
            headers: { "Content-Type": "application/x-www-form-urlencoded" },
            body: body.toString()
        });
    }

    // Titles and messages contain names typed by customers: never put them in HTML unescaped.
    function esc(value) {
        var d = document.createElement("div");
        d.textContent = value == null ? "" : String(value);
        return d.innerHTML;
    }

    // Only links inside this site ("/Admin/..."), never "javascript:" or "//other-site".
    function safeUrl(url) {
        return typeof url === "string" && /^\/(?![\/\\])/.test(url) ? url : "";
    }

    function renderItem(n) {
        var meta = iconFor(n.type);
        var a = document.createElement("a");
        a.href = safeUrl(n.url) || "#";
        a.className = "dropdown-item d-flex gap-2 align-items-start py-2 border-bottom notif-item" + (n.isRead ? "" : " bg-light");
        a.dataset.id = n.id;
        a.innerHTML =
            '<i class="bi ' + meta.icon + " " + meta.color + ' mt-1"></i>' +
            '<div class="flex-grow-1" style="white-space:normal">' +
                '<div class="small fw-semibold">' + esc(n.title) + "</div>" +
                '<div class="small text-muted">' + esc(n.message) + "</div>" +
                '<div class="small text-muted" style="font-size:.7rem">' + timeAgo(n.createdAt) + "</div>" +
            "</div>";
        a.addEventListener("click", function (e) {
            if (!n.isRead) {
                n.isRead = true;
                postForm("/Admin/MarkNotificationRead", { id: n.id }).catch(function () {});
                updateBadge(-1);
                a.classList.remove("bg-light");
            }
            if (!safeUrl(n.url)) e.preventDefault();
        });
        return a;
    }

    function updateBadge(delta, absolute) {
        document.querySelectorAll(".notif-badge").forEach(function (badge) {
            var current = absolute !== undefined ? absolute : (parseInt(badge.textContent, 10) || 0) + delta;
            current = Math.max(0, current);
            badge.textContent = current > 99 ? "99+" : String(current);
            badge.classList.toggle("d-none", current === 0);
        });
    }

    function prependToLists(n) {
        document.querySelectorAll(".notif-list").forEach(function (list) {
            var empty = list.querySelector(".notif-empty");
            if (empty) empty.remove();
            list.insertBefore(renderItem(n), list.firstChild);
        });
    }

    function loadRecent() {
        fetch("/Admin/RecentNotifications")
            .then(function (r) { return r.json(); })
            .then(function (data) {
                updateBadge(0, data.unreadCount);
                document.querySelectorAll(".notif-list").forEach(function (list) {
                    list.innerHTML = "";
                    if (!data.notifications.length) {
                        list.innerHTML = '<div class="text-center text-muted small py-4 notif-empty">لا توجد إشعارات</div>';
                        return;
                    }
                    data.notifications.forEach(function (n) { list.appendChild(renderItem(n)); });
                });
            })
            .catch(function () {});
    }

    function showToast(n) {
        var container = document.getElementById("notifToastContainer");
        if (!container) return;
        var meta = iconFor(n.type);
        var toastEl = document.createElement("div");
        toastEl.className = "toast align-items-center border-0 shadow";
        toastEl.setAttribute("role", "alert");
        toastEl.innerHTML =
            '<div class="d-flex">' +
                '<div class="toast-body"><i class="bi ' + meta.icon + " " + meta.color + ' me-2"></i><strong>' + esc(n.title) + "</strong><br>" +
                '<span class="small">' + esc(n.message) + "</span></div>" +
                '<button type="button" class="btn-close me-2 m-auto" data-bs-dismiss="toast"></button>' +
            "</div>";
        container.appendChild(toastEl);
        var toast = new bootstrap.Toast(toastEl, { delay: 6000 });
        toast.show();
        toastEl.addEventListener("hidden.bs.toast", function () { toastEl.remove(); });
    }

    // A short, unobtrusive two-tone chime synthesized on the fly — no audio
    // asset to ship, and it respects browsers' autoplay rules since it only
    // ever fires in response to a live SignalR push.
    function playChime() {
        try {
            var ctx = new (window.AudioContext || window.webkitAudioContext)();
            [880, 1320].forEach(function (freq, i) {
                var osc = ctx.createOscillator();
                var gain = ctx.createGain();
                osc.frequency.value = freq;
                osc.type = "sine";
                gain.gain.setValueAtTime(0.0001, ctx.currentTime + i * 0.12);
                gain.gain.linearRampToValueAtTime(0.15, ctx.currentTime + i * 0.12 + 0.02);
                gain.gain.exponentialRampToValueAtTime(0.0001, ctx.currentTime + i * 0.12 + 0.3);
                osc.connect(gain).connect(ctx.destination);
                osc.start(ctx.currentTime + i * 0.12);
                osc.stop(ctx.currentTime + i * 0.12 + 0.3);
            });
        } catch (e) { /* ignore — sound is a nice-to-have, never block on it */ }
    }

    document.addEventListener("DOMContentLoaded", function () {
        loadRecent();

        document.querySelectorAll(".notif-mark-all").forEach(function (btn) {
            btn.addEventListener("click", function () {
                postForm("/Admin/MarkAllNotificationsRead").then(function () {
                    document.querySelectorAll(".notif-item.bg-light").forEach(function (el) { el.classList.remove("bg-light"); });
                    updateBadge(0, 0);
                }).catch(function () {});
            });
        });

        if (typeof signalR === "undefined") return;

        var connection = new signalR.HubConnectionBuilder()
            .withUrl("/hubs/admin-notifications")
            .withAutomaticReconnect()
            .build();

        connection.on("ReceiveNotification", function (n) {
            prependToLists(n);
            updateBadge(1);
            showToast(n);
            playChime();
        });

        connection.start().catch(function (err) { console.error("Admin notifications hub failed to connect:", err); });
    });
})();
