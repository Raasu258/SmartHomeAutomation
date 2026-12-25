// Leitungen im Reiter "Bauen". Bei einem Gerät: an welcher Steuerung es hängt und mit welchen Pins.
// Bei einer Steuerung: was an ihren Pins hängt. Die Werte daneben kommen live vom Gerät.
import { api } from './api.js';
import { el } from './dom.js';
import { KINDS } from './kinds.js';
import { culture, t } from '../../lang/language.js';

// Ohne unit ist es an oder aus.
const SIGNALS = {
    MotorStep:         { label: t('Motor: Schritte'), unit: 'Hz' },
    MotorDirection:    { label: t('Motor: Richtung') },
    MotorEnable:       { label: t('Motor: Freigabe') },
    HomeSwitch:        { label: t('Endschalter Nullpunkt') },
    HeightStep:        { label: t('Höhe: Schritte'), unit: 'Hz' },
    HeightDirection:   { label: t('Höhe: Richtung') },
    HeightHomeSwitch:  { label: t('Endschalter unten') },
    DepthStep:         { label: t('Tiefe: Schritte'), unit: 'Hz' },
    DepthDirection:    { label: t('Tiefe: Richtung') },
    DepthHomeSwitch:   { label: t('Endschalter hinten') },
    Claw:              { label: t('Klaue zu') },
    Tilt:              { label: t('Neigung'), unit: '°' },
    Fork:              { label: t('Gabel') },
    MotorSpeed:        { label: t('Motor: Drehzahl'), unit: '%' },
    Pusher:            { label: t('Schieber oder Rollen') },
    SliderStep:        { label: t('Schieber: Schritte'), unit: 'Hz' },
    SliderDirection:   { label: t('Schieber: Richtung') },
    SliderHomeSwitch:  { label: t('Schieber: Endschalter') },
    Magnet:            { label: t('Magnet') },
    Brake:             { label: t('Bremse offen') },
    LoadSensor:        { label: t('Lichtschranke Kabine') },
    Tipper:            { label: t('Kipper') },
    EndStop:           { label: t('Endschalter Topf') },
    Hatch:             { label: t('Klappe der Öffnung') },
    Door:              { label: t('Klappe offen') },
    Program:           { label: t('Programm starten') },
    ProgramRunning:    { label: t('Programm läuft') },
    OutletDrive:       { label: t('Auslassmotor') },
    ScaleClock:        { label: t('Waage: Takt') },
    ScaleData:         { label: t('Waage: Daten'), unit: 'g' },
    Valve:             { label: t('Magnetventil') },
    FlowMeter:         { label: t('Durchflussmesser'), unit: 'Hz' },
    PressureSensor:    { label: t('Drucksensor'), unit: 'bar' },
    Pump:              { label: t('Pumpe Flasche 1'), unit: '%' },
    SecondPump:        { label: t('Pumpe Flasche 2'), unit: '%' },
    Arm:               { label: t('Schwenkarm'), unit: '°' },
    Heater:            { label: t('Heizung'), unit: '%' },
    TemperatureSensor: { label: t('Temperatur'), unit: '°C' },
    FreezerSensor:     { label: t('Temperatur Gefrierfach'), unit: '°C' },
};
const number = new Intl.NumberFormat(culture, { maximumFractionDigits: 1 });
const labelOf = signal => SIGNALS[signal]?.label ?? signal;

function describe(signal, value) {
    if (value === undefined)
        return '–';   // Gerät meldet sich nicht
    const unit = SIGNALS[signal]?.unit;
    return unit ? `${number.format(value)} ${unit}` : value > 0 ? t('an') : t('aus');
}

export class WiringEditor {
    element = el('div');

    #act; #id; #onConnected; #shown = null;
    #values = [];   // { id, signal, output }: wohin die Live-Werte geschrieben werden

    // onConnected: danach sieht das restliche Formular anders aus
    constructor(stationId, act, onConnected) {
        this.#id = stationId;
        this.#act = act;
        this.#onConnected = onConnected;
    }

