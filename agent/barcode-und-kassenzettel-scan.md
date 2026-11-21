# Barcode-Scan + Kassenzettel-Scan

Was gebaut wurde, um Produkte aus dem Supermarkt per Scan anzulegen/einzulagern. Zwei Teile: Einzel-Scan
(Barcode) und Kassenzettel-Scan (mehrere Positionen auf einmal).

## Ausgangslage

Backend-Grundlage für Barcodes gab es schon (`Store`, `ProductBarcode`, Lookup-Endpoint), aber:
- keine UI dafür (kein Barcode-Feld irgendwo, keine `BarcodesApi`),
- kein Scan-Eingang (Kamera oder sonst was) überhaupt,
- Kassenzettel-Scan war nicht einmal angefangen (kein Datenmodell, kein OCR-Dependency).

## Teil 1: Einzel-Scan

**Eingabe:** zwei Modi in `ScanDialog.razor`.
- Tippen/Handscanner: Textfeld, Enter löst die Suche aus.
- Kamera: native Browser-API `BarcodeDetector` (`wwwroot/scan.js`, per JS-Isolation-Modul geladen). Keine
  externe JS-Bibliothek. Nachteil: nur Chrome/Edge/Android-Chrome unterstützen das (Stand heute), Safari/Firefox
  fallen automatisch auf Tippen zurück (`OnUnsupported` zeigt einen Hinweis).

**Ablauf** (`StockPage.OpenScanDialogAsync`/`HandleScanResultAsync`):
1. `BarcodesApi.LookupAsync(code, storeId)` → lokaler Treffer?
   - 1 Treffer → direkt `AddToStockDialog`, Menge aus `ProductBarcode.PackageSize` vorbefüllt.
   - mehrere Treffer (laden-interner Code mehrfach belegt) → Auswahlliste im Dialog.
   - kein Treffer → `BarcodesApi.LookupExternalAsync(code)` (Open Food Facts, nur bei gültigem GTIN, Timeout
     5s, Fehler/Timeout = einfach kein Vorschlag) → `ProductDialog` mit vorbefülltem Namen → nach dem Speichern
     wird der Code per `BarcodesApi.AddAsync` am neuen Produkt angelegt → dann `AddToStockDialog`.

**Neue/geänderte Dateien:**
- Backend: `ExternalProductSuggestionDto`, `IExternalProductLookupService` + `OpenFoodFactsLookupService`
  (typisierter HttpClient, 5s Timeout), neuer Endpoint `GET /api/inventory/barcodes/external/{code}`,
  Registrierung in `InventoryModule.cs`.
- UI: `BarcodesApi.cs`, `ScanDialog.razor`, `ScanResult.cs`, `wwwroot/scan.js`. `ProductDialog` bekam
  `PrefilledName`, `AddToStockDialog` bekam `PrefilledAmount`. "Scannen"-Button auf der Bestand-Seite.

## Teil 2: Kassenzettel-Scan

**Bewusste Vereinfachung:** Keine eigene `Receipt`-Entity, keine Migration, keine dauerhafte Speicherung des
Fotos/PDFs. Der Beleg wird einmalig verarbeitet (`POST /api/inventory/receipts/extract`), das Ergebnis sind
Zeilen-Vorschläge — gespeichert wird erst, wenn der Nutzer jede Zeile im Dialog bestätigt (dann über die
normalen Produkt-/Bestand-Endpunkte, genau wie beim Einzel-Scan).

**Texterkennung** (`ReceiptExtractor`, Api-Projekt, wie `ImageProcessor` zustandslos):
- PDF → `PdfPig` liest eingebetteten Text direkt (kein natives Zeug, zuverlässig). Für PDFs ohne Textebene
  (eingescannt statt digital erzeugt) gibt es keinen Fallback — bewusst nicht gebaut (hätte PDF-Rasterung
  gebraucht, ein weiterer schwerer Dependency).
- Foto (JPEG/PNG/WebP) → Tesseract-OCR (`deu`-Sprachdaten).
- `ReceiptLineParser`: einfache Regex-Heuristik ("Artikelname   2,99" am Zeilenende). Filtert nichts heraus
  (keine Erkennung von "SUMME"/"MWST" o. ä.) — lieber eine Zeile zu viel, die man im UI löscht, als eine
  Position, die lautlos fehlt.

**UI** (`ReceiptScanDialog.razor`, Button "Kassenzettel" auf der Bestand-Seite):
Datei hochladen → Review-Tabelle (Text editierbar, Produkt per Autocomplete zuordnen oder über "+" neu
anlegen, Menge/Einheit, Checkbox pro Zeile) → ein gemeinsamer Lagerort für alle Positionen → "Buchen" ruft
pro markierter Zeile `StockApi.AddAsync` auf.

**Neue Dateien:** `ReceiptLineSuggestionDto`, `ReceiptExtractResultDto` (Contracts), `ReceiptExtractor`,
`ReceiptLineParser`, `ReceiptOcrOptions`, `ReceiptEndpoints.cs` (Api), `ReceiptsApi.cs` + `ReceiptScanDialog.razor`
(UI). `ApiClientBase` bekam `PostFileAsync<T>` (Multipart-Upload wie `PutFileAsync`, nur POST).

**Dockerfile:** `tesseract-ocr` + `tesseract-ocr-deu` per `apt-get` in der Runtime-Stage installiert (vor
`USER $APP_UID`, weil apt Root braucht).

**Neue NuGet-Pakete:** `PdfPig` (0.1.16), `Tesseract` (5.2.0) im Api-Projekt; `Microsoft.Extensions.Http` im
Inventory-Projekt (für den Open-Food-Facts-Client).

## Was ungetestet/unverifiziert ist

Diese Sandbox hatte weder Tesseract installiert noch einen echten Kassenzettel, und der ASP.NET-Runtime-Pack
fehlte komplett (nur `dotnet build -p:AllowMissingPrunePackageData=true` lief, `dotnet test` lief für
Api.Tests gar nicht — vermutlich sandbox-spezifisch, nicht durch diese Änderungen verursacht). Backend- und
UI-Code bauen fehlerfrei, `Inventory.Tests` (118) und `Kitchen.Tests` (42) sind weiter grün. Nicht verifiziert:

1. **`TessDataPath`** (`ReceiptOcrOptions`, Default `/usr/share/tesseract-ocr/5/tessdata`) — der tatsächliche
   Pfad hängt von der Debian/apt-Version im `mcr.microsoft.com/dotnet/aspnet:10.0`-Image ab. Bei Fehler im
   Container: `find / -name "deu.traineddata"` und Pfad über `Ocr__TessDataPath`-Umgebungsvariable
   überschreiben.
2. **OCR-Erkennungsqualität und `ReceiptLineParser`** an echten Kassenzetteln — reine Heuristik, ungetestet.
3. **Kamera-Scan** (`BarcodeDetector`) nur in Chromium-Browsern getestet durch Code-Review, nicht live im
   Browser ausprobiert.

## Ein XML-Stolperstein (falls das noch mal passiert)

Ein `--` innerhalb eines XML-Kommentars in `Directory.Packages.props` hat beim ersten Versuch die komplette
Central-Package-Management-Auflösung für **alle** Projekte lahmgelegt (NU1015 "keine Version angegeben" quer
durch die ganze Solution, auch für Pakete, die nichts mit der Änderung zu tun hatten). XML-Kommentare dürfen
kein `--` enthalten, auch nicht mitten im Text.
