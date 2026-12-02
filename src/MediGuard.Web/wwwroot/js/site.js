// Behaviour for elements marked with data attributes; kept out of the markup so the
// Content Security Policy can forbid inline script.
document.addEventListener('click', event => {
    if (event.target.closest('[data-print]')) {
        window.print();
    }
});
