# Aufbau des Codes

Stand: 2026-12-24. Wie die Teile zusammenhängen und warum. Befehle zum Arbeiten stehen in [`development.md`](development.md).

## Die Idee in drei Sätzen

Ein Server, zwei Module: **Inventory** weiß, was da ist, **Kitchen** weiß, was gekocht wird. Beide liegen in einem Programm, aber
in getrennten Projekten, und reden nur über Interfaces miteinander. Alle Regeln gelten auf dem Server, die Oberfläche zeigt nur an.

## Projekte

Alle liegen unter `src/` und heißen `SmartHomeAutomation.<Name>`.

| Projekt | Inhalt |
|---|---|
| `Api` | Einstieg (`Program.cs`), HTTP-Endpunkte, Login, Bilder, Scan, MQTT, Home Assistant |
| `Inventory` | Produkte, Varianten, Barcodes, Bestand, Reservierungen, Verlauf, Läden |
| `Kitchen` | Rezepte, Maschinenrezepte, Jobs, Einkaufsliste, Stationen, Ablauf beim Kochen |
| `Inventory.Contracts`, `Kitchen.Contracts` | Was über die Leitung geht: DTOs, Requests, Enums, Nachrichten an Stationen |
| `SharedKernel` | Kleine Bausteine für beide Module: `ConflictException`, `EnumGuard`, `Quantity` |
| `Localization` | `T("…")` für übersetzte Texte |
| `UI` | Alle Seiten und Dialoge (Blazor, MudBlazor) und die Klassen, die die API aufrufen |
| `Web` | Startet `UI` im Browser. Hier liegen auch die 3D-Küche (`wwwroot/twin`) und die Übersetzungen (`wwwroot/lang`) |
| `Simulator` | Virtuelle Küchengeräte, eigenes Programm |

```
Web ──► UI ──► Kitchen.Contracts ──► Inventory.Contracts ──► Localization
                 ▲       ▲                  ▲                     ▲
    Simulator ───┘       │                  │                     │
                         │                  │                     │
Api ──► Kitchen ─────────┘                  │                     │
 │         │                                │                     │
 └─────────┴──► Inventory ──────────────────┴──► SharedKernel ────┘
```

Ein Pfeil heißt "kennt". `UI` und `Simulator` kennen nur die Contracts, also keine Entity und keine Datenbank.

## Regeln

1. **Inventory kennt Kitchen nicht.** Braucht Inventory doch etwas, stellt es eine Frage als Interface, und Kitchen antwortet.
   Beispiel: `IProductUsageCheck` ("Steckt das Produkt noch in einem Rezept?") vor dem Löschen.
2. **Entities, `DbContext` und Services sind `internal`.** Von außen sieht man nur die Interfaces in `Application/Contracts`.
   Verstößt man dagegen, baut es nicht.
3. **Jedes Modul hat sein eigenes Schema** (`inventory`, `kitchen`) und eigene Migrationen. Keine Fremdschlüssel dazwischen, nur Ids.
4. **Module kennen kein HTTP und kein MQTT.** Das macht `Api`. Kitchen kennt nur `IStationGateway` und weiß nicht, was dahinter steckt.
5. **Eine Entity ist nie ungültig.** Konstruktor und Methoden prüfen selbst, Setter sind `private`. Jeder Enum geht durch `EnumGuard`.
   Regeln über mehrere Objekte ("Name eindeutig") prüft der Service, und die Datenbank sichert sie mit einem Index ab.

## Der Weg einer Anfrage

"300 g Mehl verbrauchen", von oben nach unten:

| Schicht | Datei | Aufgabe |
|---|---|---|
| Oberfläche | `UI/Components/ConsumeStockDialog.razor` | Menge abfragen |
| API-Klasse | `UI/Api/StockApi.cs` | `POST /api/inventory/products/{id}/consume` |
| Endpunkt | `Api/Endpoints/StockEndpoints.cs` | HTTP in einen Methodenaufruf übersetzen, sonst nichts |
| Interface | `Inventory/Application/Contracts/IStockService.cs` | Was das Modul anbietet |
| Service | `Inventory/Application/Services/StockService.cs` | Laden, umrechnen, speichern |
| Regel | `Inventory/Domain/StockConsumption.cs` | Welche Charge zuerst? Ohne Datenbank, deshalb leicht zu testen |

Fast jede Funktion ist so aufgebaut. Wer diesen einen Weg verstanden hat, findet sich überall zurecht.

### Was bei Fehlern passiert

| Im Code | Antwort | Bedeutung |
|---|---|---|
| `ArgumentException` | 400 | Eingabe ungültig |
| `null` oder `false` vom Service | 404 | gibt es nicht |
| `ConflictException` | 409 | passt gerade nicht, z. B. zu wenig Bestand |
| `DbUpdateConcurrencyException` | 409 | jemand anderes war schneller |
| alles andere | 500 | Programmierfehler, steht im Log |

