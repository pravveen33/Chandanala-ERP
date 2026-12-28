(function () {
    let activeRef = null;

    function isEditableTarget(target) {
        if (!target || !target.tagName) {
            return false;
        }
        const tag = target.tagName.toLowerCase();
        return tag === "input" || tag === "textarea" || tag === "select" || target.isContentEditable;
    }

    function resolveAction(e) {
        const key = e.key;
        if (e.altKey && key && key.toLowerCase() === "n") return "new";
        if (key === "F2") return "focus-search";
        if (key === "F4") return "add-line";
        if (key === "F8") return "hold";
        if (key === "F9") return "save";
        if ((e.ctrlKey || e.metaKey) && key === "Enter") return "save";
        if (key === "Escape") return "escape";
        return null;
    }

    function onKeyDown(e) {
        if (!activeRef) {
            return;
        }

        const action = resolveAction(e);
        if (!action) {
            if (isEditableTarget(e.target)) {
                return;
            }
            return;
        }

        e.preventDefault();
        activeRef.invokeMethodAsync("HandleBillingShortcut", action).catch(function () { });
    }

    window.chandanalaBillingShortcuts = {
        register: function (dotNetRef) {
            activeRef = dotNetRef;
            document.removeEventListener("keydown", onKeyDown);
            document.addEventListener("keydown", onKeyDown);
        },
        unregister: function () {
            document.removeEventListener("keydown", onKeyDown);
            activeRef = null;
        },
        focusElement: function (selector) {
            if (!selector) {
                return;
            }
            const el = document.querySelector(selector);
            if (el && typeof el.focus === "function") {
                el.focus();
            }
        }
    };
})();
