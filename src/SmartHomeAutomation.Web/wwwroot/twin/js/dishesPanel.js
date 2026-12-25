// Reiter "Geschirr": wo jeder Topf und jede Dose steht, was darin war, und der Knopf zum Aufräumen.
// Wann etwas gespült werden muss, entscheidet der Server (Hygiene.cs).
import { api } from './api.js';
import { el } from './dom.js';
import { isActive } from './cookPanel.js';
import { isStorage } from './kinds.js';
import { culture, t } from '../../lang/language.js';

const SOILS = {
    Clean:   t('sauber'),
    Water:   t('nur Wasser'),
    Plant:   t('nur Pflanzliches'),
    Residue: t('muss gespült werden'),
    Raw:     t('Rohes, muss gespült werden'),
};

const clock = new Intl.DateTimeFormat(culture, { dateStyle: 'short', timeStyle: 'short' });
const isHome = (vessel, station) => vessel.slot != null && (isStorage(station?.kind) || station?.kind === 'PotStorage');

export class DishesPanel {
    #container; #act; #onCleaning; #key = null;

    // onCleaning: Das Aufräumen läuft, die Schritte stehen im Reiter "Kochen".
    constructor(container, act, onCleaning) {
        this.#container = container;
        this.#act = act;
        this.#onCleaning = onCleaning;
    }

    show(live) {
        // Nur neu aufbauen, wenn sich etwas geändert hat. Sonst verschwindet ein Knopf genau dann, wenn man ihn drückt.
        const stations = new Map(live.stations.map(s => [s.station.id, s.station]));
        const active = isActive(live.run);
        const key = JSON.stringify([live.vessels, active, [...stations.values()].map(s => [s.id, s.name])]);
        if (key === this.#key)
            return;
        this.#key = key;

        const { vessels } = live;
        const ready = vessels.filter(v => v.soil === 'Clean' && isHome(v, stations.get(v.stationId)));
        const count = kind => ready.filter(v => v.kind === kind).length;
        this.#container.replaceChildren(
            el('h2', {}, t('Geschirr')),
            el('p', {}, t`Leer, sauber und an ihrem Platz: ${count('Box')} Dosen, ${count('Pot')} Töpfe`),
            el('div', { className: 'buttons' }, el('button', {
                className: 'primary', textContent: t('Aufräumen'), disabled: active || ready.length === vessels.length,
                onclick: () => this.#act(api.clean(), this.#onCleaning),
            })),
            el('p', { className: 'muted' }, t('Spült alles Benutzte und stellt es zurück in ein freies Fach. Beim Kochen passiert das von selbst, sobald nichts Sauberes mehr da ist.')),
            ...this.#createList(t('Dosen'), vessels.filter(v => v.kind === 'Box'), stations, active),
            ...this.#createList(t('Töpfe'), vessels.filter(v => v.kind === 'Pot'), stations, active),
            this.#createAdd([...stations.values()], active));
    }

    #createList(title, vessels, stations, active) {
        return [
            el('h2', {}, title),
            ...vessels.map(vessel => this.#createRow(vessel, stations.get(vessel.stationId), active)),
            vessels.length === 0 ? el('p', { className: 'muted' }, t('Noch keine.')) : null,
        ].filter(Boolean);
    }

    #createRow(vessel, station, active) {
        const name = vessel.kind === 'Pot' ? t`Topf ${vessel.number}` : t`Dose ${vessel.number}`;
        const place = vessel.slot != null ? t`${station?.name}, Platz ${vessel.slot}` : station?.name;
        const isClean = vessel.soil === 'Clean';
        const history = [SOILS[vessel.soil] ?? vessel.soil, vessel.contents.join(', '), vessel.usedAt && clock.format(new Date(vessel.usedAt))];
        const button = (label, title, action) => el('button', { className: 'small', textContent: label, title, ariaLabel: title, disabled: active, onclick: () => this.#act(action()) });
        return el('div', { className: 'dish' },
            el('div', {}, el('strong', {}, name), ` ${place}`, el('div', { className: `muted ${isClean ? 'clean' : ''}` }, history.filter(Boolean).join(' · '))),
            isClean ? null : button(t('Gespült'), t`${name} ist von Hand gespült`, () => api.vesselWashed(vessel.id)),
            button('✕', t`${name} entfernen`, () => api.deleteVessel(vessel.id)));
    }

    #createAdd(stations, active) {
        const homes = stations.filter(s => isStorage(s.kind) || s.kind === 'PotStorage');
        if (homes.length === 0)
            return el('p', { className: 'muted' }, t('Zuerst unter „Bauen“ einen Schrank aufstellen.'));
        const select = el('select', { ariaLabel: t('Schrank') }, ...homes.map(s => el('option', { value: s.id, textContent: s.name })));
        const kindOf = id => homes.find(s => s.id === id).kind === 'PotStorage' ? 'Pot' : 'Box';
        return el('div', { className: 'content add' }, select, el('button', {
            className: 'small', textContent: t('Hineinstellen'), disabled: active,
            onclick: () => this.#act(api.addVessel(select.value, kindOf(select.value))),
        }));
    }
}
