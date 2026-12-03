// Applies the saved colour theme before the page is drawn, so there is no flash of the
// wrong theme. Loaded synchronously in <head>; kept separate from site.js because the
// Content Security Policy forbids inline script. Light is the default.
(function () {
    var theme = 'light';
    try {
        if (localStorage.getItem('mediguard-theme') === 'dark') {
            theme = 'dark';
        }
    } catch (e) {
        // Storage can be unavailable (private mode, blocked site data); keep the default.
    }
    document.documentElement.setAttribute('data-bs-theme', theme);
})();
