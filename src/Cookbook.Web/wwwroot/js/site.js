// The app's only script (SPEC §6.8: no inline scripts or hx-on, so the CSP can forbid them).
// Loaded in <head> without defer, so the theme is set before the page paints.

// Dark mode follows the system setting (SPEC §6.6).
(function () {
    var dark = window.matchMedia("(prefers-color-scheme: dark)");
    function apply() {
        document.documentElement.setAttribute("data-bs-theme", dark.matches ? "dark" : "light");
    }
    apply();
    dark.addEventListener("change", apply);
})();

// Send the antiforgery token with every HTMX request.
document.addEventListener("htmx:configRequest", function (e) {
    e.detail.headers["RequestVerificationToken"] =
        document.querySelector('meta[name="antiforgery-token"]').content;
});

// Editor: remove an ingredient or step row.
document.addEventListener("click", function (e) {
    var button = e.target.closest(".remove-row");
    if (button) {
        button.closest(".editor-row").remove();
    }
});
