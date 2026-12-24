// Anzeigename und Startgröße (Meter) jeder Art. Eine neue Art braucht hier eine Zeile, in models.js eine Form
// und auf dem Server einen Wert in StationKind.
const COUNTER = 0.9;   // übliche Höhe einer Arbeitsplatte

export const KINDS = {
    Doser:       { label: 'Dosierer',      device: true,  y: COUNTER, size: [0.32, 0.75, 0.4] },
    Hob:         { label: 'Herd',          device: true,  y: COUNTER, size: [0.32, 0.06, 0.4] },
    Mixer:       { label: 'Rührer',        device: true,  y: COUNTER, size: [0.32, 0.6, 0.4] },
    Transporter: { label: 'Transport',     device: true,  y: COUNTER, size: [2, 0.05, 0.06] },
    Serving:     { label: 'Ausgabe',       device: false, y: COUNTER, size: [0.32, 0.03, 0.4] },
    Counter:     { label: 'Arbeitsplatte', device: false, y: 0,       size: [1.2, COUNTER, 0.65] },
    Cupboard:    { label: 'Schrank',       device: false, y: 1.5,     size: [0.6, 0.7, 0.35] },
    Fridge:      { label: 'Kühlschrank',   device: false, y: 0,       size: [0.6, 1.9, 0.65] },
    Sink:        { label: 'Spüle',         device: false, y: 0,       size: [0.8, COUNTER, 0.65] },
    Wall:        { label: 'Wand',          device: false, y: 0,       size: [3, 2.5, 0.1] },
};

const UNITS = { Gram: 'g', Kilogram: 'kg', Milliliter: 'ml', Liter: 'l', Piece: 'Stück', Tablespoon: 'EL', Teaspoon: 'TL' };
const number = new Intl.NumberFormat('de-DE', { maximumFractionDigits: 1 });

export const formatAmount = (amount, unit) => `${number.format(amount)} ${UNITS[unit] ?? ''}`.trim();

// Ein kurzer Satz über den Zustand eines Geräts. tone: '' | 'busy' | 'bad'
export function describeState({ station, state }) {
    if (!state)
        return { text: 'meldet sich nicht', tone: 'bad' };
    if (state.error)
        return { text: state.error, tone: 'bad' };

    const parts = [];
    if (state.commandId) parts.push('arbeitet');
    if (state.level != null) parts.push(formatAmount(state.level, station.unit));
    if (state.temperature != null) parts.push(`${Math.round(state.temperature)} °C`);
    return { text: parts.join(' · ') || 'bereit', tone: state.commandId ? 'busy' : '' };
}
