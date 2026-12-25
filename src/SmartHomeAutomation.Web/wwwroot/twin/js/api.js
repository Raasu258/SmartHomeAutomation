// Alle Aufrufe an die Api. Gleiche Adresse wie die Webseite, deshalb kommt das Login-Cookie von selbst mit.
//
// Laufen Webseite und Api getrennt ("dotnet run" von beiden), einmal in der Browser-Konsole eintragen:
//   localStorage.apiBase = "http://localhost:5055"
import { language, t } from '../../lang/language.js';

const base = localStorage.getItem('apiBase') ?? '';

async function send(method, path, body) {
    let response;
    try {
        response = await fetch(`${base}/api/${path}`, {
            method,
            headers: { 'Accept-Language': language, ...body !== undefined && { 'Content-Type': 'application/json' } },
            body: body === undefined ? undefined : JSON.stringify(body),
        });
    } catch {
        throw new Error(t('Server nicht erreichbar.'));
    }
    if (response.status === 401)
        throw Object.assign(new Error(t('Bitte zuerst in der App anmelden.')), { signedOut: true });
    if (!response.ok) {
        const problem = await response.json().catch(() => null);   // ProblemDetails der Api
        throw new Error(problem?.detail ?? problem?.title ?? t`Fehler ${response.status}.`);
    }
    return response.status === 204 ? null : response.json();
}

export const api = {
    live: () => send('GET', 'kitchen/live'),
    changeSpeed: speed => send('PUT', 'kitchen/live/speed', { speed }),

    createStation: station => send('POST', 'kitchen/stations', station),
    updateStation: (id, station) => send('PUT', `kitchen/stations/${id}`, station),
    deleteStation: id => send('DELETE', `kitchen/stations/${id}`),
    deleteAll: () => send('DELETE', 'kitchen/stations'),
    changeContent: (id, productId, amount, isFrozen) => send('PUT', `kitchen/stations/${id}/contents/${productId}`, { amount, isFrozen }),
    copyStock: (id, storageLocationId) => send('POST', `kitchen/stations/${id}/contents/copy`, { storageLocationId }),
    dock: id => send('POST', `kitchen/stations/${id}/dock`),
    connect: (id, controllerId) => send('PUT', `kitchen/stations/${id}/controller`, { controllerId }),   // null = abziehen
    changePin: (id, signal, pin) => send('PUT', `kitchen/stations/${id}/wires/${signal}`, { pin }),
    createDefault: replace => send('POST', `kitchen/stations/default?replace=${replace}`),
    stationAction: (id, action) => send('POST', `kitchen/stations/${id}/${action}`),   // refill, reset, break, cut-water, leak, clog

    testStation: (id, part, seconds) => send('POST', `kitchen/stations/${id}/test`, { part, seconds }),   // antwortet erst, wenn es fertig ist

    addVessel: (stationId, kind) => send('POST', `kitchen/stations/${stationId}/vessels`, { kind }),   // Box, Pot
    deleteVessel: id => send('DELETE', `kitchen/vessels/${id}`),
    vesselWashed: id => send('POST', `kitchen/vessels/${id}/washed`),

    startRun: (jobId, isTest) => send('POST', 'kitchen/run', { jobId, isTest }),
    startDemo: choice => send('POST', 'kitchen/run/demo', choice),   // { recipeId } oder { sample }, {} = zwei Beispiele
    demoSamples: () => send('GET', 'kitchen/run/demo'),
    clean: () => send('POST', 'kitchen/run/clean'),
    decide: (step, decision) => send('POST', 'kitchen/run/decision', { step, decision }),   // Done, Retry
    stop: () => send('POST', 'kitchen/run/stop'),

    jobs: () => send('GET', 'kitchen/jobs'),
    recipes: () => send('GET', 'kitchen/recipes'),
    locations: () => send('GET', 'inventory/locations'),
    foods: () => send('GET', 'inventory/products?foodOnly=true'),
};
