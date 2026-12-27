(function () {
    let activeRef = null;

    function onKeyDown(e) {
        if ((e.ctrlKey || e.metaKey) && e.key && e.key.toLowerCase() === "k") {
            e.preventDefault();
            if (activeRef) {
                activeRef.invokeMethodAsync("OpenModal").catch(function () { });
            }
        } else if (e.key === "Escape") {
            if (activeRef) {
                activeRef.invokeMethodAsync("CloseModal").catch(function () { });
            }
        }
    }

    window.chandanalaQuickSearch = {
        register: function (dotNetRef) {
            activeRef = dotNetRef;
            document.removeEventListener("keydown", onKeyDown);
            document.addEventListener("keydown", onKeyDown);
        },
        unregister: function () {
            document.removeEventListener("keydown", onKeyDown);
            activeRef = null;
        }
    };
})();
