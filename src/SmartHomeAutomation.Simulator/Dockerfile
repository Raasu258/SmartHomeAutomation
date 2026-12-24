# Build-Kontext ist das Repo-Root (siehe docker-compose.yml). Aufbau wie beim Dockerfile der Api, dort steht mehr dazu.

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /repo

COPY Directory.Build.props Directory.Packages.props ./
COPY src/SmartHomeAutomation.Simulator/SmartHomeAutomation.Simulator.csproj                     src/SmartHomeAutomation.Simulator/
COPY src/SmartHomeAutomation.Kitchen.Contracts/SmartHomeAutomation.Kitchen.Contracts.csproj     src/SmartHomeAutomation.Kitchen.Contracts/
COPY src/SmartHomeAutomation.Inventory.Contracts/SmartHomeAutomation.Inventory.Contracts.csproj src/SmartHomeAutomation.Inventory.Contracts/
COPY src/SmartHomeAutomation.Localization/SmartHomeAutomation.Localization.csproj               src/SmartHomeAutomation.Localization/
RUN dotnet restore src/SmartHomeAutomation.Simulator/SmartHomeAutomation.Simulator.csproj

COPY src/ src/
RUN dotnet publish src/SmartHomeAutomation.Simulator/SmartHomeAutomation.Simulator.csproj \
    --configuration Release --no-restore --output /app

# Kein Webserver, deshalb reicht "runtime" statt "aspnet".
FROM mcr.microsoft.com/dotnet/runtime:11.0 AS runtime
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "SmartHomeAutomation.Simulator.dll"]
