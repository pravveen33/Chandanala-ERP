(function () {
    const PREFS_STORAGE_NAME = "chandanala.ui.prefs.v1";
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
            const json = window.localStorage.getItem(PREFS_STORAGE_NAME);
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
            window.localStorage.setItem(PREFS_STORAGE_NAME, JSON.stringify(normalized));
        } catch {
            // Ignore storage errors (private mode / quota).
        }
        applyPrefs(normalized);
        return normalized;
    }

    window.chandanalaUiPrefs = {
        storageKey: PREFS_STORAGE_NAME,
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
