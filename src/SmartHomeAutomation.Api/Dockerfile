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
RUN dotnet restore src/SmartHomeAutomation.Api/SmartHomeAutomation.Api.csproj

# Dann den eigentlichen Code.
COPY src/ src/
RUN dotnet publish src/SmartHomeAutomation.Api/SmartHomeAutomation.Api.csproj \
    --configuration Release --no-restore --output /app

# --- Stage 2: ausführen (kleines Runtime-Image, ohne SDK und Quellcode) ---
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Die offiziellen .NET-Images bringen einen unprivilegierten User mit.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "SmartHomeAutomation.Api.dll"]