    show(live) {
        const stations = live.stations.map(s => s.station);
        const station = stations.find(s => s.id === this.#id);
        if (!station)
            return;

        // Nur neu aufbauen, wenn sich an den Leitungen etwas geändert hat. Sonst klappt eine offene Auswahl jede Sekunde zu.
        const key = JSON.stringify(stations.map(s => [s.id, s.name, s.wires]));
        if (key !== this.#shown) {
            this.#shown = key;
            this.#values = [];
            this.element.replaceChildren(...station.kind === 'Controller'
                ? this.#createPinTable(station, stations)
                : this.#createConnection(station, stations.filter(s => s.kind === 'Controller')));
        }

        for (const { id, signal, output } of this.#values) {
            const value = live.stations.find(s => s.station.id === id)?.state?.signals?.[signal];
            output.textContent = describe(signal, value);
            output.classList.toggle('on', value > 0);
        }
    }

    // ---- Gerät ----

    #createConnection(station, controllers) {
        if (controllers.length === 0 && station.wires.length === 0)
            return [el('p', { className: 'muted' }, t('Hat eine eigene Steuerung. Mit einer "Steuerung (ESP32)" in der Küche lassen sich mehrere Geräte zusammen anschließen.'))];

        const options = [{ id: '', name: t('eigene') }, ...controllers].map(c =>
            el('option', { value: c.id, textContent: c.name, selected: c.id === (station.controllerId ?? '') }));
        return [
            el('h2', {}, t('Steuerung')),
            el('label', {}, t('Hängt an'), el('select', { onchange: e => this.#connect(station.id, e.target.value || null) }, ...options)),
            ...station.wires.map(wire => this.#createRow(station.id, wire.signal, labelOf(wire.signal), this.#createPinSelect(station.id, wire))),
        ];
    }

    #createPinSelect(id, { signal, pin, freePins }) {
        const pins = [pin, ...freePins].toSorted((a, b) => a - b);
        return el('select', {
            ariaLabel: labelOf(signal), onchange: e => {
                this.#shown = null;   // bei einem Fehler wieder den gespeicherten Pin zeigen
                this.#act(api.changePin(id, signal, Number(e.target.value)));
            },
        }, ...pins.map(p => el('option', { value: p, textContent: `GPIO ${p}`, selected: p === pin })));
    }

    // ---- Steuerung ----

    #createPinTable(controller, stations) {
        const wires = stations
            .flatMap(s => s.wires.map(wire => ({ ...wire, station: s })))
            .filter(w => w.station.controllerId === controller.id)
            .toSorted((a, b) => a.pin - b.pin);
        const free = stations.filter(s => KINDS[s.kind]?.device && s.kind !== 'Controller' && !s.controllerId);
        const device = el('select', { ariaLabel: t('Gerät') }, ...free.map(s => el('option', { value: s.id, textContent: s.name })));
        return [
            el('h2', {}, t('Pins')),
            wires.length === 0 ? el('p', { className: 'muted' }, t('Noch nichts angeschlossen.')) : null,
            ...wires.map(w => this.#createRow(w.station.id, w.signal, `${w.station.name} · ${labelOf(w.signal)}`, el('code', {}, `GPIO ${w.pin}`))),
            free.length === 0 ? null : el('div', { className: 'content add' }, device,
                el('button', { className: 'small', textContent: t('Anschließen'), onclick: () => this.#connect(device.value, controller.id) })),
            el('p', { className: 'muted' }, t('Fällt die Steuerung aus, verstummt alles, was an ihr hängt.')),
        ].filter(Boolean);
    }

    // ---- Gemeinsam ----

    #createRow(id, signal, label, pin) {
        const output = el('span', { className: 'signal' });
        this.#values.push({ id, signal, output });
        return el('div', { className: 'content wire' }, el('span', {}, label), pin, output);
    }

    async #connect(id, controllerId) {
        this.#shown = null;
        await this.#act(api.connect(id, controllerId));
        this.#onConnected();
    }
}
