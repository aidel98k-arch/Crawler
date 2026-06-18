# syntax=docker/dockerfile:1
# Build the Vite SPA, then serve the static bundle with nginx.

FROM node:20-alpine AS build
WORKDIR /app

# Install deps against the lockfile first so this layer caches across source edits.
COPY package.json package-lock.json ./
RUN npm ci

COPY . .

# VITE_API_BASE_URL is baked into the bundle at build time. The SPA runs in the
# browser, so it must reach the API at a host-visible URL — the port published by
# the api service in docker-compose.yml — not a Docker-internal hostname.
ARG VITE_API_BASE_URL=http://localhost:5080
ENV VITE_API_BASE_URL=$VITE_API_BASE_URL
RUN npm run build

FROM nginx:1.27-alpine AS runtime
# SPA routing: serve index.html for unknown paths so client-side routes work on refresh.
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
