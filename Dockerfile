# Builds and runs EcoKoin.Api (the server the desktop app talks to).
# Railway/Render/Fly build this from the repository root; secrets are supplied as environment variables, never baked in:
#   ECOKOIN_DB_CONNECTION, ECOKOIN_JWT_SECRET (32+ random characters), ECOKOIN_WEATHER_API_KEY
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/EcoKoin.Core/ src/EcoKoin.Core/
COPY src/EcoKoin.Api/ src/EcoKoin.Api/
RUN dotnet publish src/EcoKoin.Api/EcoKoin.Api.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
# Hosts such as Railway tell the container which port to listen on through PORT.
ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet EcoKoin.Api.dll"]
