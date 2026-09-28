# Build-Kontext ist das Repo-Root (siehe docker-compose.yml).

# --- Stage 1: Blazor-App bauen ---
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

COPY Directory.Build.props Directory.Packages.props ./
COPY src/SmartHomeAutomation.Web/SmartHomeAutomation.Web.csproj                                 src/SmartHomeAutomation.Web/
COPY src/SmartHomeAutomation.UI/SmartHomeAutomation.UI.csproj                                   src/SmartHomeAutomation.UI/
COPY src/SmartHomeAutomation.Kitchen.Contracts/SmartHomeAutomation.Kitchen.Contracts.csproj     src/SmartHomeAutomation.Kitchen.Contracts/
COPY src/SmartHomeAutomation.Inventory.Contracts/SmartHomeAutomation.Inventory.Contracts.csproj src/SmartHomeAutomation.Inventory.Contracts/
RUN dotnet restore src/SmartHomeAutomation.Web/SmartHomeAutomation.Web.csproj

COPY src/ src/
RUN dotnet publish src/SmartHomeAutomation.Web/SmartHomeAutomation.Web.csproj \
    --configuration Release --no-restore --output /app

# --- Stage 2: nur statische Dateien, ausgeliefert von nginx (kein .NET zur Laufzeit nötig) ---
FROM nginx:1.29-alpine AS runtime
COPY src/SmartHomeAutomation.Web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/wwwroot /usr/share/nginx/html
EXPOSE 8080
