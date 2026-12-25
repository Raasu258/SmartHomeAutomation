// Der Server meldet Orte nur ein paarmal pro Sekunde. Dazwischen gleitet die Anzeige gleichmäßig vom vorletzten zum letzten
// gemeldeten Ort, hängt also eine Meldung hinterher. Alle nehmen dieselbe Zeit: Sonst käme ein Topf früher an als das
// Shuttle, auf dem er steht.
let interval = 0.5;   // Sekunden zwischen den letzten beiden Meldungen
let last = null;

// Einmal pro Meldung vom Server aufrufen.
export function markReport(now = performance.now()) {
    if (last !== null)
        interval = Math.min(1.5, Math.max(0.2, (now - last) / 1000));
    last = now;
}

export class Glide {
    #from = null; #target = null; #elapsed = 0;

    // Neues Ziel, eine oder mehrere Zahlen. Das erste ist gleich da.
    to(...target) {
        if (this.#target?.every((value, i) => value === target[i]))
            return this;
        this.#from = this.#target ?? target;
        this.#target = target;
        this.#elapsed = 0;
        return this;
    }

    // Ein Bild weiter. Zurück kommt, wo es jetzt ist.
    step(seconds) {
        this.#elapsed += seconds;
        const part = Math.min(1, this.#elapsed / interval);
        return this.#target.map((value, i) => this.#from[i] + (value - this.#from[i]) * part);
    }
}
