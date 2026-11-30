// Shared helpers: antiforgery token, double-submit protection and the notification bell.
(function () {
    const token = () =>
        document.querySelector('#antiforgery input[name="__RequestVerificationToken"]')?.value ?? '';

    window.playon = { token };
})();

// Disables the submit buttons of a form as soon as it is submitted, so that a double click cannot
// join, create or save twice.
(function () {
    const lockAttribute = 'data-submit-locked';
    const submitButtons = 'button[type="submit"], button:not([type]), input[type="submit"]';

    document.addEventListener('submit', function (event) {
        const form = event.target;

        if (!(form instanceof HTMLFormElement) || form.method.toLowerCase() === 'get') return;

        // Client validation and confirm() dialogs cancel the event first, so look at it afterwards.
        setTimeout(function () {
            if (event.defaultPrevented) return;

            form.querySelectorAll(submitButtons).forEach(function (button) {
                if (button.disabled) return;

                button.disabled = true;
                button.setAttribute(lockAttribute, '');
            });
        }, 0);
    });

    // Going back can restore the page from the browser cache with the buttons still disabled.
    window.addEventListener('pageshow', function () {
        document.querySelectorAll('[' + lockAttribute + ']').forEach(function (button) {
            button.disabled = false;
            button.removeAttribute(lockAttribute);
        });
    });
})();

// Keeps the unread count of the notification bell up to date. The server renders the first value.
(function () {
    const bell = document.getElementById('bell');
    if (!bell) return;

    const count = document.getElementById('bell-count');
    const url = bell.dataset.url;

    if (!url || !count) return;

    let isLoading = false;

    async function load() {
        if (isLoading) return;

        isLoading = true;

        try {
            const response = await fetch(url, {
                headers: {
                    Accept: 'application/json'
                }
            });

            if (!response.ok) return;

            const data = await response.json();
            const unread = Math.max(0, Number(data.unread ?? 0));

            count.textContent = String(unread);
            count.classList.toggle('d-none', unread === 0);
        } catch {
            // Ignore transient network errors.
        } finally {
            isLoading = false;
        }
    }

    // No requests while the tab is in the background; catch up as soon as it is visible again.
    setInterval(function () {
        if (!document.hidden) load();
    }, 30000);

    document.addEventListener('visibilitychange', function () {
        if (!document.hidden) load();
    });

    window.addEventListener('pageshow', function (event) {
        if (event.persisted) load();
    });
})();
