# MVP-Umfang

## Entscheidung: Rezepte von Hand
Rezepte werden von Hand in das eigene Modell übertragen, nicht aus externen Rezept-APIs importiert.

**Warum:** Externe Rezepte haben Freitext-Zutaten ("1 cup flour"). Das Modell braucht Produkt-Id, Menge, Einheit und pro Schritt Dauer sowie verbrauchte Zutaten (`Recipe.EnsureEnoughLeft`). Das liefert keine API. Von Hand ist der Aufwand deutlich kleiner, und es gehören ohnehin nur Rezepte hinein, die der Roboter kann.

Einheiten müssen aus `MeasuringUnit` stammen (Gram, Kilogram, Milliliter, Liter, Piece, Tablespoon, Teaspoon, Pinch). Andere Maße (z. B. Tasse) werden umgerechnet.

## Vorgeschlagene Seed-Rezepte
1. Nudeln mit Tomatensauce (vegan)
2. Nudeln mit Tomatensauce und Käse (vegetarisch)
3. Nudeln mit Sahnesauce und Käse (vegetarisch, Milch, Gluten)
4. Reis mit Tomatensauce (vegan)
5. Haferbrei mit Milch (vegetarisch)

## Vorgeschlagene Seed-Produkte (ca. 10 bis 12)
Nudeln, Reis, Haferflocken, Wasser, Salz, passierte Tomaten, Sahne, Milch, Parmesan oder Gouda (gerieben), Olivenöl, Gemüsebrühe.

Die Liste deckt Vegan, Vegetarisch, Gluten und Milch ab und testet damit die Diätregel: Ein Rezept ist so streng wie seine schwächste Zutat (`DietType`, Minimum über alle Zutaten).

Weitere nützliche Randfälle für spätere Erweiterung: Honig (Vegetarian), Ei (Vegetarian, Eggs), Lachs (Pescetarian), Sojasauce (Soy, Gluten).

## Offene Punkte
- `FoodCategory` hat keine Kategorie für Eier. Entweder `Egg` ergänzen oder unter `Other` führen.
- Öl, Zucker und Backpulver landen unter `Other`.
- Status: Die Rezeptliste ist ein Vorschlag, noch nicht final bestätigt.
