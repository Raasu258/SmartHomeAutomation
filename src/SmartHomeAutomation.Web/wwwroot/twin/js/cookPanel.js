// Reiter "Kochen": Job oder Demo starten, Schritte verfolgen, antworten, wenn die Küche wartet, und Geräte auffüllen.
import { api } from './api.js';
import { el } from './dom.js';
import { describeState } from './kinds.js';
import { Picker } from './picker.js';
import { t } from '../../lang/language.js';

const SPEEDS = [1, 10, 60, 300];
const DEMO = 'demo:';             // so fangen die Werte der Auswahl an, die keine Jobs sind
const SAMPLE = `${DEMO}sample:`;  // davon die Beispiele, die nicht in den eigenen Rezepten stehen

export class CookPanel {
    #act;
    #test = el('input', { type: 'checkbox', checked: true });   // Probelauf
    #choices = null;         // was zuletzt zur Auswahl stand, als Text zum Vergleichen
    #runKey = null;
    #speed; #picker; #testLabel; #demoHint; #start; #run; #stations; #rows = new Map();

    // act(promise): führt eine Aktion aus, zeigt Fehler an und lädt danach neu.
    constructor(container, act, preselectedJobId) {
        this.#act = act;
        this.#picker = new Picker(() => this.#showChoice());
        this.#start = el('button', { className: 'primary', textContent: t('Kochen'), onclick: () => act(this.#startSelected()) });
        this.#testLabel = el('label', {}, this.#test, t('Probelauf: echter Bestand bleibt unverändert'));
        this.#demoHint = el('p', { className: 'muted' }, t('Nur zum Zuschauen: ohne Job, ohne echten Bestand, beliebig oft. In Echtzeit dauert es so lange wie echtes Kochen, mit 10× sieht man alles gut.'));
        this.#speed = el('select', { onchange: e => act(api.changeSpeed(Number(e.target.value))) },
            ...SPEEDS.map(s => el('option', { value: s, textContent: s === 1 ? t('Echtzeit') : t`${s}× schneller` })));
        this.#run = el('div');
        this.#stations = el('div');
        this.#preselected = preselectedJobId;

