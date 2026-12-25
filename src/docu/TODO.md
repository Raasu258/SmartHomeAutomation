# TODO — offene Punkte

Stand: 2026-12-25. Reihenfolge = Vorschlag. Legende: 🔴 kaputt · 🟡 wichtig · ⚪ später

## 0. 🔴 Zertifikat einrichten — du selbst

Ohne HTTPS startet die App auf dem Handy nicht. Zwei Dateien nach `docker/certs/` legen → [`https.md`](https.md).

## 1. 🟡 Mit echten Bons und Barcodes ausprobieren

Getestet ist der Scan mit nachgestellten Bildern. Echte Bons sind zerknittert, verblasst oder schlecht beleuchtet.

- `podman compose up -d --build`, dann `https://<IP des Rechners>:8443` auf dem Handy öffnen.
- Liest er einen Bon falsch: Text aus dem Dialog abtippen und als Test in `ReceiptParserTests` ergänzen, dann den Parser
  anpassen. So bleibt der Fehler behoben. Aufbau und Grenzen: [`agent/barcode-und-kassenzettel-scan.md`](../../agent/barcode-und-kassenzettel-scan.md).

## 2. 🟡 Einmal einrichten — du selbst

- `cp .env.example .env` und `AUTH_PASSWORD` setzen. Ohne Passwort kann jeder im WLAN alles ändern.
- Bei Produkten, die nie ausgehen sollen, einen Mindestbestand eintragen (Katalog → Bearbeiten).
- Simulierte Küche ausprobieren: `COMPOSE_PROFILES=broker,simulation` und `MQTT_HOST=mqtt` in `.env` →
  [`simulated-kitchen.md`](simulated-kitchen.md). Danach die eigene Küche nachbauen.
- Zum Entwickeln auf .NET 11 umstellen: `aspnet-runtime` installieren, Rider umstellen, `COMPOSE_FILE` in `.env` eintragen →
  [`development.md`](development.md), "Einmal einrichten".
- `./backups` ab und zu auf ein anderes Gerät kopieren. Es liegt auf derselben Festplatte wie die Datenbank.

## 3. 🟡 `CLAUDE.md` an die Arbeitsweise anpassen — du selbst

Dort steht "I write the code myself", in der Praxis schreibt Claude nach Absprache auch ganze Features. Vorschlag:

> This is a learning project. Claude implements end-to-end when asked; I decide design and direction.
> - Before larger changes, briefly state the plan.
> - When I share an error, explain the cause first. Reviewing my code is welcome.

## 4. ⚪ Frontend: Blazor durch eine PWA in einfachem JavaScript ersetzen

Entscheidung vom 2026-11-19. Die Android-App mit MAUI ist damit gestrichen. Vorbereitet ist:

- Die 3D-Küche (`Web/wwwroot/twin`) ist schon so gebaut: JavaScript-Module ohne Build-Schritt. `js/api.js` und `js/dom.js` taugen als Vorlage.
- Alle Regeln liegen auf dem Server. Welche Statuswechsel ein Job kann, was reserviert ist und was auf einem Bon steht,
  entscheidet die API. Eine neue Oberfläche muss nur anzeigen und abschicken.
- Einzige Ausnahme: `ReceiptAmount` (Stück → Lagermenge) rechnet auch in der UI. Für JavaScript entweder nachbauen oder
  die fertige Menge von `/receipts/read` mitliefern lassen.
- Übersetzungen (`Web/wwwroot/lang`) nutzt die 3D-Ansicht schon aus JavaScript → [`languages.md`](languages.md).
- Installieren als App und Live-Kamera brauchen HTTPS. Das kann nginx jetzt → [`https.md`](https.md).

## 5. ⚪ Küche: nächste Schritte

Reihenfolge: erst einfache Rezepte mit den jetzigen Schritten und Stationen, später ein Roboterarm fürs Schneiden und eine Kamera, die prüft,
ob stimmt, was eine Station meldet.

