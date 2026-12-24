# Simulierte Küche und 3D-Ansicht

**Idee.** Die automatische Küchenzeile gibt es noch nicht, ihre Steuerung schon. Statt echter Geräte antwortet ein
Simulator, und eine 3D-Ansicht zeigt, was passiert. Später ersetzt man die virtuellen Geräte **eins nach dem anderen**
durch echte (ESP32). Die Steuerung merkt davon nichts, weil beide dieselben Nachrichten schicken.

```
Browser (3D-Ansicht) ── HTTP ──► Api ── MQTT ──► Broker ──► Simulator (virtuelle Geräte)
   zeigt an, schickt               │                   └──► echte Geräte (später)
   Änderungen am Bauplan           ├─ Bauplan (Datenbank)
                                   ├─ KitchenPlanner:  Maschinenrezept → Checkliste
                                   └─ KitchenRunner:   Checkliste abarbeiten
```

## Ausprobieren

1. In `.env` (Vorlage `.env.example`):
   ```
   COMPOSE_PROFILES=broker,simulation
   MQTT_HOST=mqtt
   ```
   Läuft schon ein Broker in Home Assistant: nur `simulation`, und `MQTT_HOST` bleibt dessen Adresse.
2. `podman compose up -d --build`, dann `http://localhost:8081` → Jobs → **Küche**.
3. Reiter **Bauen** → "Standardküche aufstellen". Der Knopf ersetzt nach Rückfrage auch eine vorhandene Küche.
4. Beispieldaten einspielen (`POST /api/dev/seed`, siehe [`README.md`](README.md)). Zum Anfangen eignen sich **Grießbrei**, dann
   **Couscous mit Erbsen**.
5. Einen Job anlegen, Reiter **Kochen** → Zeitraffer wählen → "Kochen".

**Probelauf** ist an, solange alle Geräte simuliert sind: Der echte Bestand ändert sich nicht, und der Job bleibt geplant. Ohne
Probelauf reserviert und verbraucht der Job die echten Zutaten.

**Alles ist Handarbeit?** Dann hat das Rezept noch kein Maschinenrezept. Auf der Rezeptseite "Anlegen", den Vorschlag prüfen,
speichern. Wie das zusammenhängt: [`machine-recipes.md`](machine-recipes.md).

**Ohne Container**, z. B. zum Debuggen in Rider: Broker mit
`podman run --rm -p 127.0.0.1:1883:1883 -v ./docker/mosquitto.conf:/mosquitto/config/mosquitto.conf:ro,z docker.io/library/eclipse-mosquitto:2`,
dann Api (mit `Mqtt__Host=localhost`), Web und Simulator starten. Weil Web und Api dann verschiedene Adressen haben, einmal in
der Browser-Konsole der 3D-Seite `localStorage.apiBase = "http://localhost:5055"` eintragen.

## Was die Küche tut

- **Kann es keine Station, macht es ein Mensch.** Die Küche hält an und fragt ("Von Hand zugeben: 1 Zwiebel"). Deshalb
  funktioniert schon eine leere Küche, und jede Station nimmt ein Stück Arbeit ab.
- **Vor dem Start wird geprüft**, ob alle nötigen Geräte da sind, keine Störung haben und die Behälter reichen.
- **Geht etwas schief, bleibt sie stehen und fragt:** wiederholen, von Hand erledigen oder Not-Aus. Sie rät nie.
- **Beim Dosieren zählt, was schon im Topf ist.** Nach einer Störung wird nur der Rest dosiert. Weiß niemand, wie viel drin
  ist (Gerät weg), gibt es kein "Wiederholen".
- **Nach dem Not-Aus** läuft der Job weiter als "läuft", bis man auf seiner Seite einträgt, was verloren ist.

## Wie die Zutaten in den Topf kommen

```
        A  [ Vorratsschrank ]                       Dose: Schrank → Aufzug → Band → Topf → leer zurück
        u
Spüle   f  Wasser  Salz  Öl  Herd  Rührer  Ausgabe  Kühl-Gefrier-Kombi
        z  ═══════════════ Band ═════════════════════════════
        u
        g  [ Topfschrank ]                          Topf: Topfschrank → Aufzug → Band → Herd
```

| Woher | Wofür | Was simuliert wird |
|---|---|---|
| **Dosierer** | was fast jedes Rezept braucht (Salz, Öl) | eigener Behälter, wird leer |
| **Wasseranschluss** | Wasser | Druck, Ventil, Durchflussmesser, Leck |
| **Schrank, Kühlschrank, Gefrierschrank, Kombi** | alles andere | füllt die Menge in eine Dose. Gekühltes und Gefrorenes kühlt den Topf ab, Gefrorenes muss erst auftauen |