Übersetzt wird das an einer Stelle, `Api/Infrastructure/DomainExceptionHandler.cs`. Die Oberfläche zeigt den Text der Antwort an.

## Daten

**Inventory**

```
Product (FoodProduct mit Allergenen usw.) ──► ProductCategory, StorageLocation (üblicher Platz)
   ├── ProductTranslation     Name in einer anderen Sprache → languages.md
   ├── ProductVariant "500 g" ── ProductBarcode (Code), ProductReceiptAlias (Text auf dem Bon)
   ├── StockEntry             eine Charge: Menge, MHD, Lagerort
   ├── StockReservation       gehört gerade einem laufenden Job
   └── StockMovement          Verlauf, wird nur ergänzt
Store: Laden, für Laden-Barcodes und Bon-Texte
```

**Kitchen**

```
Recipe ── Ingredient (ProductId) , CookingStep ── StepIngredient
   ├── MachineRecipe ── MachineStep
   └── Translations           Texte in anderen Sprachen, als JSON in einer Spalte → languages.md
Job ── JobItem (Rezept + Portionen)
ShoppingItem: Zeile der Einkaufsliste        Station: Gerät oder Möbel im Bauplan der Küche ─1:n─ StoredItem (Inhalt eines Schranks, nur 3D-Küche)
                                             Vessel: Topf oder Dose mit Nummer, Platz und Verschmutzung ─n:1─ Station
                                             Wire: Leitung von einem Gerät zu einem Pin einer Steuerung (beides Station)
```

Drei Dinge, die man beim Lesen wissen sollte:

- **Mengen stehen immer in der `DefaultUnit` des Produkts.** Umgerechnet wird beim Eingeben.
- **`CustomField` ist vorbereitet, aber nicht benutzt.** Es gibt Tabellen, aber keinen Service und keine Oberfläche.
- **Der laufende Kochvorgang liegt nur im Speicher** (`KitchenRunner`), nicht in der Datenbank.

## Was von selbst läuft

| Klasse | Takt | Aufgabe |
|---|---|---|
| `ProductPurgeWorker` | stündlich | Löscht vorgemerkte Produkte, sobald nichts mehr an ihnen hängt |
| `HomeAssistantPublisher` | 30 Sekunden | Schickt den Stand an Home Assistant (nur mit `MQTT_HOST`) |
| `KitchenRunner` | solange gekocht wird | Arbeitet die Checkliste ab |

## Ich will … ändern

| Ich will … | Hier anfangen |
|---|---|
| eine Regel für Produkte oder Bestand | `Inventory/Domain/` |
| ändern, wann ein Job was darf | `Kitchen/Domain/Entities/Job.cs`, `ChangeStatus` |
| die Berechnung der Einkaufsliste | `Kitchen/Application/ShoppingPlanner.cs` |
| was die Küche in welcher Reihenfolge tut | `Kitchen/Application/Cooking/KitchenPlanner.cs`, je Rezept `RecipePlan.cs` |
| was gleichzeitig laufen darf | `Kitchen/Application/Cooking/PlannedStep.cs` (`MustWaitFor`) |
| wann ein Topf oder eine Dose gespült wird | `Kitchen/Application/Cooking/Hygiene.cs` (Regeln), `DishPlan.cs` (Ablauf) |
| Stichwörter für den Maschinenrezept-Vorschlag | `Kitchen/Application/MachineRecipeDraft.cs` |
| ein neues Bon-Format, eine neue Ladenkette | `Api/Receipts/` |
| einen neuen Sensor in Home Assistant | `Api/HomeAssistant/HomeAssistantSensors.cs` |
| eine Seite oder einen Dialog | `UI/Pages/`, `UI/Components/` |
| das Menü | `UI/Layout/NavItems.cs` |
| Bezeichnungen und Symbole für Enums | `UI/Labels.cs` |
| die 3D-Küche | `Web/wwwroot/twin/js/` |
| eine Übersetzung | `Web/wwwroot/lang/en.json` |
| Ports, Container, Umgebungsvariablen | `docker-compose.yml`, zum Entwickeln `docker-compose.dev.yml` |
| Version eines NuGet-Pakets | `Directory.Packages.props` |

Etwas ganz Neues baut man am besten nach der Checkliste in [`plan/inventory_stock_guide.md`](plan/inventory_stock_guide.md).

## Entscheidungen

- **Ein Programm statt Microservices.** Ein Haushalt braucht keine Verteilung. Die Modulgrenzen halten den Weg trotzdem offen.
- **Bilder in der Datenbank.** So ist eine Sicherung der Datenbank eine Sicherung von allem.
- **Ein Passwort statt Benutzerkonten.** Im Haushalt dürfen alle dasselbe.
- **Blazor ist nur vorläufig.** Geplant ist eine Oberfläche in einfachem JavaScript, siehe [`TODO.md`](TODO.md). Deshalb liegt keine
  Regel nur in der Oberfläche.
