# SmartHome: Überblick

Stand: 2026-12-24. **Hier anfangen.** Diese Seite sagt, was die App kann, wie man sie startet und wo der Rest steht.

Die App verwaltet Vorräte und Rezepte und steuert eine Küche, im Moment eine simulierte. Das Ziel dahinter, eine
automatische Küchenzeile, steht in [`../vision`](../vision/README.md).

## Welches Dokument wofür?

| Ich will … | Dokument |
|---|---|
| wissen, was noch offen ist | [`TODO.md`](TODO.md) |
| verstehen, wie der Code aufgebaut ist | [`architecture.md`](architecture.md) |
| am Code arbeiten (Rider, Migrationen, Tests) | [`development.md`](development.md) |
| Bestand, Reservieren, Einkaufsliste verstehen | [`plan/inventory_stock_guide.md`](plan/inventory_stock_guide.md) |
| Barcode- und Kassenzettel-Scan verstehen | [`agent/barcode-und-kassenzettel-scan.md`](../../agent/barcode-und-kassenzettel-scan.md) |
| Maschinenrezepte verstehen | [`machine-recipes.md`](machine-recipes.md) |
| die 3D-Küche benutzen oder ein echtes Gerät bauen | [`simulated-kitchen.md`](simulated-kitchen.md) |
| wissen, was die Küche alles kochen kann | [`dishes.md`](dishes.md) |
| die App auf dem Handy benutzen (HTTPS) | [`https.md`](https.md) |
| Home Assistant anbinden | [`home-assistant.md`](home-assistant.md) |
| Texte übersetzen, eine Sprache ergänzen | [`languages.md`](languages.md) |
| mitgelieferte Produkte und Rezepte ändern | [`plan/seed_data_guide.md`](plan/seed_data_guide.md) |
| C# und EF Core von Grund auf nachlesen | [`plan/smarthome_roadmap.md`](plan/smarthome_roadmap.md) (Lernplan vom Anfang) |

## Was die App kann

| Bereich | Seite | Funktionen |
|---|---|---|
| Start | `/` | Zahlen auf einen Blick, bald Ablaufendes, passende Rezepte dazu |
| Bestand | `/stock` | Einlagern von Hand, per Barcode oder Kassenzettel. Verbrauchen (früheres MHD zuerst), wegwerfen, korrigieren, umlagern, Verlauf |
| Lagerorte & Läden | `/storage` | Schränke, Kühlschrank, Läden für Bons und Laden-Barcodes |
| Katalog | `/products` | Produkte mit Bild, Kategorie, Mindestbestand, Varianten ("500 g", "1 kg") mit Barcodes |
| Rezepte | `/recipes` | Zutaten, Schritte, Bild, "Habe ich alles da?", Übersetzung, dazu das Maschinenrezept |
| Jobs | `/jobs` | Kochen planen und starten. Beim Start werden Zutaten reserviert, am Ende abgebucht |
| Wochenplan | `/plan` | Geplante Jobs der Woche |
| Einkaufsliste | `/shopping` | Berechnet sich aus Jobs und Mindestbestand, eigene Einträge möglich |
| Küche | `/twin/index.html` | 3D-Ansicht: Küche nachbauen und beim Kochen zusehen |
| Einstellungen | `/settings` | Sprache (Deutsch, Englisch), Lager ein- und ausblenden, Abmelden |

**Noch nicht mit echten Dingen getestet:** Home Assistant, echte Geräte (ESP32) und zerknitterte Kassenzettel.

## Starten

Voraussetzung ist Podman oder Docker mit Compose. .NET braucht man dafür nicht, das steckt in den Containern.

```bash
cp .env.example .env            # Passwort und Extras eintragen, alles optional
podman compose up -d --build    # beim ersten Mal dauert das ein paar Minuten
```

Dann `http://localhost:8081` öffnen.

Von anderen Geräten geht es nur verschlüsselt, über `https://<Name oder IP>:8443`. Dafür braucht nginx ein Zertifikat:
[`https.md`](https.md).

**Beispieldaten** (16 Produkte, 8 Rezepte mit Maschinenrezept). Darf man mehrfach aufrufen, es wird nichts doppelt angelegt:

```bash
curl -X POST http://localhost:8081/api/dev/seed
# Mit AUTH_PASSWORD zusätzlich:  -H "X-Api-Key: <AUTH_API_KEY aus .env>"
```

### Was dann läuft

```
Browser ──8443──► web (nginx) ──/api──► api ──────────► postgres ◄── backup (täglich → ./backups)
                                         │
                                         └── MQTT ──► Broker ◄──► simulator oder echte Geräte
                                                        ▲
                                                        └── Home Assistant
```