- **Programm für den ESP32.** Kann sich aus dem `layout` selbst einrichten (`controllerId`, `pins`). Am besten mit dem Befehl `Test` anfangen: ein Motor, ein
  Knopf im Browser.
- **Erste echte Station.** Am einfachsten ein Dosierer (ESP32, Waage, Schnecke): kein Strom am Herd, Fehler sind harmlos.
  Nachrichten und Regeln stehen in [`simulated-kitchen.md`](simulated-kitchen.md).
- **Die eigene Küche nachbauen.** Maße eintragen und schauen, ob das Band überall hinkommt. Bei einer Küche über Eck fehlt noch ein
  zweites Band mit Übergabe.
- **Vorbereiten:** Was erst geschnitten werden muss, bringt das Band zu einem Platz für den Menschen und danach zum Topf.
- **Zwei Töpfe für ein Rezept:** Nudeln und Sauce getrennt, am Ende zusammen. Braucht eine Topf-Nummer pro Maschinenschritt.
- **Gleichzeitig fertig werden:** Das kürzere Rezept später anfangen. Die Zeiten dafür schätzt `Timeline` schon.
- **Der Greifer rührt auch:** Dann braucht es keinen eigenen Rührer mehr, und der Topf bleibt auf dem Herd. Er wird dann auch schmutzig (`Hygiene.cs`).
- **Laufenden Job speichern**, damit er einen Neustart der Api übersteht.

## 6. ⚪ Ideen

Stehen im Parkplatz am Ende von [`plan/inventory_stock_guide.md`](plan/inventory_stock_guide.md). Naheliegend als Nächstes:

- **Einkaufszettel fotografieren:** wie heute beim Kassenzettel. Jede Zeile einem Produkt zuordnen, Gekauftes auswählen, einlagern.
  Anders als auf einem Bon stehen dort meist keine Preise und oft keine Mengen, und Handschrift liest die Texterkennung schlecht.
- **Übersetzung vorschlagen** für Rezepte, mit einer KI im eigenen Netz.
- **Auswertung des Verlaufs:** Verbrauch pro Woche, daraus einen Mindestbestand vorschlagen.
- **Zusatzfelder** (`CustomField`) sind in Datenbank und DTOs vorbereitet, aber noch ohne Service und Oberfläche.
- **Suche mit der Tastatur** in langen Listen.

---

## Erledigt (Dezember 2026)

