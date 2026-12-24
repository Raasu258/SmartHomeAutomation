// Sorgt dafür, dass niemand auf einer alten Version hängen bleibt.
//
// Der Service Worker hält die ganze App im Browser, deshalb startet sie schnell. Bei jedem Öffnen fragt der Browser den Server,
// ob es einen neuen gibt. Der lädt die neue Version im Hintergrund und übernimmt dann sofort (skipWaiting in
// service-worker.published.js). Was schon auf dem Bildschirm ist, bleibt aber alt, bis die Seite neu lädt.
//
// Eine Ablaufzeit für den Cache wäre schlechter: Bis dahin sähe man die alte Version, danach würde alles neu geladen, auch wenn
// sich nichts geändert hat.
const CHECK_INTERVAL = 5 * 60 * 1000;   // für offene Tabs. Kostet nur eine kleine Anfrage.

const workers = navigator.serviceWorker;   // Gibt es nur über HTTPS und localhost. Sonst fragt der Browser bei nginx nach (nginx.conf).
if (workers) {
    // Beim allerersten Besuch gibt es noch keinen, dann ist auch nichts veraltet.
    if (workers.controller)
        workers.addEventListener('controllerchange', onNewVersion, { once: true });

    const registration = await workers.register('service-worker.js', { updateViaCache: 'none' });
    const check = () => registration.update().catch(() => { });   // Server gerade aus? Dann beim nächsten Mal.
    setInterval(check, CHECK_INTERVAL);
    document.addEventListener('visibilitychange', () => { if (!document.hidden) check(); });   // zurück im Tab
}

function onNewVersion() {
    // Noch nichts angeklickt oder getippt: einfach neu laden. Sonst fragen, es könnte ein halb ausgefülltes Formular offen sein.
    if (navigator.userActivation?.hasBeenActive === false)
        return location.reload();

    const notice = document.getElementById('update-notice');
    notice.querySelector('button').onclick = () => location.reload();
    notice.hidden = false;
}
