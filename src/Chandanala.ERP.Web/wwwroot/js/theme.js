(function () {
    const THEME_KEY = "erp-theme";
    const VALID_MODES = new Set(["light", "dark", "system"]);
    const mediaQuery = window.matchMedia
        ? window.matchMedia("(prefers-color-scheme: dark)")
        : null;

    function normalizeMode(mode) {
        return VALID_MODES.has(mode) ? mode : "system";
    }

    function resolveTheme(mode) {
        const normalized = normalizeMode(mode);
        if (normalized === "system") {
            return mediaQuery && mediaQuery.matches ? "dark" : "light";
        }
        return normalized;
    }

    function applyTheme(mode) {
        const resolved = resolveTheme(mode);
        document.documentElement.setAttribute("data-theme", resolved);
        document.documentElement.setAttribute("data-bs-theme", resolved);
        document.documentElement.setAttribute("data-theme-mode", normalizeMode(mode));
        return resolved;
    }

    function getTheme() {
        try {
            return normalizeMode(window.localStorage.getItem(THEME_KEY));
        } catch {
            return "system";
        }
    }

    function setTheme(mode) {
        const normalized = normalizeMode(mode);
        try {
            window.localStorage.setItem(THEME_KEY, normalized);
        } catch {
            // Ignore storage errors (private browsing / quota).
        }
        applyTheme(normalized);
        return normalized;
    }

    function onSystemThemeChange() {
        if (getTheme() === "system") {
            applyTheme("system");
        }
    }

    if (mediaQuery) {
        if (typeof mediaQuery.addEventListener === "function") {
            mediaQuery.addEventListener("change", onSystemThemeChange);
        } else if (typeof mediaQuery.addListener === "function") {
            mediaQuery.addListener(onSystemThemeChange);
        }
    }

    window.erpTheme = {
        getTheme: getTheme,
        setTheme: setTheme,
        applyTheme: applyTheme
    };

    applyTheme(getTheme());
})();
