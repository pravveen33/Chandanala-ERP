(function () {
    const STORAGE_KEY = "chandanala.ui.prefs.v1";
    const DEFAULTS = {
        elderlyMode: false,
        highContrast: false,
        density: "comfortable"
    };

    function normalizePrefs(raw) {
        return {
            elderlyMode: Boolean(raw && raw.elderlyMode),
            highContrast: Boolean(raw && raw.highContrast),
            density: raw && raw.density === "compact" ? "compact" : "comfortable"
        };
    }

    function getPrefs() {
        try {
            const json = window.localStorage.getItem(STORAGE_KEY);
            if (!json) {
                return { ...DEFAULTS };
            }
            return normalizePrefs(JSON.parse(json));
        } catch {
            return { ...DEFAULTS };
        }
    }

    function applyPrefs(prefs) {
        if (!document.body) {
            return;
        }
        const normalized = normalizePrefs(prefs);
        document.body.classList.toggle("mode-elderly", normalized.elderlyMode);
        document.body.classList.toggle("mode-high-contrast", normalized.highContrast);
        document.body.classList.toggle("density-compact", normalized.density === "compact");
    }

    function savePrefs(prefs) {
        const normalized = normalizePrefs(prefs);
        try {
            window.localStorage.setItem(STORAGE_KEY, JSON.stringify(normalized));
        } catch {
            // Ignore storage errors (private mode / quota).
        }
        applyPrefs(normalized);
        return normalized;
    }

    window.chandanalaUiPrefs = {
        storageKey: STORAGE_KEY,
        getPrefs: getPrefs,
        savePrefs: savePrefs,
        applyPrefs: applyPrefs
    };

    if (document.body) {
        applyPrefs(getPrefs());
    } else {
        document.addEventListener("DOMContentLoaded", function () {
            applyPrefs(getPrefs());
        });
    }
})();
