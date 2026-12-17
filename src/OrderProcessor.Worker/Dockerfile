FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY src/Shared.Contracts/Shared.Contracts.csproj src/Shared.Contracts/
COPY src/Shared.Data/Shared.Data.csproj src/Shared.Data/
COPY src/OrderProcessor.Worker/OrderProcessor.Worker.csproj src/OrderProcessor.Worker/
RUN dotnet restore src/OrderProcessor.Worker/OrderProcessor.Worker.csproj

COPY src/Shared.Contracts/ src/Shared.Contracts/
COPY src/Shared.Data/ src/Shared.Data/
COPY src/OrderProcessor.Worker/ src/OrderProcessor.Worker/
RUN dotnet publish src/OrderProcessor.Worker/OrderProcessor.Worker.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "OrderProcessor.Worker.dll"]
