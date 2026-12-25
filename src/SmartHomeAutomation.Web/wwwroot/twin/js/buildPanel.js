// Reiter "Bauen": Sachen hinzufügen, einstellen, löschen. Jede Änderung wird sofort gespeichert.
import { api } from './api.js';
import { el } from './dom.js';
import { KINDS, hasArm, hasContents, isOnMains } from './kinds.js';
import { ContentsEditor } from './contentsEditor.js';
import { TestPanel } from './testPanel.js';
import { WiringEditor } from './wiringEditor.js';
import { culture, t } from '../../lang/language.js';

const MOTORS = [
    { name: t('Kleiner Schrittmotor (NEMA 17)'), torque: 0.4, maxSpeed: 0.2 },
    { name: t('Kleiner Schrittmotor mit Riemen 1:2,5'), torque: 1, maxSpeed: 0.2 },
    { name: t('Großer Schrittmotor (NEMA 23)'), torque: 1.9, maxSpeed: 0.3 },
    { name: t('Getriebemotor'), torque: 5, maxSpeed: 0.15 },
];

export class BuildPanel {
    onSelect = () => {};   // (id oder null)

    #act; #scene; #form; #empty; #clear;
    #contents = null;      // nur, wenn etwas mit Inhalt ausgewählt ist
    #wiring = null;        // nur, wenn ein Gerät ausgewählt ist
    #test = null;          // ebenso
    #live = null;
    #foods = [];           // alles Essbare
    #dosable = [];         // davon das, was ein Dosierer abmessen kann
    #locations = [];
    #stations = new Map();
    #selectedId = null;

