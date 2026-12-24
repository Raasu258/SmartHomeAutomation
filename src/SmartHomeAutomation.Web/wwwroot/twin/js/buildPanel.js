// Reiter "Bauen": Sachen hinzufügen, einstellen, löschen. Jede Änderung wird sofort gespeichert.
import { api } from './api.js';
import { el } from './dom.js';
import { KINDS } from './kinds.js';
import { ContentsEditor, isStorage } from './contentsEditor.js';
import { t } from '../../lang/language.js';

export class BuildPanel {
    onSelect = () => {};   // (id oder null)

    #act; #scene; #form; #example; #clear;
    #contents = null;      // nur, wenn ein Schrank ausgewählt ist
    #foods = [];           // alles Essbare
    #dosable = [];         // davon das, was ein Dosierer abmessen kann
    #locations = [];
    #stations = new Map();
    #selectedId = null;

    constructor(container, act, scene) {
        this.#act = act;
        this.#scene = scene;
        this.#form = el('div');
        this.#example = el('div', {},
            el('p', {}, t('Die Küche ist leer. Mit der Beispielküche lassen sich alle Beispielrezepte kochen.')),
            el('button', { className: 'primary', textContent: t('Beispielküche aufstellen'), onclick: () => act(api.createExample()) }));

        this.#clear = el('div', { className: 'buttons' }, el('button', {
            className: 'small', textContent: t('Ganze Küche abbauen'),
            onclick: () => confirm(t('Wirklich alles löschen? Danach lässt sich die Beispielküche neu aufstellen.')) && act(api.deleteAll()),
        }));

        container.append(
            this.#example,
            el('h2', {}, t('Hinzufügen')),
            el('div', { className: 'buttons' }, ...Object.entries(KINDS).map(([kind, { label }]) =>
                el('button', { className: 'small', textContent: label, onclick: () => this.#add(kind) }))),
            this.#form,
            this.#clear);
        this.select(null);
    }

    setFoods(foods) {
        this.#foods = foods;
        this.#dosable = foods.filter(p => p.food?.dosing && p.food.dosing !== 'NotDosable');
    }

    setLocations(locations) {
        this.#locations = locations;
    }

    show(live) {
        this.#stations = new Map(live.stations.map(s => [s.station.id, s.station]));
        this.#example.hidden = live.stations.length > 0;
        this.#clear.hidden = live.stations.length === 0;
        if (this.#stations.has(this.#selectedId))
            this.#contents?.show(this.#stations.get(this.#selectedId));
        if (this.#selectedId && !this.#stations.has(this.#selectedId))
            this.onSelect(null);   // auf einem anderen Gerät gelöscht
    }

    // Das Formular wird nur hier neu aufgebaut, nicht bei jedem show(): Sonst überschriebe es, was man gerade tippt.
    select(id) {
        this.#selectedId = id;
        const station = this.#stations.get(id);
        this.#contents = station && isStorage(station.kind) ? new ContentsEditor(station, this.#foods, this.#locations, this.#act) : null;
        this.#form.replaceChildren(...station ? this.#createForm(station) : [
            el('p', { className: 'muted' },
                t('Etwas im Modell antippen, um es zu ändern. Ausgewähltes lässt sich mit der Maus verschieben.'))]);
    }

    move(id, x, z) {
        const station = this.#stations.get(id);
        if (station)
            this.#save(station, { placement: { ...station.placement, x, z } });
    }

    #add(kind) {
        const { label, y, size: [width, height, depth] } = KINDS[kind];
        const doses = kind === 'Doser' || kind === 'Water';
        if (doses && this.#dosable.length === 0) {
            this.#act(Promise.reject(new Error(t('Kein Produkt ist als dosierbar eingetragen (Katalog → Bearbeiten).'))));
            return;
        }
        const food = !doses ? null : kind === 'Doser' ? this.#dosable[0] : this.#dosable.find(f => f.name === 'Wasser') ?? this.#dosable[0];
        this.#act(api.createStation({
            name: food?.name ?? label, kind, productId: food?.id ?? null, capacity: kind === 'Doser' ? 1000 : null, isSimulated: true,
            placement: { ...this.#scene?.focus ?? { x: 0, z: 0 }, y, rotation: 0, width, height, depth },
        }), station => this.onSelect(station.id));
    }

    async #save(station, changes) {
        // Danach Formular neu füllen: Bei einem Fehler zeigt es wieder den gespeicherten Stand.
        await this.#act(api.updateStation(station.id, { ...station, ...changes }));
        if (this.#selectedId === station.id)
            this.select(station.id);
    }

    #createForm(station) {
        const { placement } = station;
        // Immer vom neuesten Stand ausgehen, nicht von dem, als das Formular aufging.
        const save = changes => this.#save(this.#stations.get(station.id), changes);
        const savePlacement = change => save({ placement: { ...this.#stations.get(station.id).placement, ...change } });

        const number = (label, value, step, onchange) => el('label', {}, label,
            el('input', { type: 'number', step, value: value ?? '', onchange: e => onchange(e.target.value === '' ? null : Number(e.target.value)) }));
        const place = (label, key, step = 0.05) => number(label, placement[key], step, value => savePlacement({ [key]: value ?? 0 }));
        const action = (label, name) => el('button', {
            className: 'small', textContent: label, onclick: () => this.#act(api.stationAction(station.id, name)),
        });

        const isDevice = KINDS[station.kind]?.device;
        return [
            el('h2', {}, `${KINDS[station.kind]?.label ?? station.kind}: ${station.name}`),
            el('div', { className: 'fields' },
                el('label', { className: 'wide' }, t('Name'), el('input', { value: station.name, maxLength: 100, onchange: e => save({ name: e.target.value }) })),
                station.productId ? this.#createProductSelect(station, save) : null,
                station.kind === 'Doser' ? Object.assign(
                    number(t('Fassungsvermögen'), station.capacity, 'any', capacity => save({ capacity })), { className: 'wide' }) : null,
                place(t('Rechts (m)'), 'x'), place(t('Vorne (m)'), 'z'), place(t('Höhe (m)'), 'y'),
                place(t('Breite'), 'width'), place(t('Tiefe'), 'depth'), place(t('Hoch'), 'height'),
                place(t('Drehung (°)'), 'rotation', 15),
                isDevice ? el('label', { className: 'wide' },
                    el('input', { type: 'checkbox', checked: station.isSimulated, onchange: e => save({ isSimulated: e.target.checked }) }),
                    t('Simuliert (aus, wenn ein echtes Gerät dahintersteckt)')) : null),
            this.#contents?.element ?? '',
            isDevice ? el('p', { className: 'muted' }, t`Id für ein echtes Gerät: ${station.id}`) : '',
            el('div', { className: 'buttons' },
                isDevice && station.isSimulated ? action(t('Störung auslösen'), 'break') : null,
                station.kind === 'Water' && station.isSimulated ? action(t('Wasser abdrehen'), 'cut-water') : null,
                station.kind === 'Water' && station.isSimulated ? action(t('Leck auslösen'), 'leak') : null,
                isDevice ? action(t('Störung beheben'), 'reset') : null,
                el('button', {
                    className: 'small danger', textContent: t('Löschen'),
                    onclick: () => confirm(t`'${station.name}' löschen?`) && this.#act(api.deleteStation(station.id)),
                })),
        ];
    }

    #createProductSelect(station, save) {
        // Heißt der Dosierer wie sein Produkt, zieht der Name mit um.
        const change = id => {
            const food = this.#dosable.find(f => f.id === id);
            save(station.name === station.productName ? { productId: id, name: food.name } : { productId: id });
        };
        const options = this.#dosable.map(f => el('option', { value: f.id, textContent: f.name, selected: f.id === station.productId }));
        if (!this.#dosable.some(f => f.id === station.productId))
            options.unshift(el('option', { value: station.productId, textContent: station.productName, selected: true }));
        return el('label', { className: 'wide' }, t('Produkt'), el('select', { onchange: e => change(e.target.value) }, ...options));
    }
}
