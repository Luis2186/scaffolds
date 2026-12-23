#!/usr/bin/env bash
# Installs the frontend from its lockfile and runs its lint, types and tests.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../frontend"
pnpm install --frozen-lockfile
pnpm lint
pnpm typecheck
pnpm test