- **Der Planer nimmt zuerst einen Dosierer**, sonst den Schrank mit dem größten Vorrat, sonst fragt er einen Menschen. Aus dem Schrank
  kommt nur, was als dosierbar eingetragen ist: Eine ganze Zwiebel gehört nicht in den Topf.
- **Das Band trägt immer nur eins**, den Topf oder eine Dose. Zum Arbeiten schiebt es den Topf auf die Station, dadurch ist es für
  die Dosen frei.
- **Das Band kommt 0,6 m weit** (bis zur Mitte der Station, `BeltTrack.Reach`). Steht etwas zu weit weg, sagt die Küche das vor dem
  Start. So merkt man beim Planen, ob es auch in echt passen würde.
  **Ans Band stellen** (unter "Bauen") schiebt ein Gerät an den nächsten freien Platz, `BeltDock.cs` sucht ihn. Ein kleines Band im
  Modell zeigt, welche Schränke verbunden sind.

### Fächer auf Schienen

In jedem Schrank hängen die Fächer an einer Schiene, die innen im Kreis läuft, wie bei einem Paternoster. Das gesuchte Fach fährt zur
**Luke** (grün), und nur dort sitzen Greifer und Waage. Ein Greifer, der jedes Fach selbst erreicht, wäre viel aufwendiger.

- Wie viele Fächer es gibt, folgt aus der Größe des Schranks (`Carousel.cs`). Jedes Produkt behält sein Fach (`StoredItem.Slot`).
- Die Schiene nimmt immer den kürzeren Weg herum.
- Der ESP32 weiß nach dem Einschalten nicht, wo sie steht. Er fährt einmal zum Endschalter und zählt ab da die Schritte des Motors.

### Aufzug

Was höher oder tiefer hängt als das Band, kommt nicht von selbst dorthin. Ein Aufzug **am Band und direkt neben dem Schrank** (höchstens
10 cm Lücke) überbrückt das. Fehlt er, sagt die Küche es vor dem Start. "Neben den Aufzug" stellt den Schrank passend hin.

- Ein Aufzug kann mehrere Schränke bedienen, in der Standardküche den Vorratsschrank oben und den Topfschrank unten.
- Die Regel steht nur in `BeltAccess.cs`. Planer, Simulator und 3D-Ansicht fragen alle dort nach.
- Bei Not-Aus bleibt die Ladung in der Kabine. "Wiederholen" fährt von dort weiter.

> In echt braucht er eine **Bremse, die ohne Strom schließt**. Sonst fällt die Kabine, sobald der Motor ausgeht. Dazu Endschalter oben und
> unten, die den Motor direkt abschalten, und eine Verkleidung, damit niemand hineingreift.

### Töpfe

Im **Topfschrank** hängen saubere Töpfe an einer Schiene, in der Standardküche sechs. Jedes Rezept nimmt sich einen neuen. "Auffüllen" unter
"Kochen" heißt: Jemand hat gespült und alle zurückgehängt. Gehen sie mitten in einem Job aus, hält die Küche an, bis aufgefüllt ist.
Ohne Topfschrank steht der Topf wie von selbst am Anfang des Bands.

### Motor und Gewicht

Das Band fährt sanft an und bremst rechtzeitig, damit nichts überschwappt. Wie viel es bewegen kann, hängt vom Motor ab:

```
Kraft          = Drehmoment / Radius der Rolle (2,5 cm)
Reibung        = 0,3 × Gewicht × 9,81
Beschleunigung = (Kraft − Reibung) / Masse, höchstens 0,2 m/s²
```

| Motor, am 2,4 m langen Band | Moment an der Rolle | bewegt bis zu |
|---|---|---|
| Kleiner Schrittmotor (NEMA 17) | 0,4 Nm | 4,4 kg |
| derselbe mit Riemen 1:2,5 (Standard) | 1 Nm | 12,4 kg |
| Großer Schrittmotor (NEMA 23) | 1,9 Nm | etwa 24 kg |
| Getriebemotor | 5 Nm | etwa 65 kg |

Der **Aufzug** hebt gegen die Schwerkraft, deshalb schafft derselbe Motor dort viel weniger: der Standardmotor (1 Nm) etwa 3,7 kg. Die Kabine
selbst zählt kaum, ein Gegengewicht gleicht sie aus.

