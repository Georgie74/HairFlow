(() => {
    const root = document.querySelector("[data-catalog-search]");
    if (!root) return;

    const trigger = root.querySelector("[data-catalog-search-open]");
    const panel = root.querySelector("[data-catalog-search-panel]");
    const search = root.querySelector("[data-catalog-search-input]");
    const closeButton = root.querySelector("[data-catalog-search-close]");
    if (!trigger || !panel || !search || !closeButton) return;

    let suppressFocusOpen = false;

    const closePanel = (restoreFocus = false) => {
        if (panel.hidden) return;
        panel.hidden = true;
        trigger.setAttribute("aria-expanded", "false");
        if (restoreFocus) {
            suppressFocusOpen = true;
            trigger.focus();
            window.requestAnimationFrame(() => {
                suppressFocusOpen = false;
            });
        }
    };

    const openPanel = () => {
        if (!panel.hidden) return;
        panel.hidden = false;
        trigger.setAttribute("aria-expanded", "true");
        search.focus({ preventScroll: true });
    };

    trigger.addEventListener("focus", () => {
        if (!suppressFocusOpen) openPanel();
    });
    trigger.addEventListener("click", openPanel);
    closeButton.addEventListener("click", () => closePanel(true));

    root.addEventListener("focusout", () => {
        window.setTimeout(() => {
            if (!root.contains(document.activeElement)) closePanel();
        }, 0);
    });

    document.addEventListener("pointerdown", event => {
        if (!panel.hidden && !root.contains(event.target)) closePanel();
    });

    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && !panel.hidden) {
            event.preventDefault();
            closePanel(true);
        }
    });
})();
