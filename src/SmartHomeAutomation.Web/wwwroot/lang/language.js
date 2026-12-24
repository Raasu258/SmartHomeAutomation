// Sprache der Oberfläche, für die App (index.html) und die 3D-Ansicht. Gilt pro Gerät.
// Der deutsche Text ist der Schlüssel, genau wie in C# (SmartHomeAutomation.Localization/Texts.cs):
//   t('Speichern')      t`Fehler ${status}.`  → en.json: "Fehler {0}.": "Error {0}."

// Sprache → Schreibweise von Datum und Zahlen. en-GB: 24 Stunden und Tag vor Monat, wie hier üblich.
const CULTURES = { de: 'de-DE', en: 'en-GB' };

// Gewählt (Einstellungen), sonst die Sprache des Browsers, sonst Englisch.
const browser = navigator.language.slice(0, 2);
const chosen = localStorage.getItem('language');
export const language = chosen in CULTURES ? chosen : browser in CULTURES ? browser : 'en';
export const culture = CULTURES[language];

const texts = language === 'de' ? {} : await load();

export function t(text, ...values) {
    const key = typeof text === 'string' ? text : text.reduce((all, part, i) => `${all}{${i - 1}}${part}`);
    return (texts[key] ?? key).replace(/\{(\d+)\}/g, (_, i) => values[i]);
}

// Übersetzt feste Texte im HTML: Inhalt bei data-t, Beschriftung für Screenreader bei data-t-label.
export function translatePage() {
    document.documentElement.lang = language;
    for (const element of document.querySelectorAll('[data-t]'))
        element.textContent = t(element.textContent.trim());
    for (const element of document.querySelectorAll('[data-t-label]'))
        element.setAttribute('aria-label', t(element.getAttribute('aria-label')));
}

// Ohne Übersetzung lieber Deutsch als gar nichts.
async function load() {
    try {
        return await (await fetch(new URL(`${language}.json`, import.meta.url))).json();
    } catch (error) {
        console.error('Übersetzung nicht geladen.', error);
        return {};
    }
}
