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

## Produktnamen

Texte der Oberfläche stehen in `en.json`, Produktnamen sind dagegen Daten: Der Nutzer legt sie an, also trägt er auch die Übersetzung ein
(Katalog → Bearbeiten, ein Feld pro Sprache). Die 16 Beispielprodukte bringen ihre englischen Namen mit.

| Wo | Was |
|---|---|
| Tabelle `ProductTranslations` | Produkt, Sprache, Name. Nur, wo es eine Übersetzung gibt. |
| `Product.Name`, `ProductDto.OriginalName` | So wurde es angelegt. Eindeutig, und das Einzige, was andere Tabellen speichern. |
| `ProductDto.Name`, `Product.DisplayName` | Zum Anzeigen: Name in der Sprache des Nutzers, sonst der Originalname. Nie leer. |
| `ProductDto.IsCalled("milk")` | Für die Suche. Findet jede Sprache, "milk" also auch in der deutschen Oberfläche. |

- **Anzeigen: `Name`. Speichern: `OriginalName`.** Wer `Name` speichert, schreibt die Sprache des einen Nutzers in die
  Datenbank. Bei der Einkaufsliste würde sie dann mit jedem Öffnen wechseln.
- **`ProductDto.Name` wird bei jedem Lesen neu bestimmt.** Deshalb sieht im selben Kochvorgang jeder seine Sprache, ohne dass der
  `KitchenPlanner` davon weiß.
- **Kassenzettel** werden mit allen Namen verglichen. Heißen zwei Produkte in einer Sprache gleich, gibt es keinen Vorschlag statt eines falschen.
- **Neue Sprache:** Das Feld im Dialog erscheint von selbst. Für die Beispielprodukte den Namen in `products.json` ergänzen.

## Rezepte

Übersetzt wird unter Rezept → Übersetzen: Jeder Satz steht im Original da, darunter das Feld für die gewählte Sprache. Dazu gehören
Name, Beschreibung, Notizen an Zutaten, Schritte und die Anweisungen im Maschinenrezept.

**Idee.** Wie bei der Oberfläche ist der Originaltext der Schlüssel. Alles liegt zusammen in einer Spalte (`Recipe.Translations`, JSON):

```json
{ "en": { "Grießbrei": "Semolina pudding", "Quellen lassen": "Leave to swell" } }
```

Eine Id pro Schritt ginge nicht: Beim Bearbeiten eines Rezepts werden seine Schritte neu angelegt, und alle Übersetzungen wären weg.
So verliert nur der Satz seine Übersetzung, der wirklich geändert wurde. Er erscheint dann wieder im Original statt falsch übersetzt.

| Wo | Was |
|---|---|
| `Recipe.Texts()` | Alles, was man übersetzen kann. Neues Textfeld am Rezept = eine Zeile hier. |
| `Recipe.Translate(text)` | Text in der Sprache des Nutzers, sonst das Original. Überall nehmen, wo etwas angezeigt wird. |
| `GET /recipes/{id}?original=true` | Zum Bearbeiten. Sonst käme die Übersetzung und würde beim Speichern das Original ersetzen. |
| `GET`, `PUT /recipes/{id}/translations` | Lesen und ersetzen. Das Maschinenrezept bleibt dabei gültig, am Kochen ändert sich ja nichts. |
| `Data/Seed/recipes-en.json` | Englische Texte der 8 Beispielrezepte. Neue Sprache = `recipes-<code>.json` daneben. |

## Bleibt, wie es eingegeben wurde

- Lagerorte, Kategorien, Jobs und Stationen, auch die mitgelieferten deutschen ("Herd", "Vorratsschrank").
- Logs und Fehler, die nur beim Programmieren auftreten (`InvalidOperationException`).
- In einigen Fehlermeldungen stehen Fachwerte aus dem Code, z. B. `Gram` oder `Running`. Das war vorher schon so.

## Namen in der 3D-Küche

"Herd links", "Kühlschrank" und die übrigen Namen der Standardküche stehen wie die Texte der Oberfläche in `en.json`. Gespeichert wird nur der
deutsche Name, übersetzt wird beim Anzeigen (`Station.DisplayName`), auch in der Checkliste und in Meldungen.

- **Eigene Namen bleiben, wie sie sind.** "Omas Ofen" steht nicht in `en.json` und heißt in jeder Sprache gleich.
- **Dosierer** heißen oft wie ihr Produkt. Dann gilt die Übersetzung des Produkts (`StationNames.NameOf`).
- **Beim Speichern** schickt die 3D-Ansicht `originalName` zurück. Sonst würde aus "Kühlschrank" für alle "Fridge", nur weil ihn jemand in der
  englischen Ansicht verschoben hat.
- **Neuer Name in der Standardküche:** in `DefaultKitchen.cs` mit `Mark("…")` eintragen, dazu die Übersetzung in `en.json`.
