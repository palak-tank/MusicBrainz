# Build from the repository root:  docker build -f src/MusicBrainz.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo

# Restore first so package downloads are cached between code changes.
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/MusicBrainz.Core/MusicBrainz.Core.csproj src/MusicBrainz.Core/
COPY src/MusicBrainz.Infrastructure/MusicBrainz.Infrastructure.csproj src/MusicBrainz.Infrastructure/
COPY src/MusicBrainz.Api/MusicBrainz.Api.csproj src/MusicBrainz.Api/
RUN dotnet restore src/MusicBrainz.Api/MusicBrainz.Api.csproj

COPY src/ src/
RUN dotnet publish src/MusicBrainz.Api/MusicBrainz.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
# The .NET images include a non-root "app" user.
USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "MusicBrainz.Api.dll"]