        container.append(
            el('h2', {}, t('Kochen')),
            el('p', { className: 'muted picker-label' }, t('Was soll gekocht werden?')),
            this.#picker.element,
            this.#testLabel,
            this.#demoHint,
            el('div', { className: 'buttons' }, this.#start),
            el('label', {}, t('Zeitraffer'), this.#speed),
            this.#run,
            el('h2', {}, t('Geräte')),
            this.#stations);
    }

    #preselected;

    // Geplante Jobs, darunter alles, was sich als Demo ansehen lässt.
    setChoices(jobs, recipes, samples) {
        const pending = jobs.filter(j => j.status === 'Pending');
        const own = recipes.filter(r => r.hasMachineRecipe);   // ohne wäre jeder Schritt Handarbeit, da gibt es nichts zu sehen
        const missing = samples.filter(s => !own.some(r => r.name === s.name));   // schon eingespielte stehen bei den eigenen
        const groups = [
            { label: t('Geplante Jobs'), options: pending.map(j => ({ value: j.id, text: j.name })) },
            {
                label: t('Demo: Beispiele'), options: [
                    { value: DEMO, text: t('Zwei Beispielrezepte gleichzeitig') },
                    ...missing.map(s => ({ value: SAMPLE + s.sample, text: s.name })),
                ],
            },
            { label: t('Demo: deine Rezepte'), options: own.map(r => ({ value: DEMO + r.id, text: r.name })) },
        ];
        const choices = JSON.stringify(groups);
        if (choices === this.#choices)
            return;   // sonst baut sich die Liste neu auf, während man sie benutzt
        this.#choices = choices;
        this.#picker.setGroups(groups, this.#preselected ?? undefined);
        this.#preselected = null;
    }

    get #isDemo() {
        return this.#picker.value?.startsWith(DEMO);
    }

    #showChoice() {
        this.#testLabel.hidden = this.#isDemo;
        this.#demoHint.hidden = !this.#isDemo;
        this.#start.textContent = this.#isDemo ? t('Demo starten') : t('Kochen');
    }

    #startSelected() {
        const { value } = this.#picker;
        if (!this.#isDemo)
            return api.startRun(value, this.#test.checked);
        if (value.startsWith(SAMPLE))
            return api.startDemo({ sample: value.slice(SAMPLE.length) });
        return api.startDemo(value === DEMO ? {} : { recipeId: value.slice(DEMO.length) });
    }

    show(live) {
        const active = isActive(live.run);
        this.#start.disabled = active || !this.#picker.value;
        this.#picker.disabled = active;

        // Mit einem echten Gerät wird wirklich gekocht, dann gibt es keinen Probelauf.
        const real = live.stations.some(s => s.isDevice && !s.station.isSimulated);
        this.#test.disabled = active || real;
        if (real)
            this.#test.checked = false;
        if (document.activeElement !== this.#speed) {
            if (![...this.#speed.options].some(o => Number(o.value) === live.speed))
                this.#speed.append(el('option', { value: live.speed, textContent: t`${live.speed}× schneller` }));
            this.#speed.value = live.speed;
        }
        this.#showRun(live.run);
        this.#showStations(live.stations.filter(s => s.isDevice));
    }

    // Nur neu aufbauen, wenn sich etwas geändert hat. Sonst verschwindet ein Knopf genau dann, wenn man ihn drückt.
    #showRun(run) {
        const key = run && [run.jobId, run.startedAt, run.status, run.message, run.steps.map(s => s.state).join(), JSON.stringify(run.questions)].join('|');
        if (key === this.#runKey)
            return;
        this.#runKey = key;
        if (!run) {
            this.#run.replaceChildren();
            return;
        }

        // Den Namen des Rezepts nur dazuschreiben, wenn der Job mehrere hat.
        const several = run.steps.some(s => s.recipeName !== run.steps[0].recipeName);
        const heading = step => !step ? null : !step.recipeStep ? step.recipeName || null
            : several ? `${step.recipeName} · ${step.recipeStep}` : step.recipeStep;
        // Mit zwei Herden wechseln sich die Rezepte im Plan ab. Lesen lässt es sich besser eins nach dem anderen.
        const sorted = [...Map.groupBy(run.steps, s => s.recipeName).values()].flat();
        const classOf = { Done: 'done', Active: isActive(run) ? 'now' : '' };
        const steps = el('ol', { className: 'steps' }, ...sorted.flatMap((step, i) => [
            heading(step) === heading(sorted[i - 1]) ? null : el('li', { className: 'heading', textContent: heading(step) }),
            el('li', { className: classOf[step.state] ?? '', textContent: step.text }),
        ]));
        this.#run.replaceChildren(el('h2', {}, run.isCleaning ? t('Aufräumen') : run.isTest && run.jobId ? t`${run.jobName} (Probelauf)` : run.jobName),
            ...run.questions.map(q => this.#createQuestion(q, several ? run.steps[q.step].recipeName : null)), this.#createEnd(run) ?? '', steps);
        // Wird jemand gebraucht, ist die Frage wichtiger als der laufende Schritt.
        (this.#run.querySelector('.notice') ?? steps.querySelector('.now'))?.scrollIntoView({ block: 'nearest' });
    }

    // Kocht es in zwei Töpfen, können zwei Fragen gleichzeitig offen sein.
    #createQuestion({ step, isFault, message, canRetry }, recipeName) {
        const decide = (label, decision, primary) => el('button', {
            className: primary ? 'primary' : '', textContent: label,
            onclick: () => this.#act(api.decide(step, decision)),
        });
        const title = text => recipeName ? `${text} · ${recipeName}` : text;
        return !isFault
            ? notice('', title(t('Du bist dran')), message, decide(t('Erledigt'), 'Done', true))
            : notice('bad', title(t('Störung')), message,
                canRetry ? decide(t('Wiederholen'), 'Retry', true) : null,
                decide(t('Von Hand erledigt, weiter'), 'Done', !canRetry));
    }

    #createEnd(run) {
        switch (run.status) {
            case 'Finished':
                return notice('good', t('Fertig'), run.message ?? t('Die Zutaten sind abgebucht.'));
            case 'Stopped':
                return notice('bad', t('Gestoppt'), run.message, run.isTest || !run.jobId ? null :
                    el('button', { textContent: t('Zum Job'), onclick: () => { location.href = `../jobs/${run.jobId}`; } }));
            default:
                return null;
        }
    }

    // Zeilen bleiben stehen, nur ihr Text ändert sich (siehe #showRun).
    #showStations(stations) {
        const order = stations.map(s => s.station.id).join();
        if (order !== [...this.#rows.keys()].join()) {
            this.#rows = new Map(stations.map(s => [s.station.id, this.#createRow(s.station)]));
            this.#stations.replaceChildren(...[...this.#rows.values()].map(r => r.element));
            if (stations.length === 0)
                this.#stations.append(el('p', { className: 'muted' }, t('Noch keine. Unter „Bauen“ hinzufügen, bis dahin ist jeder Schritt Handarbeit.')));
        }
        for (const live of stations) {
            const { name, state, refill, reset } = this.#rows.get(live.station.id);
            const { text, tone } = describeState(live);
            name.textContent = live.station.name;
            state.textContent = text;
            state.className = `state muted ${tone}`;
            refill.hidden = !(live.state?.level < live.station.capacity);
            reset.hidden = !live.state?.error && live.state?.pressure !== 0;
        }
    }

    #createRow(station) {
        const button = (label, action) => el('button', {
            className: 'small', textContent: label, hidden: true, onclick: () => this.#act(api.stationAction(station.id, action)),
        });
        const row = { name: el('span'), state: el('span'), refill: button(t('Auffüllen'), 'refill'), reset: button(t('Beheben'), 'reset') };
        row.element = el('div', { className: 'station' }, row.name, row.state, row.refill, row.reset);
        return row;
    }
}

export const isActive = run => Boolean(run) && ['Cooking', 'WaitingForPerson', 'Faulted'].includes(run.status);

function notice(tone, title, message, ...buttons) {
    return el('div', { className: `notice ${tone}` },
        el('strong', {}, title), el('p', {}, message ?? ''), el('div', { className: 'buttons' }, ...buttons));
}
