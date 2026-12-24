# HTTPS mit eigener CA

**Warum?** Die App (Blazor in .NET 11) startet auf anderen Geräten nur über HTTPS. Außerdem geht das Passwort dann verschlüsselt
durchs WLAN, und die App lässt sich auf dem Handy installieren.

**Wie?** nginx im Container `web` macht das mit. Es braucht zwei Dateien:

| Datei | Inhalt |
|---|---|
| `docker/certs/smarthome.crt` | Zertifikat des Servers. Hat die CA Zwischenzertifikate, kommen sie darunter in dieselbe Datei |
| `docker/certs/smarthome.key` | Privater Schlüssel dazu, ohne Passwort |

Beide stehen in `.gitignore`. **Der Schlüssel der CA selbst gehört nicht hierher.**

## Einrichten

1. **Zertifikat ausstellen.** Name und IP durch die eigenen ersetzen. Im Zertifikat muss alles stehen, was später in der
   Adresszeile steht, sonst lehnt der Browser es ab:
   ```bash
   openssl req -new -newkey rsa:2048 -nodes -keyout smarthome.key -out smarthome.csr -subj "/CN=smarthome.home"
   printf 'subjectAltName=DNS:smarthome.home,IP:192.168.178.20\nextendedKeyUsage=serverAuth\n' > san.txt
   openssl x509 -req -in smarthome.csr -CA meine-ca.crt -CAkey meine-ca.key -CAcreateserial \
     -days 365 -extfile san.txt -out smarthome.crt
   ```
2. `smarthome.crt` und `smarthome.key` nach `docker/certs/` kopieren.
3. `podman compose up -d --build`, beim Erneuern des Zertifikats reicht `podman compose restart web`.
4. `podman compose logs web | grep HTTPS` muss "HTTPS ist an" zeigen.
5. `https://smarthome.home:8443` öffnen. Der Name muss im Router oder DNS auf den Rechner zeigen, sonst die IP nehmen.

**Auf jedem Gerät einmal das Zertifikat der CA** (`meine-ca.crt`, nicht den Schlüssel) installieren:

- **Android:** Einstellungen → nach "CA-Zertifikat" suchen → installieren.
- **iPhone:** Datei öffnen, Profil installieren, dann Einstellungen → Allgemein → Info → Zertifikatsvertrauenseinstellungen →
  einschalten. Ohne den letzten Schritt gilt es nicht. Das Server-Zertifikat darf höchstens 825 Tage gelten.
- **Firefox** hat je nach System eine eigene Liste: Einstellungen → Zertifikate.

## Gut zu wissen

- Port 8081 (HTTP) bleibt offen, für `localhost` und für Home Assistant, das die eigene CA nicht kennt. Öffnet jemand dort die
  Seite von einem anderen Gerät, erscheint ein Link zur verschlüsselten Adresse.
- Ohne die beiden Dateien läuft alles wie vorher, nur ohne HTTPS. Das entscheidet `docker/https.sh` beim Start.
