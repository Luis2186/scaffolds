---
name: docker
description: "Trigger: Docker, Dockerfile, multi-stage build, container, image, docker-compose, distroless, .dockerignore. Container build & orchestration best practices."
license: MIT
metadata:
  author: community-adapted
  version: "1.0"
---

## Activation Contract

Activate when the user is:
- Writing or reviewing a Dockerfile (any language/runtime)
- Setting up `docker compose` for local multi-service orchestration
- Asking about image size, layer caching, secrets in images, or base image choices
- Troubleshooting build performance or container security

Do NOT activate for CI pipeline YAML that only calls `docker build`; defer to `github-actions` skill.

## Hard Rules

1. **Always multi-stage**: separate build stage from runtime stage — never ship build tooling in the final image.
2. **Copy only needed artifacts**: `COPY --from=build /app/publish .` — nothing else from the build stage.
3. **Pin exact version tags**: `mcr.microsoft.com/dotnet/aspnet:8.0.12-bookworm-slim` not `aspnet:latest`.
4. **Prefer minimal runtime bases**: distroless, `-alpine`, or `-slim` variants; avoid full `debian`/`ubuntu` unless a dep requires it.
5. **Run as non-root**: create a dedicated user/group in the final stage and `USER` switch before `ENTRYPOINT`.
6. **Add `.dockerignore`**: exclude `.git`, `node_modules`, `bin/`, `obj/`, `*.env`, secrets, and local IDE config.
7. **Order layers for cache efficiency**: install dependencies before copying source code.
8. **Never bake secrets**: use `--secret id=mysecret,src=...` (BuildKit) or runtime env vars; never `ARG` for credentials.
9. **Add `HEALTHCHECK`**: every service image must declare a health check.
10. **One process per container**: single responsibility; use `docker compose` for multi-service setups.
11. **Use `docker compose`** (v2 CLI, `compose.yml`) for local orchestration: healthchecks, `depends_on` with `condition`, named volumes, explicit networks.
12. **Scan images**: after build, run `docker scout cves` or equivalent (cross-ref: `dotnet-security` for .NET images).

## Decision Gates

| Scenario | Choice |
|---|---|
| Runtime needs glibc (e.g. native libs) | `-slim` (Debian slim) |
| Runtime is fully static / no shell needed | `gcr.io/distroless/...` |
| Need shell for debugging in dev | `-alpine` with explicit `apk add` in dev stage only |
| Secret needed at build time only | BuildKit `--secret`, never `ARG` |
| Secret needed at runtime | Inject via env or secret manager at container start |
| Multi-service local dev | `compose.yml` with `profiles` for optional services |
| Multi-service production | Kubernetes manifests — `compose` is not a prod orchestrator |

## Execution Steps

1. Identify the runtime (language, framework, output type).
2. Choose base images: builder image (full SDK) → runtime image (minimal).
3. Structure Dockerfile: deps layer → source copy → build → final stage with non-root user + healthcheck.
4. Write `.dockerignore` before writing the Dockerfile.
5. Enable BuildKit: `DOCKER_BUILDKIT=1` or `# syntax=docker/dockerfile:1` at top of file.
6. For multi-service: write `compose.yml` with `healthcheck`, `depends_on: condition: service_healthy`, named volumes, and an explicit network.
7. Verify: `docker build --no-cache`, `docker scout cves <image>`, `docker compose up --wait`.

## Output Contract

Produce:
- A `Dockerfile` using multi-stage build with pinned tags, non-root user, and `HEALTHCHECK`
- A `.dockerignore` alongside the Dockerfile
- A `compose.yml` when multi-service orchestration is requested
- Inline comments explaining non-obvious choices (layer order, user creation, base image rationale)

Do NOT produce:
- Shell scripts to wrap `docker` commands
- Images that run as root
- `latest` tags on any base image

## References

- [Dockerfile examples & BuildKit notes](references/dockerfiles.md)
- [docker compose orchestration patterns](references/compose.md)
- Cross-ref: `dotnet-security` — image vulnerability scanning
- Cross-ref: `github-actions` — building and pushing images in CI
