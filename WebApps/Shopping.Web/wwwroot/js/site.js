// Small progressive enhancements; every page works without them.
(function () {
    'use strict';

    // Dropdown menus are <details data-menu>: close them on outside click or Escape
    document.addEventListener('click', function (e) {
        document.querySelectorAll('details[data-menu][open]').forEach(function (menu) {
            if (!menu.contains(e.target)) menu.removeAttribute('open');
        });
    });
    document.addEventListener('keydown', function (e) {
        if (e.key !== 'Escape') return;
        document.querySelectorAll('details[data-menu][open]').forEach(function (menu) {
            menu.removeAttribute('open');
            menu.querySelector('summary')?.focus();
        });
    });

    // Panels that start open on desktop but collapsed on small screens: <details open data-collapse-below="1024">
    document.querySelectorAll('details[data-collapse-below]').forEach(function (panel) {
        if (window.innerWidth < parseInt(panel.dataset.collapseBelow, 10)) panel.removeAttribute('open');
    });

    // Quantity steppers: <div data-stepper><button data-step="-1"><input><button data-step="1"></div>
    document.querySelectorAll('[data-stepper]').forEach(function (stepper) {
        var input = stepper.querySelector('input');
        stepper.querySelectorAll('[data-step]').forEach(function (button) {
            button.addEventListener('click', function () {
                var min = parseInt(input.min || '1', 10);
                var max = parseInt(input.max || '100', 10);
                var value = (parseInt(input.value, 10) || min) + parseInt(button.dataset.step, 10);
                input.value = Math.min(max, Math.max(min, value));
            });
        });
    });

    // Image gallery: <img data-gallery-main> and buttons with data-gallery-src
    document.querySelectorAll('[data-gallery-src]').forEach(function (thumb) {
        thumb.addEventListener('click', function () {
            var main = document.querySelector('[data-gallery-main]');
            if (main) main.src = thumb.dataset.gallerySrc;
            document.querySelectorAll('[data-gallery-src]').forEach(function (t) {
                t.setAttribute('aria-current', t === thumb ? 'true' : 'false');
            });
        });
    });

    // Confirm before destructive submits: <form data-confirm="Are you sure?">
    document.querySelectorAll('form[data-confirm]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            if (!window.confirm(form.dataset.confirm)) e.preventDefault();
        });
    });

    // Prevent double submits on slow requests (e.g. placing an order)
    document.querySelectorAll('form[data-once]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            if (e.defaultPrevented || !form.checkValidity()) return;
            form.querySelectorAll('button[type=submit]').forEach(function (b) {
                b.disabled = true;
                if (b.dataset.busy) b.textContent = b.dataset.busy;
            });
        });
    });
})();
