FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY src/Shared.Contracts/Shared.Contracts.csproj src/Shared.Contracts/
COPY src/Shared.Data/Shared.Data.csproj src/Shared.Data/
COPY src/OrderIngest.Api/OrderIngest.Api.csproj src/OrderIngest.Api/
RUN dotnet restore src/OrderIngest.Api/OrderIngest.Api.csproj

COPY src/Shared.Contracts/ src/Shared.Contracts/
COPY src/Shared.Data/ src/Shared.Data/
COPY src/OrderIngest.Api/ src/OrderIngest.Api/
RUN dotnet publish src/OrderIngest.Api/OrderIngest.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "OrderIngest.Api.dll"]
