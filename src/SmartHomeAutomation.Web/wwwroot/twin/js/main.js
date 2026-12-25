// Verbindet alles: holt laufend den Stand vom Server und gibt ihn an Ansicht und Bedienfelder weiter.
// Alle Regeln liegen auf dem Server. Hier wird nur angezeigt und abgeschickt.
import { api } from './api.js';
import { KitchenScene } from './scene.js';
import { CookPanel, isActive } from './cookPanel.js';
import { DishesPanel } from './dishesPanel.js';
import { BuildPanel } from './buildPanel.js';
import { el } from './dom.js';
import { t, translatePage } from '../../lang/language.js';

const POLL_MS = 1000;
const POLL_COOKING_MS = 500;   // auch beim Testen. Öfter melden sich die Geräte auch nicht.
const JOBS_EVERY = 10;   // Jobs ändern sich selten, die reichen bei jeder zehnten Runde

const $ = id => document.getElementById(id);
translatePage();
const scene = createScene();
const cook = new CookPanel($('cook'), act, new URLSearchParams(location.search).get('job'));
const dishes = new DishesPanel($('dishes'), act, () => openTab('cook'));
const build = new BuildPanel($('build'), act, scene);

let changes = 0;         // zählt eigene Änderungen, siehe refresh
let pending = 0;         // Änderungen, die gerade unterwegs sind
let wasActive = false;
let toastTimer;

function createScene() {
    try {
        return new KitchenScene($('view'));
    } catch (error) {
        console.error(error);
        $('view').append(el('p', {}, t('Dieser Browser kann kein 3D (WebGL). Die Bedienung rechts funktioniert trotzdem.')));
        return null;
    }
}

function select(id) {
    scene?.select(id);
    build.select(id);
    if (id)
        openTab('build');
}

function openTab(name) {
    for (const tab of ['cook', 'dishes', 'build']) {
        $(tab).hidden = tab !== name;
        $(`tab-${tab}`).setAttribute('aria-selected', tab === name);
    }
    if (scene)
        scene.canMove = name === 'build';
}

// Führt eine Aktion aus, zeigt ihren Fehler und holt sofort den neuen Stand.
async function act(promise, onSuccess) {
    let result;
    let failed = false;
    pending++;
    try {
        result = await promise;
    } catch (error) {
        failed = true;
        toast(error.message);
    }
    pending--;
    changes++;
    await refresh();
    if (!failed)
        onSuccess?.(result);
}

async function refresh() {
    const before = changes;
    try {
        const live = await api.live();
        // Diese Antwort kennt unsere letzte Änderung vielleicht noch nicht. Anzeigen würde Verschobenes kurz zurückspringen lassen.
        if (pending > 0 || before !== changes)
            return;

        // Erst die Bedienfelder: select() braucht dort schon die neue Station.
        build.show(live);
        cook.show(live);
        dishes.show(live);
        scene?.show(live);
        setConnection(live.isConnected ? t('verbunden') : t('MQTT aus: nur von Hand'), live.isConnected);

        if (wasActive && !isActive(live.run))
            await refreshJobs();
        wasActive = isActive(live.run);
    } catch (error) {
        setConnection(error.message, false);
        if (error.signedOut)
            location.href = '../';
    }
}

async function refreshJobs() {
    try {
        cook.setChoices(...await Promise.all([api.jobs(), api.recipes(), api.demoSamples()]));
    } catch {
        // Meldet schon refresh()
    }
}

function setConnection(text, ok) {
    $('connection').textContent = text;
    $('connection').className = `chip ${ok ? 'ok' : 'bad'}`;
}

function toast(message) {
    $('toast').textContent = message;
    $('toast').hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => { $('toast').hidden = true; }, 8000);
}

$('tab-cook').onclick = () => openTab('cook');
$('tab-dishes').onclick = () => openTab('dishes');
$('tab-build').onclick = () => openTab('build');
$('stop').onclick = () => act(api.stop());
if (scene) {
    scene.onSelect = select;
    scene.onMove = (id, x, z) => build.move(id, x, z);
}
build.onSelect = select;
openTab('cook');

// Nacheinander statt setInterval: Ist der Server langsam, stauen sich keine Anfragen.
for (let round = 0; ; round++) {
    if (round % JOBS_EVERY === 0) {
        await refreshJobs();
        api.foods().then(foods => build.setFoods(foods)).catch(() => {});
        api.locations().then(locations => build.setLocations(locations)).catch(() => {});
    }
    await refresh();
    await new Promise(resolve => setTimeout(resolve, wasActive || build.isTesting ? POLL_COOKING_MS : POLL_MS));
}
