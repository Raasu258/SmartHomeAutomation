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
- Eine Zutat muss **dosierbar** sein (trocken-körnig, flüssig oder pastös). Das bildet `FoodProduct` aktuell nicht ab.
- Rezeptschritte entsprechen später Stationen (dosieren, kochen, mischen, warten).
- Nur Rezepte aufnehmen, die der Roboter auch herstellen kann.
