# Build-Kontext ist das Repo-Root (siehe docker-compose.yml), damit die Directory.*.props mitkommen.

# --- Stage 1: bauen (großes SDK-Image) ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Erst nur Projektdateien kopieren und restoren. Solange sich keine .csproj/.props ändern,
# nutzt Docker diesen Layer aus dem Cache und lädt die NuGet-Pakete nicht neu.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/SmartHomeAutomation.Api/SmartHomeAutomation.Api.csproj             src/SmartHomeAutomation.Api/
COPY src/SmartHomeAutomation.Kitchen/SmartHomeAutomation.Kitchen.csproj     src/SmartHomeAutomation.Kitchen/
COPY src/SmartHomeAutomation.Inventory/SmartHomeAutomation.Inventory.csproj src/SmartHomeAutomation.Inventory/
COPY src/SmartHomeAutomation.Kitchen.Contracts/SmartHomeAutomation.Kitchen.Contracts.csproj     src/SmartHomeAutomation.Kitchen.Contracts/
COPY src/SmartHomeAutomation.Inventory.Contracts/SmartHomeAutomation.Inventory.Contracts.csproj src/SmartHomeAutomation.Inventory.Contracts/
COPY src/SmartHomeAutomation.SharedKernel/SmartHomeAutomation.SharedKernel.csproj               src/SmartHomeAutomation.SharedKernel/
# Nur die native Bildbibliothek (libvips) für die eigene Plattform holen statt für alle zehn (spart ca. 160 MB).
# uname -m liefert x86_64 bzw. aarch64 (Raspberry Pi), .NET erwartet x64 bzw. arm64.
# Nicht $TARGETARCH: Das setzt nur BuildKit, der klassische Docker-Builder lässt es leer.
RUN uname -m | sed 's/x86_64/x64/; s/aarch64/arm64/' > /tmp/arch && \
    dotnet restore src/SmartHomeAutomation.Api/SmartHomeAutomation.Api.csproj -a $(cat /tmp/arch)

# Dann den eigentlichen Code.
COPY src/ src/
RUN dotnet publish src/SmartHomeAutomation.Api/SmartHomeAutomation.Api.csproj \
    --configuration Release --no-restore -a $(cat /tmp/arch) --self-contained false --output /app

# --- Stage 2: ausführen (kleines Runtime-Image, ohne SDK und Quellcode) ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Kassenzettel-Scan: Tesseract ist die native Engine hinter dem .NET-Wrapper (NuGet "Tesseract"),
# der ruft sie nicht selbst mit -- ohne das Paket + Sprachdaten bleibt der Foto-Scan-Pfad ein 400.
# tessdata-Pfad: siehe ReceiptOcrOptions.TessDataPath (bei Bedarf per Ocr__TessDataPath überschreiben).
# Muss vor "USER $APP_UID" laufen, weil apt Root braucht.
# Der .NET-Wrapper (NuGet "Tesseract") bringt nur Windows-DLLs mit (dotnet publish legt sie nach
# /app/x64/*.dll bzw. /app/x86/*.dll) und sucht zur Laufzeit dort auch unter Linux -- nicht über die
# System-Bibliothekspfade. Deshalb reicht ein Symlink in /usr/lib nicht: Es muss ein .so mit genau dem
# erwarteten Namen direkt neben den DLLs in /app/x64 liegen (gleicher Name, "lib"-Präfix, ".so" statt ".dll").
# Zusätzlich braucht die Interop-Bibliothek selbst "libdl" (für dlopen) per P/Invoke -- moderne glibc
# (>= 2.34) hat libdl in libc aufgenommen und liefert nur noch die versionierte libdl.so.2, keinen
# unversionierten Namen mehr. .NET sucht dafür nur im App- und Runtime-Verzeichnis, nicht über ldconfig,
# deshalb der Symlink direkt in /app statt in /usr/lib.
RUN apt-get update && apt-get install -y --no-install-recommends tesseract-ocr tesseract-ocr-deu \
    && rm -rf /var/lib/apt/lists/* \
    && lept="$(dpkg -L liblept5 | grep -m1 '\.so\.[0-9]*$')" \
    && tess="$(dpkg -L libtesseract5 | grep -m1 '\.so\.[0-9]*$')" \
    && libdl="$(dpkg -L libc6 | grep -m1 'libdl\.so\.[0-9]*$')" \
    && ln -s "$lept" /app/x64/libleptonica-1.82.0.so \
    && ln -s "$tess" /app/x64/libtesseract50.so \
    && ln -s "$libdl" /app/libdl.so

# Die offiziellen .NET-Images bringen einen unprivilegierten User mit.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "SmartHomeAutomation.Api.dll"]
