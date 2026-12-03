// Behaviour for elements marked with data attributes; kept out of the markup so the
// Content Security Policy can forbid inline script. Every feature here is an
// enhancement: pages and forms work without JavaScript.
(function () {
    'use strict';

    var themeKey = 'mediguard-theme';

    function setTheme(theme) {
        document.documentElement.setAttribute('data-bs-theme', theme);
        try {
            localStorage.setItem(themeKey, theme);
        } catch (e) {
            // The theme still changes for this page when storage is unavailable.
        }
        document.querySelectorAll('[data-theme-toggle]').forEach(function (button) {
            var next = theme === 'dark' ? 'light' : 'dark';
            button.setAttribute('aria-label', 'Switch to ' + next + ' theme');
            button.setAttribute('title', 'Switch to ' + next + ' theme');
        });
    }

    // Labels the toggle for the current theme on load.
    setTheme(document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'dark' : 'light');

    document.addEventListener('click', function (event) {
        if (event.target.closest('[data-print]')) {
            window.print();
            return;
        }

        if (event.target.closest('[data-theme-toggle]')) {
            var current = document.documentElement.getAttribute('data-bs-theme');
            setTheme(current === 'dark' ? 'light' : 'dark');
            return;
        }

        var reveal = event.target.closest('[data-password-toggle]');
        if (reveal) {
            var input = document.getElementById(reveal.getAttribute('data-password-toggle'));
            if (input) {
                var show = input.type === 'password';
                input.type = show ? 'text' : 'password';
                reveal.setAttribute('aria-pressed', show ? 'true' : 'false');
                reveal.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
                input.focus();
            }
        }
    });

    // Forms marked data-confirm ask for confirmation in a modal before submitting.
    var confirmedForm = null;

    function confirmSubmit(form) {
        var modalElement = document.getElementById('confirmModal');
        if (!modalElement || !window.bootstrap) {
            return window.confirm(form.getAttribute('data-confirm'));
        }

        modalElement.querySelector('[data-confirm-title]').textContent = form.getAttribute('data-confirm-title') || 'Please confirm';
        modalElement.querySelector('[data-confirm-message]').textContent = form.getAttribute('data-confirm');
        var accept = modalElement.querySelector('[data-confirm-accept]');
        accept.textContent = form.getAttribute('data-confirm-button') || 'Confirm';
        accept.className = 'btn ' + (form.hasAttribute('data-confirm-danger') ? 'btn-danger' : 'btn-primary');
        accept.onclick = function () {
            confirmedForm = form;
            bootstrap.Modal.getOrCreateInstance(modalElement).hide();
            if (form.requestSubmit) {
                form.requestSubmit();
            } else {
                form.submit();
            }
        };
        bootstrap.Modal.getOrCreateInstance(modalElement).show();
        return false;
    }

    function isValid(form) {
        // Respect client-side validation when jQuery Validation is loaded on the page.
        if (window.jQuery && window.jQuery(form).valid) {
            return window.jQuery(form).valid();
        }
        return form.checkValidity ? form.checkValidity() : true;
    }

    document.addEventListener('submit', function (event) {
        var form = event.target;
        if (!(form instanceof HTMLFormElement)) {
            return;
        }

        if (form.hasAttribute('data-confirm') && confirmedForm !== form) {
            event.preventDefault();
            if (confirmSubmit(form)) {
                confirmedForm = form;
                if (form.requestSubmit) {
                    form.requestSubmit();
                } else {
                    form.submit();
                }
            }
            return;
        }
        confirmedForm = null;

        if (event.defaultPrevented || !isValid(form)) {
            return;
        }

        // Shows progress and prevents double submission on slow requests.
        var button = form.querySelector('[data-loading-text]');
        if (button) {
            window.setTimeout(function () {
                button.classList.add('is-loading');
                button.setAttribute('aria-busy', 'true');
                button.disabled = true;
                var label = button.querySelector('.btn-label');
                if (label) {
                    label.textContent = button.getAttribute('data-loading-text');
                }
            }, 0);
        }
    });

    // Brings a server-side error that is further down the page into view (e.g. a refused decision).
    var problem = document.querySelector('[data-scroll-into-view]');
    if (problem) {
        problem.scrollIntoView({ block: 'center' });
    }

    // Restores buttons when the page is shown again from the back/forward cache.
    window.addEventListener('pageshow', function (event) {
        if (!event.persisted) {
            return;
        }
        document.querySelectorAll('[data-loading-text].is-loading').forEach(function (button) {
            button.classList.remove('is-loading');
            button.removeAttribute('aria-busy');
            button.disabled = false;
            var label = button.querySelector('.btn-label');
            if (label && button.hasAttribute('data-label')) {
                label.textContent = button.getAttribute('data-label');
            }
        });
    });
})();
