# Layer 3 — Publishing Hardening

Only applies when your project publishes packages to the npm registry. Skip for consumer-only projects.

## Threat context

2025–2026 supply-chain attacks increasingly target maintainer credentials: stolen npm tokens, session hijacking, and SIM-swap on TOTP accounts. These three controls make credential theft insufficient to publish malicious versions.

## OIDC Trusted Publishing (no long-lived tokens)

npm supports OpenID Connect (OIDC) — the same model as PyPI trusted publishing. GitHub Actions gets a short-lived OIDC token per workflow run; npm verifies it and only allows publishing from your approved workflow. No long-lived `NPM_TOKEN` stored in secrets.

Cross-reference: see `github-actions` skill for the full OIDC workflow patterns and environment configuration.

```yaml
# .github/workflows/publish.yml
name: Publish

on:
  release:
    types: [published]

permissions:
  contents: read
  id-token: write   # Required for OIDC — grants a short-lived token per run

jobs:
  publish:
    runs-on: ubuntu-latest
    environment: npm-publish   # Matches the npm trusted publisher config

    steps:
      - uses: actions/checkout@11bd71901bbe5b1630ceea73d27597364c9af683 # v4.2.2

      # Install pnpm BEFORE setup-node so the pnpm cache can resolve correctly
      - uses: pnpm/action-setup@a7487c7e89a18df4991f7f222e4898a00d66ddda # v4.1.0
        with:
          version: 11

      - uses: actions/setup-node@cdca7365b2dadb8aad0a33bc7601856ffabcc48e # v4.3.0
        with:
          node-version: 22
          registry-url: https://registry.npmjs.org
          cache: "pnpm"

      - name: Install dependencies
        run: pnpm install --frozen-lockfile

      - name: Build
        run: pnpm build

      - name: Publish
        # Do NOT set NODE_AUTH_TOKEN — it overrides OIDC. The OIDC token is
        # issued automatically via id-token: write + npm's trusted publisher config.
        # --provenance is OPTIONAL here: npm trusted publishing generates and attaches
        # provenance attestations automatically. The flag is a no-op / redundant.
        run: npm publish --access public
```

### Configuring OIDC on npm

1. Log in to npmjs.com → package settings → "Trusted Publishers"
2. Add a GitHub Actions publisher:
   - Owner: your GitHub org or username
   - Repository: the publishing repo
   - Workflow file: `publish.yml`
   - Environment: `npm-publish` (must match the workflow `environment:` field)
3. Once configured, the workflow authenticates via OIDC token — no `NPM_TOKEN` needed

## Provenance

Under npm **trusted publishing** (OIDC), provenance attestations are generated and published **automatically** — you do not need `--provenance`. The attestation is stored in the npm Transparency Log and is publicly verifiable:

```bash
# Consumers can verify provenance
npm audit signatures
```

A package published via a trusted publisher shows a "Verified" badge on npmjs.com. Any version published outside the trusted workflow lacks this attestation — a visible signal to consumers.

**Version requirements for trusted publishing:** npm CLI ≥ 11.5.1 and Node.js ≥ 22.14.0. (The older "npm 9.5+ / Node 18.17+" requirement applies only to the manual `--provenance` flag without trusted publishing — a different, weaker setup.) OIDC permissions in the workflow (`id-token: write`) are also required.

## FIDO-based 2FA (hardware keys / passkeys)

TOTP (authenticator app) 2FA is deprecated for high-impact npm packages. npm now supports and recommends FIDO2 hardware security keys (YubiKey, Titan) and passkeys.

Setup:
1. npmjs.com → Account Settings → Two-Factor Authentication
2. Select "Security key or passkey"
3. Register your FIDO2 device
4. Optionally register a passkey as backup

Why FIDO over TOTP:
- TOTP codes are phishable (real-time phishing proxies can relay them)
- FIDO2 is origin-bound — a key registered on `npmjs.com` cannot be used on a phishing site
- Passkeys are device-bound and resistant to credential-stuffing attacks

For organizations: enforce 2FA policy at the npm org level (Settings → Security → "Require two-factor authentication").
