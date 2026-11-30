// Refreshes the player counts and the roster every 15 seconds while the tab is visible.
// Replaced by SignalR (MatchHub.RosterChanged) in the bonus phase.
(function () {
    const card = document.querySelector('[data-roster-url]');
    if (!card) return;

    const url = card.dataset.rosterUrl;
    if (!url) return;

    let isLoading = false;

    async function refresh() {
        if (isLoading || document.hidden) return;

        const rosterEl = card.querySelector('#roster');
        if (!rosterEl) return;

        isLoading = true;

        try {
            const response = await fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (!response.ok) return;

            const html = await response.text();
            const template = document.createElement('template');
            template.innerHTML = html;
            rosterEl.replaceWith(template.content);
        } catch {
            // Ignore transient network errors during periodic polling
        } finally {
            isLoading = false;
        }
    }

    setInterval(refresh, 15000);

    document.addEventListener('visibilitychange', function () {
        if (!document.hidden) refresh();
    });
})();
