# Automatisierungsprinzipien

## Grundannahme
Eine Küchenzeile mit Förderband und Stationen beherrscht zuverlässig vier Dinge:

1. **Dosieren** (nach Gewicht oder Volumen)
2. **Zeit abwarten**
3. **Erhitzen**
4. **Transportieren** (Schüssel oder Behälter zwischen Stationen)

Gerichte, die nur aus diesen vier Dingen bestehen, sind einfach. Alles, was Wahrnehmung oder Geschick braucht, ist schwer. Leitlinie: erst einfach, realistisch bleiben.

## Gut automatisierbar
- Trockene, rieselfähige Zutaten (Nudeln, Reis, Haferflocken): Dosierung per Schnecke oder Vibrationsförderer.
- Flüssigkeiten und pumpfähige Saucen: Dosierung per Pumpe, aus Beutel oder Tank.
- Kochen mit fester Zeit (Nudeln, Reis): Timer, kein Sensor nötig.
- Fertig geriebener Käse: wird dosiert und schmilzt auf heißem Gericht, ohne eigene Station.
- Geeignete Gerichtstypen: Nudeln mit Sauce, Reis mit Sauce, Haferbrei, Suppen.

## Schwer, zunächst meiden
- Frisches Gemüse (Schneiden, unregelmäßige Formen). Tiefgekühlt oder vorgeschnitten wäre einfacher.
- Rohes Fleisch oder Fisch (Hygiene, Garpunkt).
- Braten, Eier aufschlagen, Teig (brauchen Rückkopplung).
- Käsesauce selbst anrühren (klumpt). Geriebener Käse auf heißen Nudeln ist robuster.

## Folgen für das Datenmodell
- Eine Zutat muss **dosierbar** sein: `FoodProduct.Dosing` (rieselfähig, flüssig, pastös, nicht dosierbar).
- Rezept und Maschinenrezept sind getrennt ([`docu/machine-recipes.md`](../docu/machine-recipes.md)). Die Schritte des
  Maschinenrezepts entsprechen Fähigkeiten: `MachineStep.Kind` (Dose, Heat, Mix, Wait, Manual), jeder genau eine Handlung mit
  Menge, Temperatur, Zeit und Leistung.
- `Kitchen/Application/RecipeAutomation.cs` nennt, was daran noch Handarbeit ist.
- Nur Rezepte aufnehmen, die der Roboter auch herstellen kann.
- `KitchenPlanner` verteilt die Schritte auf die Stationen, die es gibt. Den Rest macht ein Mensch. Ausprobieren ohne Hardware:
  [`docu/simulated-kitchen.md`](../docu/simulated-kitchen.md).
