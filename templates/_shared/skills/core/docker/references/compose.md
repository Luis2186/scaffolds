# Docker Compose Orchestration Patterns

Use `docker compose` (v2, `compose.yml`) for **local multi-service development**. Not a production orchestrator — use Kubernetes for prod.

---

## Full example: App + Postgres + Redis

```yaml
# compose.yml  — requires Docker Compose v2.20+
name: myapp

services:
  api:
    build:
      context: .
      dockerfile: Dockerfile
      target: runtime          # Use the named final stage
    image: myapp/api:dev
    ports:
      - "8080:8080"
    environment:
      DATABASE_URL: "Host=db;Port=5432;Database=appdb;Username=app;Password=${DB_PASSWORD}"
      REDIS_URL: "redis://cache:6379"
    env_file:
      - .env.local             # Never commit this file
    depends_on:
      db:
        condition: service_healthy
      cache:
        condition: service_healthy
    networks:
      - backend
    restart: unless-stopped
    # aspnet:*-bookworm-slim includes NEITHER wget NOR curl — "CMD wget/curl" will fail at runtime.
    # Options (pick one):
    #   a) Install curl in the Dockerfile runtime stage and use:
    #        test: ["CMD", "curl", "-f", "http://localhost:8080/health"]
    #   b) HEALTHCHECK NONE here and rely on an orchestrator-level probe (k8s, ACA, etc.)
    #   c) Keep the Dockerfile HEALTHCHECK and omit the compose-level override entirely.
    # Example (a) — only valid when curl is installed in the image:
    # healthcheck:
    #   test: ["CMD", "curl", "-f", "http://localhost:8080/health"]
    #   interval: 30s
    #   timeout: 5s
    #   start_period: 15s
    #   retries: 3
    healthcheck:
      disable: true   # delegate to orchestrator probe or Dockerfile HEALTHCHECK

  db:
    image: postgres:16.4-alpine
    environment:
      POSTGRES_DB: appdb
      POSTGRES_USER: app
      POSTGRES_PASSWORD: "${DB_PASSWORD}"
    volumes:
      - postgres_data:/var/lib/postgresql/data
      - ./db/init:/docker-entrypoint-initdb.d:ro  # Init scripts
    networks:
      - backend
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U app -d appdb"]
      interval: 10s
      timeout: 5s
      start_period: 20s
      retries: 5

  cache:
    image: redis:7.4-alpine
    command: redis-server --save 60 1 --loglevel warning
    volumes:
      - redis_data:/data
    networks:
      - backend
    healthcheck:
      test: ["CMD", "redis-cli", "ping"]
      interval: 10s
      timeout: 3s
      start_period: 5s
      retries: 3

volumes:
  postgres_data:
  redis_data:

networks:
  backend:
    driver: bridge
```

---

## Key patterns

### `depends_on` with health conditions

Never use bare `depends_on` — it only waits for the container to START, not for the service to be READY.

```yaml
depends_on:
  db:
    condition: service_healthy   # waits for healthcheck to pass
  migrations:
    condition: service_completed_successfully  # waits for one-off job to exit 0
```

### Named volumes vs bind mounts

| Use | When |
|---|---|
| Named volume (`postgres_data:`) | Persistent data; managed by Docker; survives `docker compose down` |
| Bind mount (`./src:/app/src`) | Live code reload in dev; source on host, runs in container |

Never use a bind mount for database files on macOS/Windows — performance is terrible.

### Environment variables

- **Never hardcode secrets** in `compose.yml`. Use `.env.local` (gitignored) or `env_file`.
- Use `${VAR}` substitution from shell or `.env` file at the compose root.
- `.env` at compose root is auto-loaded; use `env_file` for additional files.

```yaml
env_file:
  - .env.local
```

---

## Dev vs prod compose notes

### Dev overrides (`compose.override.yml`)

Docker Compose auto-merges `compose.override.yml` when present. Use it for dev-only additions without touching the base file:

```yaml
# compose.override.yml  (gitignored or committed as dev config)
services:
  api:
    build:
      target: development      # Build the dev stage instead of runtime
    volumes:
      - ./src:/app/src:cached  # Live reload
    environment:
      ASPNETCORE_ENVIRONMENT: Development
      NODE_ENV: development
  
  db:
    ports:
      - "5432:5432"            # Expose locally for DB clients — only in dev
```

For prod, build and push a versioned image; do not use compose for deployment.

### Profiles for optional services

```yaml
services:
  mailhog:
    image: mailhog/mailhog:v1.0.1
    profiles: [dev-tools]      # Only starts with: docker compose --profile dev-tools up
    ports:
      - "8025:8025"
```

---

## Common commands

```bash
# Start all services in background, wait until healthy
docker compose up -d --wait

# Rebuild the api image and restart only that service
docker compose up -d --build api

# Tail logs for a specific service
docker compose logs -f api

# One-off command in a running container
docker compose exec api dotnet ef database update

# Tear down everything (keeps named volumes)
docker compose down

# Tear down and wipe volumes (destructive — deletes DB data)
docker compose down -v
```
