#!/bin/sh
# Läuft beim Start des Containers "web" (das nginx-Image führt alles in /docker-entrypoint.d aus).
# Liegt ein Zertifikat in docker/certs, hört nginx zusätzlich auf HTTPS. Ohne Zertifikat bleibt es bei HTTP, statt dass
# nginx gar nicht startet. Anleitung: src/docu/https.md
set -eu

if [ -f /certs/smarthome.crt ] && [ -f /certs/smarthome.key ]; then
    cat > /etc/nginx/https.conf <<'CONF'
listen 8443 ssl;
http2 on;
ssl_certificate     /certs/smarthome.crt;
ssl_certificate_key /certs/smarthome.key;
CONF
    echo "HTTPS ist an (Port 8443)."
else
    rm -f /etc/nginx/https.conf
    echo "HTTPS ist aus: smarthome.crt und smarthome.key fehlen in docker/certs."
fi
