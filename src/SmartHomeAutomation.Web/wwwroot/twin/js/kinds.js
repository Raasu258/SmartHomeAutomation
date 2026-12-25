import { culture, t } from '../../lang/language.js';

// Anzeigename und Startgröße (Meter) jeder Art. Eine neue Art braucht hier eine Zeile, in models.js eine Form
// und auf dem Server einen Wert in StationKind.
const COUNTER = 0.9;   // übliche Höhe einer Arbeitsplatte

export const KINDS = {
    Doser:       { label: t('Dosierer'),      device: true,  y: COUNTER, size: [0.32, 0.75, 0.4] },
    Water:       { label: t('Wasseranschluss'), device: true, y: COUNTER, size: [0.32, 0.6, 0.4] },
    SpiceRack:   { label: t('Gewürzkarussell'), device: true, y: COUNTER, size: [0.3, 0.42, 0.26] },
    Spout:       { label: t('Auslauf am Herd'), device: true, y: COUNTER, size: [0.3, 0.6, 0.12] },
    Drain:       { label: t('Abgießer'),      device: true,  y: COUNTER, size: [0.08, 0.55, 0.24] },
    Hob:         { label: t('Herd'),          device: true,  y: COUNTER, size: [0.32, 0.05, 0.4] },
    Mixer:       { label: t('Rührer'),        device: true,  y: COUNTER, size: [0.32, 0.6, 0.4] },
    Gripper:     { label: t('Greifer'),       device: true,  y: 1.56,    size: [1.3, 0.1, 0.5] },
    Transporter: { label: t('Band'),          device: true,  y: COUNTER, size: [2, 0.05, 0.2] },
    Lift:        { label: t('Aufzug'),        device: true,  y: 0,       size: [0.32, 2.35, 0.5] },
    Cupboard:    { label: t('Schrank'),       device: true,  y: 1.7,     size: [0.6, 0.65, 0.45] },
    Fridge:      { label: t('Kühlschrank'),   device: true,  y: 0,       size: [0.6, 1.9, 0.65] },
    Freezer:     { label: t('Gefrierschrank'), device: true, y: 0,       size: [0.6, COUNTER, 0.65] },
    FridgeFreezer: { label: t('Kühl-Gefrier-Kombi'), device: true, y: 0,  size: [0.6, 1.9, 0.65] },
    PotStorage:  { label: t('Topfschrank'),   device: true,  y: 0,       size: [0.8, 0.86, 0.6] },
    Dishwasher:  { label: t('Spülmaschine'),  device: true,  y: 0,       size: [0.48, 1.4, 0.46] },
    Controller:  { label: t('Steuerung (ESP32)'), device: true, y: 1.75,  size: [0.16, 0.22, 0.05] },
    Serving:     { label: t('Ausgabe'),       device: false, y: COUNTER, size: [0.32, 0.05, 0.4] },
    Counter:     { label: t('Arbeitsplatte'), device: false, y: 0,       size: [1.2, COUNTER, 0.65] },
    Sink:        { label: t('Spüle'),         device: false, y: 0,       size: [0.8, COUNTER, 0.65] },
    Wall:        { label: t('Wand'),          device: false, y: 0,       size: [3, 2.5, 0.1] },
};

const metric = new Intl.NumberFormat(culture, { maximumFractionDigits: 2 });

// Stellt etwas aufs Band, direkt oder über einen Aufzug.
export const handsOver = kind => isStorage(kind) || ['PotStorage', 'Dishwasher'].includes(kind);

export const isStorage = kind => ['Cupboard', 'Fridge', 'Freezer', 'FridgeFreezer'].includes(kind);

// Kommt mit einem Arm zum Topf. Auf dem Server: StationKinds.HasArm
export const hasArm = kind => ['SpiceRack', 'Spout'].includes(kind);

export const hasContents = kind => isStorage(kind) || hasArm(kind);

// Hängt an der Wasserleitung
export const isOnMains = kind => ['Water', 'Spout'].includes(kind);

const UNITS = { Gram: 'g', Kilogram: 'kg', Milliliter: 'ml', Liter: 'l', Piece: t('Stück'), Tablespoon: t('EL'), Teaspoon: t('TL') };
const number = new Intl.NumberFormat(culture, { maximumFractionDigits: 1 });

export const unitLabel = unit => UNITS[unit] ?? '';
export const formatAmount = (amount, unit) => `${number.format(amount)} ${unitLabel(unit)}`.trim();

// Ein kurzer Satz über den Zustand eines Geräts. tone: '' | 'busy' | 'bad'
export function describeState({ station, state }) {
    if (!state)
        return { text: t('meldet sich nicht'), tone: 'bad' };
    if (state.error)
        return { text: state.error, tone: 'bad' };
    if (state.pressure === 0)
        return { text: t('kein Wasserdruck'), tone: 'bad' };

    const parts = [];
    const isMoving = state.motor?.speed > 0;
    if (state.commandId && !isMoving) parts.push(t('arbeitet'));
    if (state.level != null) parts.push(formatAmount(state.level, station.unit));
    if (state.temperature != null) parts.push(`${Math.round(state.temperature)} °C`);
    if (state.freezerTemperature != null) parts.push(`${Math.round(state.freezerTemperature)} °C`);
    if (isMoving) parts.push(`${metric.format(state.motor.speed)} m/s`, `${metric.format(state.motor.loadKg)} kg`, `${state.motor.effort} %`);
    if (state.flow > 0) parts.push(`${number.format(state.flow)} l/min`);
    else if (state.pressure != null) parts.push(`${number.format(state.pressure)} bar`);
    return { text: parts.join(' · ') || t('bereit'), tone: state.commandId ? 'busy' : '' };
}