Zum Gewicht zählen Topf (1 kg), Dose (150 g) und Inhalt. Reicht der Motor nicht, sagt die Küche das **vor** dem Start. Fährt
trotzdem etwas zu Schweres los (von Hand Zugegebenes kennt der Planer nicht), bleibt der Motor mit einer Störung stehen.

> Die Reibung ist geschätzt. In echt mit einer Federwaage messen, wie stark man am beladenen Band ziehen muss, und den Wert in
> `MotorDrive.cs` eintragen. Planer und Simulator rechnen beide damit.

### Inhalt der Schränke

Schrank unter **Bauen** antippen. Der Inhalt gehört nur zur 3D-Küche und liegt in der Datenbank (`StoredItems`).

- **Echten Bestand übernehmen** kopiert die Mengen eines Lagerorts. Produkte, die dort nicht liegen, bleiben im Schrank. Bei denselben
  Produkten gilt danach die echte Menge.
- **Hineinlegen** legt dazu, was es in echt nicht gibt. Beim Kochen wird nur dieser Inhalt weniger.

### Wasser

```
Hausanschluss → Absperrhahn → Magnetventil → Durchflussmesser → Auslauf
```

**Eine Pumpe braucht es nicht**, in der Leitung sind etwa 3 bar Druck. Nötig wäre sie nur bei Wasser aus einem Kanister. Der
Durchflussmesser ist der wichtigste Teil: Das Ventil weiß nur, dass es offen sein *soll*, nicht, ob etwas fließt.

| Knopf unter "Bauen" | Was passiert |
|---|---|
| Wasser abdrehen | Kein Druck. Beim Dosieren fließt 3 s lang nichts → Störung. Hahn zu und Druck weg sehen für den Sensor gleich aus |
| Leck auslösen | Es fließt, obwohl das Ventil zu ist. Nach 2 s wird abgesperrt, auch wenn niemand kocht |

Nach "Störung beheben" und "Wiederholen" kommt nur noch der Rest in den Topf.

> In echt: ein Magnetventil, das **ohne Strom zu** ist, und zusätzlich ein eigenes Absperrventil mit Lecksensor. Den Anschluss an die
> Trinkwasserleitung macht ein Installateur.

## Steuerungen (ESP32)

Ein Gerät ohne Steuerung verhält sich, als hätte es seine eigene. Wer es genauer will, stellt eine **Steuerung (ESP32)** auf und
schließt mehrere Geräte daran an (unter "Bauen", beim Gerät oder bei der Steuerung).

- **Jede Leitung bekommt einen passenden Pin**, umstecken geht von Hand. Welche Leitungen ein Gerät braucht, steht in `Wiring.cs`,
  welche Pins wofür taugen, in `Esp32.cs`.
- **Reichen die Pins nicht, wird das Anschließen abgelehnt.** Ein ESP32 hat 19 brauchbare Pins, die Standardküche 49
  Leitungen: Zwei reichen also nicht, drei schon. Sie nimmt vier (Band & Aufzug, Vorrat, Kühlen, Kochen), dann bleibt an jeder etwas frei,
  und stürzt eine ab, steht nur ihre Gruppe.
- **Daneben steht live, was auf der Leitung liegt.** So sucht man auch in echt Fehler: Bei einem Leck ist das Magnetventil aus, und der
  Durchflussmesser zählt trotzdem.
- **"Störung auslösen" lässt die Steuerung abstürzen.** Alles an ihr verstummt, der Herd geht aus, und ein laufender Befehl ist
  vergessen. Die Küche merkt das nach 8 Sekunden und fragt. "Störung beheben" startet sie neu.

| Pins | Warum (nicht) |
|---|---|
| 4, 13, 14, 16–19, 21–23, 25–27 | für alles Digitale |
| 32, 33 | auch analog, deshalb als Ausgang zuletzt |
| 34, 35, 36, 39 | nur Eingang. Brauchen für Schalter und Durchflussmesser einen eigenen Pull-up-Widerstand |
| 0, 2, 5, 12, 15 | nicht benutzt: entscheiden beim Einschalten, wie der Chip startet |
| 1, 3, 6–11 | nicht benutzt: USB und Flash-Speicher |

> Ein Pin liefert nur ein schwaches Signal mit 3,3 V. Motoren, Ventile und Heizung hängen in echt an einem Treiber oder Relais mit
> eigenem Netzteil, der ESP32 schaltet nur diesen.

## Eine echte Station bauen

