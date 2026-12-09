(function () {
    var menu = document.getElementById("adminMenu");
    var toggle = document.getElementById("adminMenuToggle");
    if (!menu || !toggle) return;

    var KEY = "adminMenuOpen";

    function setOpen(open) {
        menu.classList.toggle("open", open);
        toggle.setAttribute("aria-expanded", open);
        try { localStorage.setItem(KEY, open ? "1" : "0"); } catch (e) { }
    }

    try {
        var saved = localStorage.getItem(KEY);
        if (saved !== null) setOpen(saved === "1");
    } catch (e) { }

    toggle.addEventListener("click", function () {
        setOpen(!menu.classList.contains("open"));
    });
})();