// Inhalt eines Schranks, des Gewürzkarussells oder der Flaschen am Auslauf im Reiter "Bauen": ändern, hineinlegen, echten Bestand übernehmen.
// Der Inhalt gehört nur zur 3D-Küche. Am echten Bestand ändert hier nichts etwas.
import { api } from './api.js';
import { el } from './dom.js';
import { hasArm, unitLabel } from './kinds.js';
import { t } from '../../lang/language.js';

const MATCHING_LOCATION = { Cupboard: 'Ambient', Fridge: 'Fridge', Freezer: 'Freezer', FridgeFreezer: 'Fridge' };

export class ContentsEditor {
    element = el('div');

    #act; #stationId; #rows = el('div'); #shown = null;

    // foods: alles Essbare, locations: die echten Lagerorte
    constructor(station, foods, locations, act) {
        this.#act = act;
        this.#stationId = station.id;

        // Durch eine Dosierschnecke läuft kein Öl. Prüft auch der Server.
        const dosing = { SpiceRack: 'Granular', Spout: 'Liquid' }[station.kind];
        foods = dosing ? foods.filter(f => f.food?.dosing === dosing) : foods;
        const product = el('select', {}, ...foods.map(f => el('option', { value: f.id, textContent: f.name })));
        const amount = el('input', { type: 'number', min: 0, step: 'any', value: 500 });
        const location = el('select', {}, ...locations.map(l =>
            el('option', { value: l.id, textContent: l.name, selected: l.kind === MATCHING_LOCATION[station.kind] })));
        const unit = el('span', { className: 'muted' });
        const compartment = station.kind !== 'FridgeFreezer' ? null : el('select', {},
            el('option', { value: '', textContent: t('Kühlfach') }), el('option', { value: 'frozen', textContent: t('Gefrierfach') }));
        const showUnit = () => { unit.textContent = unitLabel(foods.find(f => f.id === product.value)?.defaultUnit); };
        product.onchange = showUnit;
        showUnit();

        this.element.append(
            el('h2', {}, t('Inhalt')),
            el('p', { className: 'muted' }, t('Nur für die 3D-Küche. Dein echter Bestand ändert sich nicht.')),
            this.#rows,
            el('div', { className: 'content add' }, product, amount, unit, compartment,
                el('button', { className: 'small', textContent: t('Hineinlegen'), onclick: () => this.#change(product.value, Number(amount.value), compartment && compartment.value === 'frozen') })),
            locations.length === 0 || hasArm(station.kind) ? '' : el('div', { className: 'content add' }, location,
                el('button', {
                    className: 'small', textContent: t('Echten Bestand übernehmen'),
                    onclick: () => act(api.copyStock(station.id, location.value)),
                })));
        this.show(station);
    }

    // Nur neu aufbauen, wenn sich etwas geändert hat, und nie, während hier jemand tippt.
    show(station) {
        const key = JSON.stringify(station.contents);
        if (key === this.#shown || this.#rows.contains(document.activeElement))
            return;
        this.#shown = key;
        this.#rows.replaceChildren(...station.contents.length === 0
            ? [el('p', { className: 'muted' }, t('Noch leer.'))]
            : station.contents.map(item => el('div', { className: 'content' },
                el('span', {}, `${item.slot}. ${item.isFrozen ? '❄ ' : ''}${item.productName}`),
                el('input', {
                    type: 'number', min: 0, step: 'any', value: item.amount, ariaLabel: item.productName,
                    onchange: e => { e.target.blur(); this.#change(item.productId, Number(e.target.value)); },
                }),
                el('span', { className: 'muted' }, unitLabel(item.unit)),
                el('button', {
                    className: 'small', textContent: '✕', title: t('Herausnehmen'), onclick: () => this.#change(item.productId, 0),
                }))));
    }

    // isFrozen null = im selben Fach lassen
    #change(productId, amount, isFrozen = null) {
        this.#shown = null;   // bei einem Fehler wieder den gespeicherten Wert zeigen
        this.#act(api.changeContent(this.#stationId, productId, amount, isFrozen));
    }
}
