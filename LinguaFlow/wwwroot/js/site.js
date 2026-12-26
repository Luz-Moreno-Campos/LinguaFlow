// Back button: go to the previous page of this site; without one (a page opened directly), go to the home page.
document.addEventListener("click", function (event) {
    var link = event.target.closest("[data-lf-back]");

    if (!link) {
        return;
    }

    if (window.history.length > 1 && document.referrer.indexOf(window.location.origin) === 0) {
        event.preventDefault();
        window.history.back();
    }
});
