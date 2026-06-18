# syntax=docker/dockerfile:1
# Multi-stage build for the Crawl Worker. Build context is the repo root (see
# docker-compose.yml), so paths below are relative to the solution root.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first, against just the csproj files, so the layer caches across source edits.
COPY src/CrawlDomain/CrawlDomain.csproj src/CrawlDomain/
COPY src/CrawlInfrastructure/CrawlInfrastructure.csproj src/CrawlInfrastructure/
COPY src/CrawlWorker/CrawlWorker.csproj src/CrawlWorker/
RUN dotnet restore src/CrawlWorker/CrawlWorker.csproj

# Now bring in the rest of the sources and publish a framework-dependent build.
COPY src/ src/
RUN dotnet publish src/CrawlWorker/CrawlWorker.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app ./

# The worker hosts a minimal Kestrel pipeline for GET /health; expose it on 8080.
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Development
EXPOSE 8080

ENTRYPOINT ["dotnet", "CrawlWorker.dll"]
