# Sprachen

Umschalten: **Einstellungen → Sprache**. Gilt pro Gerät. Ohne Auswahl zählt die Sprache des Browsers, sonst Englisch.

**Idee.** Der deutsche Text steht im Code und ist zugleich der Schlüssel. Man liest also weiter ganze Sätze statt
`Strings.Stock_Error_042`, und für jede weitere Sprache gibt es genau eine Datei:

```csharp
T("Speichern")                               // en.json:  "Speichern": "Save"
T($"'{name}' existiert bereits.")            // en.json:  "'{0}' existiert bereits.": "'{0}' already exists."
T($"{amount:0.###} {unit} dosieren")         // en.json:  "{0:0.###} {1} dosieren": "Dispense {0:0.###} {1}"
```

`{0}`, `{1}` … sind die Werte der Reihe nach. Die Übersetzung darf sie umstellen und auch ihr Format ändern
(`{0:dd.MM.}` → `{0:d MMM}`). Fehlt ein Eintrag, erscheint der deutsche Text.

## Wo was liegt

| Datei | Aufgabe |
|---|---|
| `Web/wwwroot/lang/en.json` | Alle Übersetzungen. Liegt bei der Webseite, weil auch die 3D-Ansicht sie lädt. |
| `Web/wwwroot/lang/language.js` | Bestimmt die Sprache, bevor irgendetwas startet. Liefert `t` für JavaScript. |
| `Localization/Texts.cs` | `T` und `Mark` für C#. Ohne `using` überall da (`Directory.Build.props`). |
| `Localization/TextTemplate.cs` | Trennt `$"…{wert}…"` in Schlüssel und Werte ("interpolated string handler"). |
| `Localization/Languages.cs` | Liste der Sprachen. |

## Neuer Text

| Wo | Schreibweise |
|---|---|
| Razor | `@T("Menge")`, in Attributen `Label="@T("Menge")"` |
| C# | `T("…")` oder `T($"… {wert} …")` |
| JavaScript | `t('…')` oder `` t`… ${wert} …` `` |
| HTML der 3D-Ansicht | `<button data-t>Bauen</button>`, für `aria-label` zusätzlich `data-t-label` |

Dann den Text in `en.json` ergänzen. Vergisst man das, schlägt `TranslationTests` fehl und nennt Text und Datei. Der Test findet
auch Einträge, die niemand mehr braucht, und Seiten, in denen das `T` fehlt (nur die üblichen Stellen, nicht jede).

**Ganze Sätze übersetzen**, nicht zusammensetzen: `T("Noch ") + n + T(" Tage")` geht in der nächsten Sprache schief.

## Neue Sprache

1. `lang/<code>.json` anlegen, am einfachsten als Kopie von `en.json`.
2. Zeile in `Languages.All` (C#) und in `CULTURES` (`language.js`).

Auswahl, Server und Tests kennen sie dann von selbst.

## Server

App und 3D-Ansicht schicken ihre Sprache im Header `Accept-Language` mit. `UseRequestLocalization` stellt sie für diesen einen
Request ein, also kommen auch Fehlermeldungen und Checklisten richtig an. Daraus folgen zwei Regeln:

- **Kein `T` in `static`-Feldern des Servers.** Das würde die Sprache des ersten Nutzers für alle festhalten.
- **Text, der länger lebt als ein Request, wird erst beim Lesen übersetzt.** Den laufenden Job sehen vielleicht zwei Leute
  in zwei Sprachen. Deshalb ist `PlannedStep.GetText` eine Funktion und kein fertiger Text.

Eine **Station** (Simulator, ESP32) kennt keine Sprache. Sie meldet Fehler als festen deutschen Satz ohne Namen darin,
und die API übersetzt ihn. `Mark("…")` heißt: "muss in `en.json` stehen, übersetzt wird woanders".

**Home Assistant** ist kein Nutzer mit eigener Sprache. Seine Texte kommen in der Sprache aus `APP_LANGUAGE` (`.env`, `de` oder
`en`). Sensor-Namen und Werte wie `wartet` bleiben immer deutsch, weil Automationen daran hängen.

## Bleibt deutsch

- Namen von Produkten, Rezepten, Lagerorten und Stationen, auch die mitgelieferten. Das sind Daten, keine Oberfläche.
- Logs und Fehler, die nur beim Programmieren auftreten (`InvalidOperationException`).
- In einigen Fehlermeldungen stehen Fachwerte aus dem Code, z. B. `Gram` oder `Running`. Das war vorher schon so.
