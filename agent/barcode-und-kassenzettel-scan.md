# Barcode-Scan + Kassenzettel-Scan

Neu gebaut im Dezember 2026. Die erste Version ist nur noch in der Git-Historie.

## Warum die alte Version nicht funktionierte

| Symptom | Ursache |
|---|---|
| Kassenzettel-Foto → Fehler 500 | Die OCR-Modelle wurden relativ zum Arbeitsverzeichnis gesucht. Das passte nur im Container. |
| Preise und Mengen beim falschen Artikel | Bei einem schiefen Foto liegt der Preis rechts eine Zeile höher oder tiefer als sein Artikel. |
| Foto über 11 MB abgelehnt | nginx erlaubte weniger als die API. |
| "1 Stück" wurde als 1 g eingelagert | Die Einheit des Bons wurde einfach übernommen. |
| Barcode mit gewähltem Laden → 400, Code weg | Normale Barcodes (GTIN) gelten weltweit und dürfen keinen Laden haben. Die UI schickte ihn trotzdem mit. |
| Kamera ging nie | Browser erlauben den Kamera-Zugriff nur über HTTPS, nicht über `http://<IP>`. |
| Open Food Facts "findet nichts" | Ein Ausfall sah genauso aus wie "unbekannt". Deutscher Name und Packungsgröße wurden ignoriert. |

## Einzelner Barcode

```
ScanDialog ──Foto──► POST /barcodes/read-photo   BarcodePhotoReader: Bild → Code
     │
     └────Code────► GET  /barcodes/scan/{code}   ProductBarcodeService.ScanAsync
                          bekannt   → Matches
                          unbekannt → Kind (Gtin | StoreCode), Suggestion, Lookup
     │
     └─zuordnen──► POST /barcodes                Variante finden oder anlegen, Code anhängen
     ▼
AddToStockDialog (Produkt und Packungsgröße schon ausgefüllt)
```

- **Foto statt Live-Kamera:** `<input type="file" capture>` geht auf jedem Handy auch ohne HTTPS und ohne JavaScript.
- **Laden nur, wenn nötig:** `Kind` sagt der UI, ob sie nach dem Laden fragen muss. Das ist nur bei `StoreCode` so
  (z. B. Etiketten der Käsetheke). Bei einem GTIN ignoriert der Server den Laden.
- **`Lookup`** unterscheidet `Found`, `NotFound` und `Unavailable`. So sieht man, ob Open Food Facts den Artikel nicht
  kennt oder gerade nicht erreichbar ist.

## Kassenzettel

```
POST /receipts/read    Foto/PDF ─► ReceiptTextReader  Textstücke mit Position
                                ─► ReceiptRows        Neigung ausgleichen, Zeilen bilden
                                ─► ReceiptParser      Zeilen → Artikel, Menge, Preis
                                ─► ReceiptStoreDetector  welcher Laden?
                                ─► ReceiptService.MatchAsync  kennen wir den Artikel?
POST /receipts/match   Laden im Dialog gewechselt → nur neu zuordnen
POST /receipts/book    alles einlagern, in einer Transaktion
```

- **`read` speichert nichts.** Gespeichert wird erst bei `book`, und dann alles oder nichts.
- **Menge zuordnen:** Rewe druckt "8 Stk x 1,11" unter den Artikel, Aldi darüber. Der Parser rechnet nach:
  8 × 1,11 = 8,88 gehört zum Artikel mit Preis 8,88. Deshalb braucht er keine Regeln pro Laden.
- **Gelernt wird beim Buchen:** Bon-Text → Produkt (pro Laden) und die Packungsgröße. Beim nächsten Bon ist beides ausgefüllt.
- **`ReceiptAmount`** rechnet Stück in Lagermenge um ("SPRITE 2L", 2 Stück → 4 l). Geht das nicht, bleibt das Feld leer
  und muss ausgefüllt werden.

## Erweitern

| Ich will … | Datei |
|---|---|
| eine neue Ladenkette erkennen | `ReceiptStoreDetector.KnownChains` |
| ein neues Bon-Format lesen | erst einen Test mit dem Text in `ReceiptParserTests`, dann die Regex in `ReceiptParser` |
| andere Barcode-Arten lesen | `BarcodePhotoReader.Options` |
| eine andere Produktdatenbank | neue Klasse für `IProductLookup`, in `InventoryModule` eintragen |

## Grenzen

- Eingescannte PDFs ohne Text gehen nicht, nur echte eBons. Dann den Bon als Foto hochladen.
- Getestet mit nachgestellten Bons (gerade, schief, perspektivisch). Zerknitterte echte Bons können Lesefehler haben,
  deshalb prüft man vor dem Buchen jede Zeile.
- Die Handykamera liefert hinter HTTPS (Caddy/Traefik) auch Live-Bilder. Das wäre eine spätere Ausbaustufe.