In der 3D-Ansicht die Station (oder ihre Steuerung) auswählen und "Simuliert" ausschalten. Ab dann hält sich der Simulator heraus.

- **Ohne Steuerung:** die angezeigte Id ins Gerät übernehmen.
- **Mit Steuerung:** nur die Id der Steuerung übernehmen. Im `layout` stehen alle Geräte mit `controllerId` und `pins`, daraus kann sich
  der ESP32 selbst einrichten. Er hört dann auf die Befehle **aller** Geräte an ihm und meldet für jedes einzeln `state` und `result`.
 Mit einem echten Gerät ist auch der Zeitraffer aus.

Alle Nachrichten sind JSON. Der vollständige Aufbau steht in `Kitchen.Contracts/Stations/StationMessages.cs`.

| Thema | Richtung | Wann | Beispiel |
|---|---|---|---|
| `smarthome/kitchen/<id>/command` | an die Station | bei Bedarf | `{"id":"01a2…","action":"Dose","amount":200}` |
| `smarthome/kitchen/<id>/state` | von der Station | mindestens alle 2 s | `{"commandId":"01a2…","level":1800}` |
| `smarthome/kitchen/<id>/result` | von der Station | einmal pro Befehl, am Ende | `{"commandId":"01a2…","succeeded":true,"dosed":200}` |
| `smarthome/kitchen/layout` | an alle | alle 2 s, retained | `{"speed":1,"stations":[{"id":"…","kind":"Hob","controllerId":"…","pins":{"Heater":25,"TemperatureSensor":32},…}]}` |
| `smarthome/status` | an alle | bei Änderung, retained | `online` / `offline` |

Befehle je Gerät:

| Gerät | `action` | Felder |
|---|---|---|
| Dosierer, Wasseranschluss | `Dose` | `amount` in der Einheit des Produkts |
| Herd | `Heat` | `targetTemperature` (°C), `seconds` (Haltezeit **ab** Erreichen), `power` (Heizleistung in %, fehlt = voll) |
| Rührer | `Mix` | `seconds`, `power` (Drehzahl in %, fehlt = voll) |
| Schrank | `Fetch` | `productId`, `amount`, `unit`, `slot` (Nummer des Fachs), `isFrozen` (Gefrierfach der Kombi). Füllt eine Dose und schiebt sie aufs Band oder zur Luke am Aufzug |
| Topfschrank | `TakePot` | keine. Schiebt den nächsten Topf hinaus |
| Aufzug | `Carry` | `fromStationId`, `targetStationId`. Eins davon ist das Band |
| Band | `MovePot` | `targetStationId`, dessen Position steht im `layout` |
| Band | `TakePot` | keine. Nur in einer Küche ohne Topfschrank |
| Band | `EmptyBox` | `fromStationId` (Schrank oder Aufzug), `targetStationId` (Topf). Eine Wiederholung macht dort weiter, wo die Dose steht |
| alle | `Stop`, `Reset`, `Refill` | keine, und auch kein `result` |

Regeln, die jedes Gerät einhalten muss:

1. **Ohne Steuerung ausschalten.** Bei `smarthome/status` = `offline` und wenn die Verbindung zum Broker abreißt.
2. **Dieselbe Befehls-`id` nur einmal ausführen.** MQTT darf eine Nachricht doppelt zustellen.
3. **Erst `result`, dann den neuen `state` schicken.** Ein `state` ohne `commandId` heißt sonst "Befehl vergessen".
4. **Beim Dosieren immer `dosed` melden**, auch bei einem Fehler.

Wo Topf und Dose sind (`potX`, `potY`, `potZ`, `box`), meldet das Gerät, bei dem sie gerade sind, also Schrank, Aufzug oder Band. Schränke melden
außerdem `rail` (welches Fach an der Luke steht), der Aufzug `height`.

`signals` im `state` ist freiwillig und nur zum Anzeigen: `{"signals":{"Heater":100,"TemperatureSensor":87.5}}`.

`Simulator/Model/VirtualStation.cs` macht genau das und ist als Vorlage gedacht.

> **Sicherheit.** Software ersetzt keinen Schutz. Ein echtes Heizgerät braucht zusätzlich einen Temperaturbegrenzer und einen
> Schalter, der den Strom trennt, beides unabhängig von WLAN und Programm. Außerdem gehört vor den Broker ein Passwort und vor
> die App `AUTH_PASSWORD`: Wer Nachrichten schicken kann, kann den Herd einschalten.

## Wo steht was im Code?

