# Home Assistant anbinden

**Idee.** Diese App weiß, was im Schrank liegt und was gekocht wird. Home Assistant kann benachrichtigen, vorlesen,
anzeigen und auf Uhrzeiten reagieren. Beides noch einmal selbst zu bauen lohnt nicht, also bekommt jeder seinen Teil:

```
Diese App ── MQTT ──► Broker ──► Home Assistant ──► Handy-App (Push), Dashboard, Sprachausgabe
    ▲                                  │
    └────────── HTTP + API-Key ────────┘   nur wenn Home Assistant etwas ändern will ("Milch auf die Liste")
```

Eine eigene Handy-App ist für Benachrichtigungen nicht nötig. Die offizielle Home-Assistant-App kann das schon, und
die Einkaufsliste selbst öffnet man im Browser (`/shopping`).

## Einrichten

1. In Home Assistant das Add-on **Mosquitto broker** installieren und die Integration **MQTT** hinzufügen.
2. Dort einen Benutzer für diese App anlegen (Einstellungen → Personen → Benutzer).
3. Hier `.env.example` nach `.env` kopieren, `MQTT_HOST`, `MQTT_USERNAME` und `MQTT_PASSWORD` ausfüllen, dann
   `podman compose up -d`.
4. Nach spätestens einer Minute erscheint in Home Assistant unter MQTT das Gerät **SmartHome** mit diesen Sensoren:

| Sensor | Wert | Attribute |
|---|---|---|
| `sensor.smarthome_einkaufsliste` | Anzahl offener Einträge | `items`, `text` |
| `sensor.smarthome_bald_ablaufend` | Anzahl Chargen, die in 3 Tagen ablaufen | `items`, `text` |
| `sensor.smarthome_unter_mindestbestand` | Anzahl Produkte | `items`, `text` |
| `sensor.smarthome_laufende_jobs` | Anzahl | `items`, `text` |
| `sensor.smarthome_geplanter_job` | Zeitpunkt des nächsten Jobs | `text` (Name) |
| `sensor.smarthome_kochen` | `aus`, `kocht`, `wartet`, `Störung` | `job`, `text` (was zu tun ist) |

`text` ist fertig formatiert, eine Zeile pro Eintrag, und passt direkt in eine Benachrichtigung. Mit `APP_LANGUAGE=en` in `.env`
ist er englisch. Namen und Werte der Sensoren bleiben deutsch, sonst würden bestehende Automationen nicht mehr passen.

Erscheint nichts: `podman compose logs api | grep MQTT` zeigt, ob die Verbindung steht.

## Beispiele für Automationen

In Home Assistant unter Einstellungen → Automationen → neue Automation → "Als YAML bearbeiten". `notify.mobile_app_handy`
durch den Namen des eigenen Handys ersetzen (Entwicklerwerkzeuge → Aktionen → nach "notify" suchen).

**Samstags die Einkaufsliste schicken**

```yaml
alias: Einkaufsliste am Samstag
triggers:
  - trigger: time
    at: "09:00:00"
conditions:
  - condition: time
    weekday: [sat]
  - condition: numeric_state
    entity_id: sensor.smarthome_einkaufsliste
    above: 0
actions:
  - action: notify.mobile_app_handy
    data:
      title: "Einkaufen: {{ states('sensor.smarthome_einkaufsliste') }} Sachen"
      message: "{{ state_attr('sensor.smarthome_einkaufsliste', 'text') }}"
      data:
        url: "https://192.168.178.20:8443/shopping"          # iPhone: Antippen öffnet die Liste
        clickAction: "https://192.168.178.20:8443/shopping"  # Android
```

**Melden, wenn etwas neu unter den Mindestbestand fällt**

```yaml
alias: Vorrat geht zur Neige
triggers:
  - trigger: state
    entity_id: sensor.smarthome_unter_mindestbestand
conditions:
  # Nur wenn es mehr geworden ist. Beim Neustart steht dort kurz "unavailable", das zählt nicht.
  - condition: template
    value_template: >
      {{ trigger.from_state.state | is_number and trigger.to_state.state | is_number
         and trigger.to_state.state | int > trigger.from_state.state | int }}
actions:
  - action: notify.mobile_app_handy
    data:
      title: Vorrat geht zur Neige
      message: "{{ state_attr('sensor.smarthome_unter_mindestbestand', 'text') }}"
```

**Melden, wenn die Küche jemanden braucht** (siehe [`simulated-kitchen.md`](simulated-kitchen.md))

```yaml
alias: Küche braucht Hilfe
triggers:
  - trigger: state
    entity_id: sensor.smarthome_kochen
    to: ["wartet", "Störung"]
actions:
  - action: notify.mobile_app_handy
    data:
      title: "Küche: {{ states('sensor.smarthome_kochen') }}"
      message: "{{ state_attr('sensor.smarthome_kochen', 'text') }}"
```

## Umgekehrt: Home Assistant trägt etwas ein

Dafür braucht es einen API-Key (`AUTH_API_KEY` in `.env`, wenn `AUTH_PASSWORD` gesetzt ist). In `configuration.yaml`:

```yaml
rest_command:
  smarthome_einkaufen:
    url: "http://192.168.178.20:8081/api/kitchen/shopping-list"
    method: post
    content_type: "application/json"
    headers:
      X-Api-Key: !secret smarthome_api_key
    payload: '{"text": {{ text | tojson }}}'
```

Danach geht in jeder Automation oder per Sprache: `action: rest_command.smarthome_einkaufen` mit `data: { text: Milch }`.

## Wo steht was im Code?

1. `Api/Mqtt/MqttConnection.cs` → Verbindung zum Broker, verbindet nach einem Ausfall neu.
2. `Api/HomeAssistant/HomeAssistantSensors.cs` → **hier neue Sensoren ergänzen**: eine Methode und eine Zeile.
3. `Api/HomeAssistant/HomeAssistantSensor.cs` → die Nachricht, an der Home Assistant einen Sensor erkennt.
4. `Api/HomeAssistant/HomeAssistantPublisher.cs` → schickt alle 30 Sekunden den aktuellen Stand.
5. `tests/…Api.Tests/Integration/HomeAssistantTests.cs` → startet einen Broker im Test und prüft, was ankommt.

## Entscheidungen

- **Im Takt statt bei jeder Änderung.** Kein Service muss wissen, dass es Home Assistant gibt. Nach einem Ausfall stimmt
  alles von selbst wieder.
- **Die App bleibt die Wahrheit.** Home Assistant bekommt nur Kopien. Löscht man dort etwas, ist es 30 Sekunden später wieder da.
- **Login vor Steuerung.** Bevor über diese App je etwas geheizt wird, `AUTH_PASSWORD` setzen. Das Passwort geht im Heimnetz
  unverschlüsselt über die Leitung. Für Zugriff von außen gehört ein Reverse-Proxy mit HTTPS davor.
