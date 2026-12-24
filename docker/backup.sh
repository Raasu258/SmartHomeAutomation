#!/bin/sh
# Läuft im Container "backup" (siehe docker-compose.yml): sichert die Datenbank beim Start und danach alle 24 Stunden.
# Dateien älter als KEEP_DAYS Tage werden gelöscht.
#
# Zurückspielen (überschreibt den aktuellen Stand!), Api vorher anhalten:
#   podman compose stop api
#   podman compose exec -T postgres pg_restore -U postgres -d smarthome --clean --if-exists < backups/smarthome-2026-12-24_1800.dump
#   podman compose start api
set -u

while true; do
    # Mit Uhrzeit: Startet man nach einem Datenverlust neu, darf die leere Sicherung die gute von heute nicht überschreiben.
    file="/backups/smarthome-$(date +%F_%H%M).dump"

    # Erst unter anderem Namen schreiben: Bricht es mittendrin ab, bleibt die letzte gute Sicherung stehen.
    # -Fc ist das komprimierte Format von Postgres, pg_restore kann daraus auch einzelne Tabellen holen.
    if pg_dump -Fc -f "$file.tmp" && mv "$file.tmp" "$file"; then
        echo "Gesichert: $file ($(du -h "$file" | cut -f1))"
        # Nur aufräumen, wenn gerade eine neue Sicherung entstanden ist. Sonst löscht ein Fehler nach und nach alle.
        find /backups -name 'smarthome-*.dump' -mtime "+$KEEP_DAYS" -delete
    else
        echo "Sicherung fehlgeschlagen, nächster Versuch in 24 Stunden." >&2
        rm -f "$file.tmp"
    fi

    # Im Hintergrund schlafen, damit "compose down" nicht 10 Sekunden auf den Container warten muss.
    trap 'exit 0' TERM INT
    sleep 86400 & wait $!
done