1. `Kitchen/Domain/Entities/Station.cs` → ein Gerät oder Möbelstück im Bauplan.
2. `Kitchen/Application/Cooking/KitchenPlanner.cs` → aus Maschinenrezept und Bauplan wird die Checkliste. **Hier anfangen**, wenn sich ändern
   soll, *was* die Küche tut.
3. `Kitchen/Application/Cooking/KitchenRunner.cs` → führt die Schritte aus, Störungen, Not-Aus.
4. `Api/Stations/MqttStationGateway.cs` → verschickt Befehle, merkt sich Zustände, erkennt verstummte Geräte.
5. `Simulator/Model/` → Verhalten der virtuellen Geräte, ohne MQTT. `Pot.cs` ist die Physik, `VirtualTransporter.cs` das Band,
   `VirtualLift.cs` der Aufzug, `Motor.cs` der Antrieb von beiden, `Rail.cs` die Schiene in den Schränken.
6. `Web/wwwroot/twin/js/` → 3D-Ansicht in einfachem JavaScript: `main.js` (Ablauf), `scene.js` (Kamera, Auswählen),
   `models.js` (Formen), `carousel.js` (Schienen), `cookPanel.js`, `buildPanel.js`, `contentsEditor.js`,
   `wiringEditor.js` (Bedienung), `links.js` (Rohre, kleine Bänder, Kabel).
7. Tests: `Simulator.Tests` (Physik), `KitchenPlannerTests`, und `Api.Tests/Integration/SimulatedKitchenTests.cs`, wo Api, Broker und
   Simulator zusammen ein Rezept kochen.

**Neues Möbelstück:** Wert in `StationKind`, Zeile in `twin/js/kinds.js`, Form in `models.js`.
**Neues Gerät** zusätzlich: `StationKinds.IsDevice`, Leitungen in `Wiring.SignalsOf`, Unterklasse von `VirtualStation`, neue `StationAction`, Fall in `KitchenPlanner.Add`.

## Entscheidungen

- **Keine Physik-Engine.** Fallende Nudeln sehen gut aus, sagen aber nichts über die Steuerung. Simuliert wird, was sie wirklich
  beeinflusst: Aufheizen dauert je nach Menge, Kaltes kühlt den Topf ab, Behälter werden leer, Wege brauchen Zeit, Geräte fallen aus.
- **Eigener Container statt Attrappe in der Api.** So läuft der ganze Weg über MQTT, auch Verbindungsabbrüche.
- **Die 3D-Ansicht entscheidet nichts.** Sie fragt einmal pro Sekunde `GET /api/kitchen/live` und schickt Änderungen ab. Sie ist
  zugleich der Probelauf für den Umstieg von Blazor auf einfaches JavaScript.
- **Three.js liegt im Repo** (`twin/lib`, Version 0.188.0, MIT), damit die Seite ohne Internet und ohne Build-Schritt läuft.
  Aktualisieren: `three.module.js`, `three.core.js` und `OrbitControls.js` aus dem npm-Paket `three` ersetzen.

## Grenzen

- Ein Topf und ein Job gleichzeitig. Schritte laufen nacheinander, auch wenn zwei Stationen parallel arbeiten könnten.
- Der Stand eines laufenden Jobs liegt nur im Speicher. Startet die Api mitten im Kochen neu, schalten die Geräte ab, und der Job
  muss von Hand beendet werden.
- Das Band ist eine gerade Strecke. Eine Küche über Eck bräuchte ein zweites und eine Übergabe dazwischen.
- Der Simulator spielt das Verhalten eines ESP32 nach, nicht sein Programm. Eigene Firmware testet man damit von außen: Sie muss auf
  dieselben Nachrichten genauso antworten.
- Volle Töpfe nimmt ein Mensch aus der Ausgabe. Dass jemand spült, simuliert die Küche nicht, nur das Zurückhängen ("Auffüllen").
- Aufzug und Band warten aufeinander. In echt könnte der Aufzug schon die nächste Dose holen, während das Band noch fährt.
- Dosen sind immer sauber und immer da, und es gibt keine Größe, ab der eine zu klein wäre.
- Der Simulator weiß nicht, was jemand von Hand in den Topf gibt. Fast alles zählt für ihn als Wasser, verdampft wird nichts.
- Füllstand im Dosierer, Inhalt der Schränke und Bestand im Lager sind verschiedene Zahlen. Auffüllen bucht nichts um.
- Die Werte (Leistung, Dosiertempo) sind geschätzt, nicht gemessen. Mit echten Geräten in `Simulator/Model` anpassen.
