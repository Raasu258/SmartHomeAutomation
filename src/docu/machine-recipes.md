# Rezept und Maschinenrezept

**Idee.** Ein Rezept aus dem Internet oder von Oma ist für Menschen geschrieben: "Nudeln 10 Minuten kochen". Eine Maschine braucht
mehr: wie heiß, wie lange halten, mit wie viel Leistung, wie viel Gramm genau. Beides in dieselben Schritte zu schreiben macht
das Rezept unlesbar und die Maschinenangaben lückenhaft. Deshalb gibt es zwei Fassungen, die voneinander wissen.

| | Rezept (`Recipe`, `CookingStep`) | Maschinenrezept (`MachineRecipe`, `MachineStep`) |
|---|---|---|
| Für wen | Menschen | Küche |
| Woher | von Hand, später Import | Vorschlag aus dem Rezept, dann von Hand auf die eigene Küche eingestellt |
| Ein Schritt | was man auf einmal liest | genau eine Handlung |
| Angaben | Text, Dauer, Zutaten | Art, Produkt + Menge, Temperatur, Haltezeit, Leistung |
| Unvollständig? | erlaubt | wird nicht gespeichert |

```
Rezept                         Maschinenrezept                          Checkliste des Jobs (RunStepDto)
1. Salzwasser aufkochen  ◄───  1 Dose  1000 ml Wasser   ─┐
                               2 Dose  5 g Salz          │ KitchenPlanner   Topf zu 'Herd links'
                               3 Heat  100 °C            ├───────────────►  1000 ml Wasser dosieren
2. … und abgießen        ◄───  4 Dose  200 g Nudeln      │ + Bauplan        5 g Salz dosieren
                               5 Mix   20 s, 30 %        │ + Portionen      …
                               6 Heat  98 °C, 9:40 min   │
                               7 Drain                  ─┘                400 ml kaltes Wasser, dann abgießen
```

Das Maschinenrezept kennt keine Geräte. Erst der `KitchenPlanner` entscheidet beim Start, welche Station was macht. Fehlt eine,
steht derselbe Schritt als Handarbeit in der Checkliste. Deshalb muss man beim Umbau der Küche kein Rezept anfassen.

## Wie die beiden verbunden sind

- **`MachineRecipe.RecipeId`**: 1:1. Wird das Rezept gelöscht, verschwindet auch das Maschinenrezept.
- **`MachineStep.RecipeStep`**: die Nummer des Rezeptschritts, den er umsetzt. Daraus werden die Überschriften in der Checkliste.
- **`MachineRecipe.RecipeRevision`**: für welchen Stand des Rezepts es geprüft wurde. Ändern sich dort Zutaten, Portionen oder
  Schritte, zählt `Recipe.Revision` hoch. Das Maschinenrezept gilt dann als **veraltet**, und die Küche kocht es nicht, bis jemand
  es angesehen und gespeichert hat. Name, Beschreibung und Bild zählen nicht mit.

**Warum Nummern und `ProductId` statt Fremdschlüssel auf Schritt und Zutat?** Beim Bearbeiten eines Rezepts werden seine Zutaten und
Schritte neu angelegt und bekommen neue Ids. Fremdschlüssel wären danach leer. Die Nummern stimmen, solange die Revision stimmt.

**Mengen.** Reserviert und abgebucht wird nach dem Rezept. Deshalb darf das Maschinenrezept nicht mehr verwenden, als dort steht, und
nichts, was dort fehlt. Verwendet es weniger, wird man vor dem Kochen daran erinnert. Ausnahme ist die Prise: Im Rezept steht
"1 Prise Salz", hier 0,5 g.

## Der Vorschlag

`Kitchen/Application/MachineRecipeDraft.cs` liest den Text des Rezepts und erkennt Stichwörter auf Deutsch und Englisch: "aufkochen" → 100 °C, "simmer" →
95 °C, "quellen lassen" → warten, "kochen und abgießen" → zwei Schritte. Er rät nicht: Bei "Sauce erhitzen" bleibt die Temperatur leer, und Speichern geht erst, wenn
sie jemand einträgt. Neue Stichwörter kommen unten in die Datei, mit einer Zeile in `MachineRecipeDraftTests`.

## Erweitern

**Neue Angabe pro Schritt** (z. B. Deckel auf/zu):
1. `MachineStep` (Eigenschaft + Regel), `MachineStepInput`, `MachineStepDto`, `RecipeMappings`, Migration.
2. `StationCommand` und `RecipePlan.Add`, damit sie beim Gerät ankommt. Simulator nur, wenn sie dort etwas bewirkt.
3. `MachineStepForm` und `MachineStepEditor.razor`.

**Neue Art von Schritt** zusätzlich: Wert in `MachineStepKind`, Text und Symbol in `UI/Labels.cs`, Fall in `RecipePlan.Add`.

**Mehrere Maschinenrezepte pro Rezept** (z. B. für zwei Küchen): eindeutigen Index in `RecipeConfiguration` entfernen, einen Namen
ergänzen und beim Job auswählen lassen. Bewusst noch nicht gebaut.

**Import aus dem Internet** muss nur ein `Recipe` anlegen. Vorschlag, Prüfung und Kochen funktionieren dann schon.

## Grenzen

- Zeiten und Temperaturen werden nicht umgerechnet, wenn man mehr Portionen kocht. Mehr Wasser braucht länger bis zur Temperatur, das
  misst der Herd selbst. Die Haltezeit bleibt gleich.
- Rühren und Heizen gleichzeitig geht nicht, weil es zwei Stationen sind.