- ✅ 3D-Küche: Gewürze kommen in einem Löffel mit Waage statt durch ein Rohr, Trockenes rieselt als Körner.
- ✅ Beispielrezepte bleiben von selbst aktuell, solange sie niemand ändert. Auch der Reis wird jetzt abgegossen.
- ✅ Eigener Broker mit Passwort im Heimnetz, für echte Geräte → [`simulated-kitchen.md`](simulated-kitchen.md), "Eine echte Station bauen".
- ✅ 3D-Küche: Einzelne Teile testen (Bauen → Gerät → Testen), mit den MQTT-Nachrichten dazu.
- ✅ 3D-Küche: Abgießer mit Sieb, Pumpe und eigener Steuerung. Im Topf sieht man, wie viel darin ist.
- ✅ Liste der Gerichte, die die Küche kochen kann → [`dishes.md`](dishes.md).
- ✅ 3D-Küche: Schubketten statt Stangen, die aus dem Nichts kommen.
- ✅ 3D-Küche: Echte Öffnungen mit Klappe in allen Schränken, alles auf einer Linie mit Band und Aufzug.
- ✅ 3D-Küche: Die nächste Zutat wird schon geholt, während der Topf noch heizt oder ruht.
- ✅ 3D-Küche: Schieber mit Magnet, Rollen im Aufzug, Wendearm an der Spülmaschine. Nichts bewegt sich mehr von selbst.
- ✅ 3D-Küche: Greifer, der Dosen langsam im Topf auskippt, Gefrorenes direkt aus seinem Behälter, Namen der Stationen in jeder Sprache.
- ✅ 3D-Küche: Demo ohne Job, mit Beispielen oder einem eigenen Rezept.
- ✅ Maschinenrezept direkt beim Anlegen und Bearbeiten eines Rezepts erreichbar. "Über diese App" und "Unterstützen" in den Einstellungen.
- ✅ 3D-Küche: feste Fächer mit Shuttle in allen Schränken, gleichmäßige Bewegungen → [`simulated-kitchen.md`](simulated-kitchen.md), "Fächer und Shuttle".
- ✅ 3D-Küche: Gewürzkarussell und Auslauf direkt am Herd, zwei Herde mit zwei Töpfen gleichzeitig → [`simulated-kitchen.md`](simulated-kitchen.md).
- ✅ Rezepte in mehreren Sprachen, Seite "Übersetzen", englische Texte für die Beispielrezepte → [`languages.md`](languages.md), "Rezepte".
- ✅ Produktnamen pro Sprache, Suche in allen Sprachen, englische Namen für die Beispielprodukte → [`languages.md`](languages.md), "Produktnamen".
- ✅ Lizenz AGPL-3.0 (`LICENSE`), Link zum Quellcode in den Einstellungen.
- ✅ 3D-Küche: Schränke mit eigenem Inhalt, Band mit Dosen, Wasseranschluss mit Ventil und Durchflussmesser, Probelauf, drei einfache
  Rezepte, Standardküche per Knopf, Bandmotor mit Gewicht und Drehmoment, Aufzug, Topfschrank,
  virtuelle ESP32 mit Pins, nummerierte Töpfe und Dosen mit Hygiene-Stufen, Spülmaschine und "Aufräumen" → [`simulated-kitchen.md`](simulated-kitchen.md).
- ✅ HTTPS in nginx mit eigenem Zertifikat → [`https.md`](https.md).
- ✅ Umstieg auf .NET 11.
- ✅ Nur noch nginx ist von außen erreichbar, drei getrennte Netze für Oberfläche, Geräte und Datenbank → [`README.md`](README.md), "Sicherheit".
- ✅ Dokumentation: Einstieg in [`README.md`](README.md), dazu [`architecture.md`](architecture.md) und [`development.md`](development.md).
- ✅ Deutsch und Englisch, umschaltbar in den Einstellungen → [`languages.md`](languages.md).
- ✅ Simulierte Küche mit 3D-Ansicht zum Nachbauen, Steuerung über MQTT → [`simulated-kitchen.md`](simulated-kitchen.md).
- ✅ Verlauf aller Bestandsänderungen, Mindestbestand, Einkaufsliste → Aufgabe 7 und 8 im Stock-Guide.
- ✅ Wochenplan (`/plan`) und Rezeptvorschläge für bald Ablaufendes (Startseite).
- ✅ Rezept für Menschen und Maschinenrezept getrennt, Checkliste auf der Job-Seite → [`machine-recipes.md`](machine-recipes.md).
- ✅ Home Assistant über MQTT → [`home-assistant.md`](home-assistant.md).
- ✅ Login mit Haushalts-Passwort und API-Key, tägliche Sicherung nach `./backups` → `.env.example`, `docker/backup.sh`.
- ✅ Barcode- und Kassenzettel-Scan neu gebaut, Laden-Erkennung und Open Food Facts repariert.
- ✅ `JobStatus` mit Reservierung, Verfügbarkeit pro Rezept und Job → Abschnitt "Reservieren" im Stock-Guide.
- ✅ Entsorgen und Korrigieren einzelner Chargen. Lagerort mit Bestand löschen → 409.
- ✅ Integrationstests mit echtem Postgres (`tests/SmartHomeAutomation.Api.Tests/Integration`). Sie brauchen Docker oder
  Podman (`systemctl --user enable --now podman.socket`).
- ✅ Aufgeräumt: `ResponseWrapper`, doppelte Einstellungen in den csproj, MAUI-Pakete.
