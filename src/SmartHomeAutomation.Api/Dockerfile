# Build-Kontext ist das Repo-Root (siehe docker-compose.yml), damit die Directory.*.props mitkommen.

# --- Stage 1: bauen (großes SDK-Image) ---
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /repo

# Erst nur Projektdateien kopieren und restoren. Solange sich keine .csproj/.props ändern,
# nutzt Docker diesen Layer aus dem Cache und lädt die NuGet-Pakete nicht neu.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/SmartHomeAutomation.Api/SmartHomeAutomation.Api.csproj             src/SmartHomeAutomation.Api/
COPY src/SmartHomeAutomation.Kitchen/SmartHomeAutomation.Kitchen.csproj     src/SmartHomeAutomation.Kitchen/
COPY src/SmartHomeAutomation.Inventory/SmartHomeAutomation.Inventory.csproj src/SmartHomeAutomation.Inventory/
COPY src/SmartHomeAutomation.Kitchen.Contracts/SmartHomeAutomation.Kitchen.Contracts.csproj     src/SmartHomeAutomation.Kitchen.Contracts/
COPY src/SmartHomeAutomation.Inventory.Contracts/SmartHomeAutomation.Inventory.Contracts.csproj src/SmartHomeAutomation.Inventory.Contracts/
COPY src/SmartHomeAutomation.Localization/SmartHomeAutomation.Localization.csproj               src/SmartHomeAutomation.Localization/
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
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Hier legt ASP.NET die Schlüssel für die Login-Cookies ab (Volume in docker-compose.yml). Das Verzeichnis muss schon im
# Image dem App-User gehören, sonst legt Docker es als root an und die Api darf nicht hineinschreiben.
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown -R $APP_UID /home/app

# Die offiziellen .NET-Images bringen einen unprivilegierten User mit.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "SmartHomeAutomation.Api.dll"]
