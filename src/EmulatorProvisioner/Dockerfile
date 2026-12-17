FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY src/Shared.Contracts/Shared.Contracts.csproj src/Shared.Contracts/
COPY src/Shared.Data/Shared.Data.csproj src/Shared.Data/
COPY src/EmulatorProvisioner/EmulatorProvisioner.csproj src/EmulatorProvisioner/
RUN dotnet restore src/EmulatorProvisioner/EmulatorProvisioner.csproj

COPY src/Shared.Contracts/ src/Shared.Contracts/
COPY src/Shared.Data/ src/Shared.Data/
COPY src/EmulatorProvisioner/ src/EmulatorProvisioner/
RUN dotnet publish src/EmulatorProvisioner/EmulatorProvisioner.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "EmulatorProvisioner.dll"]
