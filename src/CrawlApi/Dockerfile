# syntax=docker/dockerfile:1
# Multi-stage build for the Crawl API. Build context is the repo root (see
# docker-compose.yml), so paths below are relative to the solution root.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first, against just the csproj files, so the layer caches across source edits.
COPY src/CrawlDomain/CrawlDomain.csproj src/CrawlDomain/
COPY src/CrawlInfrastructure/CrawlInfrastructure.csproj src/CrawlInfrastructure/
COPY src/CrawlApi/CrawlApi.csproj src/CrawlApi/
RUN dotnet restore src/CrawlApi/CrawlApi.csproj

# Now bring in the rest of the sources and publish a self-contained framework build.
COPY src/ src/
RUN dotnet publish src/CrawlApi/CrawlApi.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

# Listen on 8080 inside the container (mapped to the host in docker-compose.yml).
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Development
EXPOSE 8080

ENTRYPOINT ["dotnet", "CrawlApi.dll"]
