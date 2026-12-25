// Einzelne Bauteile ausprobieren, im Reiter "Bauen" unter einem Gerät. Was sich testen lässt, sagt der Server (station.testableParts).
// Darunter stehen die Nachrichten, die dabei hin- und hergingen: Genau die bekommt auch ein echter ESP32.
import { api } from './api.js';
import { el } from './dom.js';
import { isActive } from './cookPanel.js';
import { isStorage } from './kinds.js';
import { t } from '../../lang/language.js';

const WATCHABLE_SPEED = 10;   // schneller sieht man nichts mehr

const STORAGE = {
    MotorStep: t('Shuttle zur Seite'), HeightStep: t('Shuttle hoch'), Fork: t('Gabel ausfahren'), Pusher: t('Rollen drehen'), Hatch: t('Klappe öffnen'),
};
const PARTS = {
    Transporter: { MotorStep: t('Band laufen lassen'), SliderStep: t('Schieber fahren'), Pusher: t('Arm des Schiebers ausfahren'), Magnet: t('Magnet einschalten') },
    Gripper: { MotorStep: t('Zur Seite fahren'), DepthStep: t('Über das Band fahren'), HeightStep: t('Senken'), Claw: t('Klaue schließen') },
    Lift: { MotorStep: t('Kabine hochfahren'), Pusher: t('Rollen drehen') },
    Dishwasher: { MotorStep: t('Korb senken') },
    SpiceRack: { MotorStep: t('Karussell drehen'), Arm: t('Arm schwenken'), Tilt: t('Löffel umdrehen') },
    Spout: { Arm: t('Arm schwenken') },
    Drain: { Arm: t('Arm schwenken'), DepthStep: t('Arm ausfahren'), HeightStep: t('Sieb anheben'), MotorStep: t('Pumpen'), Valve: t('Sieb spülen') },
    Mixer: { MotorSpeed: t('Rühren') },
    PotStorage: STORAGE,
};
const nameOf = (kind, part) => (isStorage(kind) ? STORAGE : PARTS[kind])?.[part] ?? part;

export class TestPanel {
    element = el('div');
    isRunning = false;

    #station; #act; #seconds; #buttons; #hint; #log = el('div', { ariaLive: 'polite' });

    constructor(station, act) {
        this.#station = station;
        this.#act = act;
        this.element.append(el('h2', {}, t('Testen')));
        if (station.testableParts.length === 0) {
            this.element.append(el('p', { className: 'muted' }, station.kind === 'Controller'
                ? t('Eine Steuerung hat selbst nichts, was sich bewegt. Ein Gerät antippen, das an ihr hängt.')
                : t('Einzeln geht hier nichts: Ohne Topf würde es heizen oder etwas verschütten. Dafür ist die Demo da.')));
            return;
        }

        this.#seconds = el('input', { type: 'number', min: 1, max: 10, value: 3 });
        this.#buttons = station.testableParts.map(part =>
            el('button', { className: 'small', textContent: nameOf(station.kind, part), onclick: () => { this.#test(part); } }));
        this.#hint = el('div');
        this.element.append(
            el('p', { className: 'muted' }, t('Bewegt nur dieses eine Teil und bringt es danach zurück in Ruhe.')),
            this.#hint,
            el('div', { className: 'content' }, el('span', {}, t('So lange (Sekunden)')), this.#seconds),
            el('div', { className: 'buttons' }, ...this.#buttons),
            this.#log);
    }

    show(live) {
        if (!this.#buttons)
            return;
        const reason = !isActive(live.run) ? null : t('Während gekocht wird, lässt sich nichts testen.');
        for (const button of this.#buttons)
            button.disabled = this.isRunning || Boolean(reason);

        const isTooFast = !reason && live.speed > WATCHABLE_SPEED;
        const key = `${reason}|${isTooFast}`;
        if (this.#hint.dataset.key === key)
            return;
        this.#hint.dataset.key = key;
        this.#hint.replaceChildren(...reason ? [el('p', { className: 'muted' }, reason)] : isTooFast ? [el('div', { className: 'content' },
            el('span', { className: 'muted' }, t('Die Zeit läuft gerade zu schnell zum Zusehen.')),
            el('button', { className: 'small', textContent: t('Echte Zeit'), onclick: () => { this.#act(api.changeSpeed(1)); } }))] : []);
    }

    // Nicht über act: Das hielte die Ansicht an, bis die Antwort da ist, und man sähe nichts von der Bewegung.
    async #test(part) {
        this.isRunning = true;
        for (const button of this.#buttons)
            button.disabled = true;
        this.#log.replaceChildren(el('p', { className: 'muted' }, t`${nameOf(this.#station.kind, part)} läuft …`));
        try {
            const { succeeded, error, topic, sent, received } = await api.testStation(this.#station.id, part, Number(this.#seconds.value));
            this.#log.replaceChildren(
                el('p', { className: succeeded ? 'test-ok' : 'test-bad' }, succeeded ? t`✓ ${nameOf(this.#station.kind, part)}: fertig` : error),
                el('details', {}, el('summary', {}, t('Nachrichten')),
                    el('pre', {}, `→ ${topic}\n${pretty(sent)}\n\n← ${topic.replace(/command$/, 'result')}\n${pretty(received)}`)));
        } catch (error) {
            this.#log.replaceChildren(el('p', { className: 'test-bad' }, error.message));
        }
        this.isRunning = false;
        for (const button of this.#buttons)
            button.disabled = false;
    }
}

const pretty = json => JSON.stringify(JSON.parse(json), null, 2);
