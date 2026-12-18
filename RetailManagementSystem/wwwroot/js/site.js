// App shell behaviour: sidebar collapse (desktop), off-canvas drawer (mobile), dismissible notices.
(function () {
    'use strict';
    var root = document.documentElement;
    var sidebar = document.getElementById('sidebar');
    var toggle = document.querySelector('[data-drawer-toggle]');
    var collapseBtn = document.querySelector('[data-sidebar-collapse]');
    var mobile = window.matchMedia('(max-width: 767px)');

    // ---- Desktop: collapse to icon rail, remembered across pages ----
    function syncCollapseLabel() {
        if (!collapseBtn) return;
        var collapsed = root.classList.contains('sidebar-collapsed');
        collapseBtn.setAttribute('aria-label', collapsed ? 'Expand sidebar' : 'Collapse sidebar');
        collapseBtn.setAttribute('aria-expanded', collapsed ? 'false' : 'true');
    }
    if (collapseBtn) {
        collapseBtn.addEventListener('click', function () {
            var collapsed = root.classList.toggle('sidebar-collapsed');
            try { localStorage.setItem('sidebar-collapsed', collapsed ? '1' : '0'); } catch (e) { }
            syncCollapseLabel();
        });
        syncCollapseLabel();
    }

    // ---- Mobile: drawer ----
    function setDrawer(open) {
        root.classList.toggle('drawer-open', open);
        if (toggle) {
            toggle.setAttribute('aria-expanded', open ? 'true' : 'false');
            toggle.setAttribute('aria-label', open ? 'Close menu' : 'Open menu');
        }
        if (open) {
            var first = sidebar && sidebar.querySelector('.nav-link.is-active, .nav-link, a');
            if (first) setTimeout(function () { first.focus(); }, 60);
        } else if (toggle && sidebar && sidebar.contains(document.activeElement)) {
            toggle.focus();
        }
    }
    if (toggle) toggle.addEventListener('click', function () { setDrawer(!root.classList.contains('drawer-open')); });
    document.querySelectorAll('[data-drawer-close]').forEach(function (el) {
        el.addEventListener('click', function () { setDrawer(false); });
    });
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape' && root.classList.contains('drawer-open')) setDrawer(false);
    });
    if (sidebar) {
        sidebar.addEventListener('click', function (e) {
            if (mobile.matches && e.target.closest('a')) setDrawer(false);
        });
    }
    var onChange = function () { if (!mobile.matches) setDrawer(false); };
    if (mobile.addEventListener) mobile.addEventListener('change', onChange); else mobile.addListener(onChange);

    // ---- Forms: block double submits (a second POST for the same user/sale races the first one) ----
    document.addEventListener('submit', function (e) {
        var form = e.target;
        if (!(form instanceof HTMLFormElement) || (form.method || '').toLowerCase() !== 'post') return;
        if (form.dataset.submitting === '1') { e.preventDefault(); return; }
        var submitter = e.submitter;
        // Wait until every submit handler (confirm dialogs, pos.js checks) has run.
        setTimeout(function () {
            if (e.defaultPrevented) return;
            form.dataset.submitting = '1';
            if (submitter && submitter.tagName === 'BUTTON') submitter.setAttribute('aria-busy', 'true');
        }, 0);
    });
    // Page restored from the back/forward cache: make its forms usable again.
    window.addEventListener('pageshow', function () {
        document.querySelectorAll('form[data-submitting]').forEach(function (f) { delete f.dataset.submitting; });
        document.querySelectorAll('button[aria-busy="true"]').forEach(function (b) { b.removeAttribute('aria-busy'); });
    });

    // ---- Light / dark theme ----
    var themeBtn = document.querySelector('[data-theme-toggle]');
    function syncThemeLabel() {
        if (!themeBtn) return;
        var dark = root.getAttribute('data-theme') === 'dark';
        themeBtn.setAttribute('aria-label', dark ? 'Switch to light mode' : 'Switch to dark mode');
        themeBtn.setAttribute('aria-pressed', dark ? 'true' : 'false');
    }
    if (themeBtn) {
        themeBtn.addEventListener('click', function () {
            var next = root.getAttribute('data-theme') === 'dark' ? 'light' : 'dark';
            var apply = function () { root.setAttribute('data-theme', next); syncThemeLabel(); };
            try { localStorage.setItem('theme', next); } catch (e) { }
            // Smooth cross-fade between themes where View Transitions are supported.
            if (document.startViewTransition && !window.matchMedia('(prefers-reduced-motion: reduce)').matches) document.startViewTransition(apply);
            else apply();
        });
        syncThemeLabel();
    }

    // ---- Intro splash ("Market El3omda" letter by letter) ----
    var intro = document.getElementById('intro');
    if (intro && !intro.hidden) {
        var timers = [];
        var finish = function () {
            timers.forEach(clearTimeout);
            intro.classList.add('is-done');
            root.classList.remove('intro-on');
            setTimeout(function () { intro.remove(); }, 520);
        };
        var leave = function () {
            if (intro.classList.contains('is-out')) return;
            intro.classList.add('is-out');
            timers.push(setTimeout(finish, 1250));
        };
        timers.push(setTimeout(leave, 2900));
        intro.addEventListener('click', function (e) { if (e.target.closest('[data-intro-skip]')) finish(); else leave(); });
        document.addEventListener('keydown', function onKey(e) {
            if (!document.body.contains(intro)) { document.removeEventListener('keydown', onKey); return; }
            if (e.key === 'Escape' || e.key === 'Enter' || e.key === ' ') { e.preventDefault(); finish(); }
        });
    }

    // ---- Notices: dismiss with a short fade ----
    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-dismiss-notice]');
        if (!btn) return;
        var notice = btn.closest('.notice');
        if (!notice) return;
        notice.classList.add('is-leaving');
        setTimeout(function () { notice.remove(); }, 170);
    });
})();
