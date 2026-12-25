// Auswahl, die sich nach unten aufklappt und große Zeilen hat. Beim <select> des Browsers lässt sich beides nicht einstellen.
// Baut auf <details> auf: Öffnen, Schließen und die Bedienung mit der Tastatur bringt der Browser mit.
import { el } from './dom.js';

export class Picker {
    #label = el('span'); #list = el('div', { className: 'options' });
    // Mit { }, damit nichts zurückkommt: Ein "false" hieße für den Browser, den Klick zu verwerfen.
    #summary = el('summary', { onclick: e => { if (this.#isDisabled) e.preventDefault(); } }, this.#label);
    #isDisabled = false; #value = null; #onChange;
    element = el('details', { className: 'picker', onkeydown: e => { if (e.key === 'Escape') this.#close(); } }, this.#summary, this.#list);

    constructor(onChange) {
        this.#onChange = onChange;
    }

    get value() {
        return this.#value;
    }

    set disabled(isDisabled) {
        this.#isDisabled = isDisabled;
        this.element.classList.toggle('disabled', isDisabled);
        this.#summary.ariaDisabled = String(isDisabled);
        if (isDisabled)
            this.element.open = false;
    }

    // groups: [{ label, options: [{ value, text }] }]. selected: Gibt es das nicht mehr, gilt der erste Eintrag.
    setGroups(groups, selected = this.#value) {
        const options = groups.flatMap(g => g.options);
        this.#list.replaceChildren(...groups.filter(g => g.options.length > 0).flatMap(g => [
            el('strong', {}, g.label),
            ...g.options.map(option => el('button', { type: 'button', value: option.value, textContent: option.text, onclick: () => this.#choose(option) })),
        ]));
        this.#show(options.find(o => o.value === selected) ?? options[0]);
    }

    #choose(option) {
        this.#show(option);
        this.#close();
    }

    #show(option) {
        this.#value = option?.value ?? null;
        this.#label.textContent = option?.text ?? '';
        for (const button of this.#list.querySelectorAll('button'))
            button.ariaCurrent = String(button.value === this.#value);
        this.#onChange();
    }

    #close() {
        this.element.open = false;
        this.#summary.focus();
    }
}
