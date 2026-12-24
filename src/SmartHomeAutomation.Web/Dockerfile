# Build-Kontext ist das Repo-Root (siehe docker-compose.yml).

# --- Stage 1: Blazor-App bauen ---
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /repo

COPY Directory.Build.props Directory.Packages.props ./
COPY src/SmartHomeAutomation.Web/SmartHomeAutomation.Web.csproj                                 src/SmartHomeAutomation.Web/
COPY src/SmartHomeAutomation.UI/SmartHomeAutomation.UI.csproj                                   src/SmartHomeAutomation.UI/
COPY src/SmartHomeAutomation.Kitchen.Contracts/SmartHomeAutomation.Kitchen.Contracts.csproj     src/SmartHomeAutomation.Kitchen.Contracts/
COPY src/SmartHomeAutomation.Inventory.Contracts/SmartHomeAutomation.Inventory.Contracts.csproj src/SmartHomeAutomation.Inventory.Contracts/
COPY src/SmartHomeAutomation.Localization/SmartHomeAutomation.Localization.csproj               src/SmartHomeAutomation.Localization/
RUN dotnet restore src/SmartHomeAutomation.Web/SmartHomeAutomation.Web.csproj

COPY src/ src/
RUN dotnet publish src/SmartHomeAutomation.Web/SmartHomeAutomation.Web.csproj \
    --configuration Release --no-restore --output /app

# --- Stage 2: nur statische Dateien, ausgeliefert von nginx (kein .NET zur Laufzeit nötig) ---
# Voller Name mit docker.io: Podman kennt ohne eigene Konfiguration keine Kurznamen, Docker versteht beides.
FROM docker.io/library/nginx:1.29-alpine AS runtime
# Als Vorlage ablegen: Das Image ersetzt beim Start ${NGINX_LOCAL_RESOLVERS} und schreibt das Ergebnis nach conf.d.
# Der Filter sorgt dafür, dass nginx-Variablen wie $host und $uri unverändert bleiben.
ENV NGINX_ENTRYPOINT_LOCAL_RESOLVERS=1 NGINX_ENVSUBST_FILTER=^NGINX_
COPY src/SmartHomeAutomation.Web/nginx.conf /etc/nginx/templates/default.conf.template
COPY docker/https.sh /docker-entrypoint.d/30-https.sh
COPY --from=build /app/wwwroot /usr/share/nginx/html
EXPOSE 8080 8443