**Offen sind nur die beiden Ports von nginx**, 8443 (HTTPS) und 8081 (HTTP). Alles, was von außen kommt, geht durch nginx und dort nur an die Oberfläche oder die Api.

Auch untereinander sehen sich die Container nur, wenn sie zusammenarbeiten. Dafür gibt es drei Netze:

| Netz | Wer | Wozu |
|---|---|---|
| `frontend` | `web`, `api` | Oberfläche fragt Api |
| `devices` | `api`, `simulator`, `mqtt` | Api steuert Küchengeräte |
| `database` | `api`, `postgres`, `backup` | Daten lesen, schreiben, sichern |

Ein neuer Container kommt nur in die Netze, die er braucht. Ohne die Zeile `networks:` landet er im Netz `default`
und erreicht keinen der anderen.

| Container | Aufgabe | Läuft |
|---|---|---|
| `web` | Liefert die Oberfläche aus, reicht `/api` weiter | immer |
| `api` | Die ganze Logik. Bringt die Datenbank beim Start selbst auf den neuesten Stand | immer |
| `postgres` | Datenbank, Daten im Volume `pgdata` | immer |
| `backup` | Sichert täglich nach `./backups`, behält 14 Tage | immer |
| `simulator` | Virtuelle Küchengeräte | Profil `simulation` |
| `mqtt` | Broker, falls Home Assistant keinen mitbringt | Profil `broker` |

### Einstellungen in `.env`

| Variable | Wirkung | Leer heißt |
|---|---|---|
| `AUTH_PASSWORD` | Ein Passwort für den Haushalt | jeder im Netz darf alles |
| `AUTH_API_KEY` | Schlüssel für Programme, Header `X-Api-Key`. Geht nur zusammen mit `AUTH_PASSWORD` | kein Zugang für Programme |
| `APP_LANGUAGE` | Sprache der Texte für Home Assistant, `de` oder `en` | `de` |
| `COMPOSE_FILE` | Schaltet `docker-compose.dev.yml` dazu, siehe [`development.md`](development.md), oder `docker-compose.devices.yml` für echte Küchengeräte, siehe [`simulated-kitchen.md`](simulated-kitchen.md) | Datenbank, Scalar und Broker sind von außen nicht erreichbar |
| `COMPOSE_PROFILES` | `simulation`, `broker` oder beides mit Komma | nur die vier festen Container |
| `MQTT_HOST` | Adresse des Brokers, `mqtt` für den eigenen | Home Assistant und Küchengeräte aus |
| `MQTT_USERNAME`, `MQTT_PASSWORD` | Anmeldung am Broker | ohne Anmeldung |

Nach einer Änderung noch einmal `podman compose up -d`.

## Betrieb

| Aufgabe | Befehl |
|---|---|
| Neue Version starten | `podman compose up -d --build` |
| Logs ansehen | `podman compose logs -f api` |
| Anhalten, Daten bleiben | `podman compose down` |
| **Alles löschen, auch die Datenbank** | `podman compose down -v` |
| Sicherung zurückspielen | Befehle stehen oben in `docker/backup.sh` |

**`--build` nicht vergessen.** `podman compose up` allein startet das alte Image, auch wenn sich der Code geändert hat.

**Neue Version im Browser.** Die App liegt zum schnellen Start im Browser. Er fragt bei jedem Öffnen, beim Zurückkehren in den Tab
und alle 5 Minuten nach einer neuen. Gibt es eine, lädt sich die Seite neu, oder oben erscheint "Es gibt eine neue Version", falls
man schon etwas angeklickt hat. Wie das geht, steht in `Web/wwwroot/update.js`.

## Sicherheit

- **`AUTH_PASSWORD` setzen.** Aus dem Heimnetz kommt man nur über nginx und die Api an die Daten, und die Api prüft das Passwort.
  Ohne `AUTH_PASSWORD` lässt sie jeden durch.
- **Die Datenbank hat keinen offenen Port**, und nur `api` und `backup` sind mit ihr in einem Netz. Auch mit der
  Entwicklungsdatei ist sie nur vom selben Rechner erreichbar.
- **Der Broker ist nur auf Wunsch im Heimnetz**, mit `docker-compose.devices.yml` und dann immer mit Passwort. Unverschlüsselt, also nie ins Internet.
- **HTTPS** braucht ein eigenes Zertifikat, siehe [`https.md`](https.md). Port 8081 bleibt unverschlüsselt.
- **Die Api läuft im Container als `Development`.** Deshalb gibt es dort `/api/dev`, und die Datenbank wird beim
  Start angepasst. Bequem für ein Projekt zu Hause, nichts für das offene Internet.
