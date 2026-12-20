// The app's only script (SPEC §6.8: no inline scripts or hx-on, so the CSP can forbid them).

// Send the antiforgery token with every HTMX request.
document.addEventListener("htmx:configRequest", function (e) {
    e.detail.headers["RequestVerificationToken"] =
        document.querySelector('meta[name="antiforgery-token"]').content;
});

// Editor: remove an ingredient or step row.
document.addEventListener("click", function (e) {
    var button = e.target.closest(".remove-row");
    if (button) {
        button.closest(".row").remove();
    }
});
