# Dockerfile Examples & BuildKit Notes

## Enable BuildKit

Always add this as line 1:
```dockerfile
# syntax=docker/dockerfile:1
```

Or set env before building:
```
DOCKER_BUILDKIT=1 docker build .
```

---

## Multi-stage: .NET 8 API

```dockerfile
# syntax=docker/dockerfile:1

# --- Build stage ---
FROM mcr.microsoft.com/dotnet/sdk:8.0.412-bookworm-slim AS build
WORKDIR /src

# 1. Restore deps first (cached unless .csproj changes)
COPY ["src/Api/Api.csproj", "src/Api/"]
RUN dotnet restore "src/Api/Api.csproj"

# 2. Copy source and publish
COPY src/ src/
WORKDIR /src/src/Api
RUN dotnet publish "Api.csproj" -c Release -o /app/publish --no-restore

# --- Runtime stage ---
FROM mcr.microsoft.com/dotnet/aspnet:8.0.12-bookworm-slim AS runtime
WORKDIR /app

# Non-root user
RUN addgroup --system --gid 1001 appgroup \
 && adduser  --system --uid 1001 --ingroup appgroup appuser

# Copy ONLY the published output
COPY --from=build /app/publish .

USER appuser

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

# aspnet:*-bookworm-slim does NOT include wget or curl.
# Use the dotnet-monitor / exec pattern, or install a tool explicitly:
#   RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
# Alternatively, rely on orchestrator-level health probes (Kubernetes, Azure Container Apps)
# and omit the HEALTHCHECK or use HEALTHCHECK NONE.
# Example with curl (requires the RUN above in this stage):
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD curl -f http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "Api.dll"]
```

### .dockerignore for .NET
```
.git
.github
.vs
bin/
obj/
*.user
*.md
tests/
**/*.env
**/secrets.*
```

---

## Multi-stage: Next.js App (standalone output)

Requires `output: 'standalone'` in `next.config.ts`.

```dockerfile
# syntax=docker/dockerfile:1

# --- Build stage (full install — devDependencies required by next build) ---
# Note: there is no separate "deps" stage here. next build needs typescript,
# @types/*, ESLint and other devDependencies; --omit=dev would break the build.
# The standalone output bundles its own minimal node_modules for the runtime stage.
FROM node:22.16-alpine AS builder
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

# --- Runtime stage ---
FROM node:22.16-alpine AS runtime
WORKDIR /app

ENV NODE_ENV=production
ENV PORT=3000

# Non-root user (node user ships in the node alpine image)
RUN addgroup --system --gid 1001 nodejs \
 && adduser  --system --uid 1001 nextjs

# Next.js standalone output
COPY --from=builder /app/.next/standalone ./
COPY --from=builder /app/.next/static ./.next/static
COPY --from=builder /app/public ./public

USER nextjs

EXPOSE 3000

# node:*-alpine ships BusyBox, which includes wget — valid here (unlike aspnet-slim, which has neither).
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
  CMD wget -qO- http://localhost:3000/api/health || exit 1

ENTRYPOINT ["node", "server.js"]
```

### .dockerignore for Next.js
```
.git
.github
.next
node_modules
*.md
.env*
!.env.example
.DS_Store
```

---

## Layer-caching rules

- **Deps before source**: copy manifest files (`package.json`, `*.csproj`) and restore/install before copying source. A source change won't bust the deps layer.
- **Static assets last**: if public assets change often, copy them after the build step.
- **One `RUN` chain per logical unit**: chain `apt-get update && apt-get install` in one `RUN`; don't split update from install (stale cache risk).
- **Don't copy unnecessary files**: rely on `.dockerignore`, not manual exclusions in `COPY` flags.

## BuildKit secret mount (never use ARG for credentials)

```dockerfile
# syntax=docker/dockerfile:1
FROM ... AS build
# Mount a secret file — it never appears in image layers
RUN --mount=type=secret,id=npm_token \
    NPM_TOKEN=$(cat /run/secrets/npm_token) npm ci
```

Build with:
```
docker build --secret id=npm_token,src=$HOME/.npmrc .
```
