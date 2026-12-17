FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY src/Shared.Contracts/Shared.Contracts.csproj src/Shared.Contracts/
COPY src/Shared.Data/Shared.Data.csproj src/Shared.Data/
COPY src/InventoryReservation.Worker/InventoryReservation.Worker.csproj src/InventoryReservation.Worker/
RUN dotnet restore src/InventoryReservation.Worker/InventoryReservation.Worker.csproj

COPY src/Shared.Contracts/ src/Shared.Contracts/
COPY src/Shared.Data/ src/Shared.Data/
COPY src/InventoryReservation.Worker/ src/InventoryReservation.Worker/
RUN dotnet publish src/InventoryReservation.Worker/InventoryReservation.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "InventoryReservation.Worker.dll"]