    constructor(container, act, scene) {
        this.#act = act;
        this.#scene = scene;
        this.#form = el('div');
        this.#empty = el('p', {}, t('Die Küche ist leer. Mit der Standardküche lassen sich alle Beispielrezepte kochen.'));
        this.#clear = el('button', {
            textContent: t('Alles abbauen'), onclick: () => confirm(t('Wirklich alles löschen?')) && act(api.deleteAll()),
        });

        container.append(
            this.#empty,
            el('div', { className: 'buttons' },
                el('button', { className: 'primary', textContent: t('Standardküche aufstellen'), onclick: () => this.#createDefault() }),
                this.#clear),
            el('h2', {}, t('Hinzufügen')),
            el('div', { className: 'buttons' }, ...Object.entries(KINDS).map(([kind, { label }]) =>
                el('button', { className: 'small', textContent: label, onclick: () => this.#add(kind) }))),
            this.#form);
        this.select(null);
    }

    get isTesting() {
        return this.#test?.isRunning ?? false;
    }

    setFoods(foods) {
        this.#foods = foods;
        this.#dosable = foods.filter(p => p.food?.dosing && p.food.dosing !== 'NotDosable');
    }

    setLocations(locations) {
        this.#locations = locations;
    }

    show(live) {
        this.#live = live;
        this.#stations = new Map(live.stations.map(s => [s.station.id, s.station]));
        this.#empty.hidden = live.stations.length > 0;
        this.#clear.hidden = live.stations.length === 0;
        if (this.#stations.has(this.#selectedId))
            this.#contents?.show(this.#stations.get(this.#selectedId));
        this.#wiring?.show(live);
        this.#test?.show(live);
        if (this.#selectedId && !this.#stations.has(this.#selectedId))
            this.onSelect(null);   // auf einem anderen Gerät gelöscht
    }

    // Das Formular wird nur hier neu aufgebaut, nicht bei jedem show(): Sonst überschriebe es, was man gerade tippt.
    select(id) {
        this.#selectedId = id;
        const station = this.#stations.get(id);
        this.#contents = station && hasContents(station.kind) ? new ContentsEditor(station, this.#foods, this.#locations, this.#act) : null;
        this.#wiring = station && KINDS[station.kind]?.device
            ? new WiringEditor(id, this.#act, () => this.#selectedId === id && this.select(id)) : null;
        this.#wiring?.show(this.#live);
        this.#test = station && KINDS[station.kind]?.device ? new TestPanel(station, this.#act) : null;
        this.#test?.show(this.#live);
        this.#form.replaceChildren(...station ? this.#createForm(station) : [
            el('p', { className: 'muted' },
                t('Etwas im Modell antippen, um es zu ändern. Ausgewähltes lässt sich mit der Maus verschieben.'))]);
    }

    move(id, x, z) {
        const station = this.#stations.get(id);
        if (station)
            this.#save(station, { placement: { ...station.placement, x, z } });
    }

    #createDefault() {
        const isEmpty = this.#stations.size === 0;
        if (isEmpty || confirm(t('Deine jetzige Küche wird durch die Standardküche ersetzt. Weitermachen?')))
            this.#act(api.createDefault(!isEmpty), () => this.#scene?.frameAll());
    }

    #add(kind) {
        const { y, size: [width, height, depth] } = KINDS[kind];
        const doses = kind === 'Doser' || isOnMains(kind);
        if (doses && this.#dosable.length === 0) {
            this.#act(Promise.reject(new Error(t('Kein Produkt ist als dosierbar eingetragen (Katalog → Bearbeiten).'))));
            return;
        }
        const food = !doses ? null : kind === 'Doser' ? this.#dosable[0] : this.#dosable.find(f => f.originalName === 'Wasser') ?? this.#dosable[0];
        this.#act(api.createStation({
            name: kind === 'Doser' ? food.originalName : null, kind,   // null: Der Server nimmt den üblichen Namen
            productId: food?.id ?? null, capacity: kind === 'Doser' ? 1000 : null, isSimulated: true,
            placement: { ...this.#scene?.focus ?? { x: 0, z: 0 }, y, rotation: 0, width, height, depth },
        }), station => this.onSelect(station.id));
    }

    async #save(station, changes) {
        // Danach Formular neu füllen: Bei einem Fehler zeigt es wieder den gespeicherten Stand.
        await this.#act(api.updateStation(station.id, { ...station, name: station.originalName, ...changes }));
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
                this.#createBeltInfo(station),
                this.#createArmInfo(station),
                ...station.drive ? this.#createDriveFields(station, number, save) : [],
                isDevice && !station.controllerId ? el('label', { className: 'wide' },
                    el('input', { type: 'checkbox', checked: station.isSimulated, onchange: e => save({ isSimulated: e.target.checked }) }),
                    t('Simuliert (aus, wenn ein echtes Gerät dahintersteckt)')) : null),
            this.#contents?.element ?? '',
            this.#test?.element ?? '',
            this.#wiring?.element ?? '',
            isDevice && !station.controllerId ? el('p', { className: 'muted' }, t`Id für ein echtes Gerät: ${station.id}`) : '',
            el('div', { className: 'buttons' },
                isDevice && station.isSimulated ? action(t('Störung auslösen'), 'break') : null,
                isOnMains(station.kind) && station.isSimulated ? action(t('Wasser abdrehen'), 'cut-water') : null,
                isOnMains(station.kind) && station.isSimulated ? action(t('Leck auslösen'), 'leak') : null,
                station.kind === 'Drain' && station.isSimulated ? action(t('Sieb verstopfen'), 'clog') : null,
                isDevice ? action(t('Störung beheben'), 'reset') : null,
                el('button', {
                    className: 'small danger', textContent: t('Löschen'),
                    onclick: () => confirm(t`'${station.name}' löschen?`) && this.#act(api.deleteStation(station.id)),
                })),
        ];
    }

    // access null = braucht kein Band, oder es gibt keins
    #createBeltInfo(station) {
        const { access } = station;
        if (!access)
            return null;
        const text = {
            Direct: () => t('✓ Mit dem Band verbunden'),
            ViaLift: () => t`✓ Mit dem Band verbunden über '${this.#stations.get(access.liftId)?.name ?? ''}'`,
            TooFar: () => t('Zu weit weg vom Band'),
            NeedsLift: () => t('Nicht auf Höhe des Bands, braucht einen Aufzug daneben'),
        }[access.kind];
        const dock = async () => {
            await this.#act(api.dock(station.id));
            this.select(station.id);
        };
        return el('div', { className: `wide belt ${access.isConnected ? 'ok' : 'bad'}` },
            el('span', {}, text()),
            access.isConnected ? null : el('button', { className: 'small', textContent: access.kind === 'NeedsLift' ? t('Neben den Aufzug') : t('Ans Band stellen'), onclick: dock }));
    }

    #createArmInfo({ kind, reachesHob }) {
        if (kind === 'Gripper')
            return el('div', { className: `wide belt ${reachesHob ? 'ok' : 'bad'}` },
                reachesHob ? t('✓ Der Greifer erreicht den Herd') : t('Erreicht keinen Herd. Die Schiene muss über Herd und Band hängen.'));
        if (kind === 'Drain')
            return el('div', { className: `wide belt ${reachesHob ? 'ok' : 'bad'}` },
                reachesHob ? t('✓ Das Sieb erreicht den Herd') : t('Zu weit weg vom Herd (höchstens 0,65 m von Mitte zu Mitte)'));
        return !hasArm(kind) ? null : el('div', { className: `wide belt ${reachesHob ? 'ok' : 'bad'}` },
            reachesHob ? t('✓ Der Arm reicht über den Herd') : t('Zu weit weg vom Herd (höchstens 0,5 m von Mitte zu Mitte)'));
    }

    // Vorlagen mit typischen Werten. Drehmoment an der Rolle, bei Getriebemotoren also hinter dem Getriebe.
    #createDriveFields(station, number, save) {
        const { torque, maxSpeed } = station.drive;
        const change = change => save({ drive: { ...this.#stations.get(station.id).drive, ...change } });
        const known = MOTORS.find(m => m.torque === torque && m.maxSpeed === maxSpeed);
        return [
            el('label', { className: 'wide' }, t('Motor'), el('select', { onchange: e => change(MOTORS[e.target.value]) },
                ...known ? [] : [el('option', { textContent: t('Eigene Werte'), selected: true, disabled: true })],
                ...MOTORS.map((m, i) => el('option', { value: i, textContent: m.name, selected: m === known })))),
            number(t('Moment (Nm)'), torque, 0.1, value => change({ torque: value ?? 0 })),
            number(t('Tempo (m/s)'), maxSpeed, 0.05, value => change({ maxSpeed: value ?? 0 })),
            el('p', { className: 'wide muted' }, station.kind === 'Lift' ? t`Hebt bis zu ${station.maxLoadKg.toLocaleString(culture, { maximumFractionDigits: 1 })} kg.` : t`Bewegt bis zu ${station.maxLoadKg.toLocaleString(culture, { maximumFractionDigits: 1 })} kg. Ein leerer Topf wiegt 1 kg.`),
        ];
    }

    #createProductSelect(station, save) {
        // Heißt der Dosierer wie sein Produkt (in irgendeiner Sprache), zieht der Name mit um.
        const before = this.#dosable.find(f => f.id === station.productId);
        const isNamedAfterProduct = [station.productName, before?.originalName, ...Object.values(before?.translations ?? {})].includes(station.name);
        const change = id => {
            const food = this.#dosable.find(f => f.id === id);
            save(isNamedAfterProduct ? { productId: id, name: food.originalName } : { productId: id });
        };
        const options = this.#dosable.map(f => el('option', { value: f.id, textContent: f.name, selected: f.id === station.productId }));
        if (!this.#dosable.some(f => f.id === station.productId))
            options.unshift(el('option', { value: station.productId, textContent: station.productName, selected: true }));
        return el('label', { className: 'wide' }, t('Produkt'), el('select', { onchange: e => change(e.target.value) }, ...options));
    }
}
