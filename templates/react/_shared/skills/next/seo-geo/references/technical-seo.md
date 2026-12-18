# Technical SEO Reference

## Audit Categories (9 areas)

### 1. Crawlability

**robots.txt checklist:**
- File exists at `https://example.com/robots.txt`
- References XML sitemap: `Sitemap: https://example.com/sitemap.xml`
- Does not accidentally disallow important resources (CSS, JS, images)
- AI crawler access configured intentionally (see table below)

**AI crawler robots.txt configuration:**
```
# Allow AI search crawlers (citation visibility)
User-agent: GPTBot
Allow: /

User-agent: OAI-SearchBot
Allow: /

User-agent: ClaudeBot
Allow: /

User-agent: PerplexityBot
Allow: /

# Block training-only crawlers if desired
User-agent: Google-Extended
Disallow: /

User-agent: CCBot
Disallow: /
```

Note: `Google-Extended` blocks Gemini training only — it does NOT affect Google Search or AI Overviews (those use `Googlebot`).

**XML sitemap checklist:**
- Exists and is valid XML
- Referenced in robots.txt
- Contains only 200-status, indexed URLs
- No noindexed pages, redirect chains, or 404s
- Under 50,000 URLs per file (use a sitemap index for larger sites)
- `<lastmod>` values are accurate (not all identical — that signals fake dates)
- Does NOT include `<priority>` or `<changefreq>` (Google ignores these)

**Sitemap format:**
```xml
<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
  <url>
    <loc>https://example.com/page-slug/</loc>
    <lastmod>2025-06-01</lastmod>
  </url>
</urlset>
```

---

### 2. Indexability

- **Canonical tags**: self-referencing on unique pages; point to the canonical URL on duplicates
- **noindex**: flag any accidental noindex on important pages
- **Canonical vs noindex conflict**: canonical wins in most cases but behavior is inconsistent — always fix the conflict
- **Parameter URLs**: use canonical to base URL or exclude in Search Console
- **Duplicate content**: www vs non-www, trailing slash vs none — pick one, redirect the other, set canonical
- **Index bloat**: review /tag/, /author/, /search/, /sort= URLs for accidental indexation
- **Pagination**: canonical each page to itself; include all pages in sitemap

---

### 3. SSR vs CSR — Critical for AI Crawlers

**AI crawlers do NOT execute JavaScript.** This is the most common cause of AI search invisibility.

| Rendering | Googlebot | AI Crawlers | Verdict |
|---|---|---|---|
| SSR / SSG (initial HTML has content) | Full | Full | Required for AI visibility |
| CSR (content injected by JS) | Delayed (2nd wave) | Invisible | Risk — fix for AI |
| Dynamic rendering (SSR for bots) | Full | Partial (depends on UA) | Better than pure CSR |

**Next.js guidance:**
- Use `getServerSideProps`, `getStaticProps`, or App Router Server Components for all SEO-critical content
- Never render title tags, meta descriptions, canonical tags, or JSON-LD only client-side
- Verify: view page source (Ctrl+U) — if critical content is absent, it's CSR

**December 2025 Google JS SEO clarifications:**
- If raw HTML canonical differs from JS-injected canonical, Google may use either — serve canonical in initial HTML
- `noindex` in raw HTML may be honored even if JS removes it — serve correct directives in initial HTML
- Google does NOT render JS on non-200 pages — any JS-injected content on error pages is invisible
- Product/Offer schema injected via JS faces delayed processing — include in initial HTML

---

### 4. Core Web Vitals

Current thresholds (75th percentile of field data):

| Metric | Good | Needs Improvement | Poor |
|---|---|---|---|
| LCP (Largest Contentful Paint) | < 2.5s | 2.5–4s | > 4s |
| INP (Interaction to Next Paint) | < 200ms | 200–500ms | > 500ms |
| CLS (Cumulative Layout Shift) | < 0.1 | 0.1–0.25 | > 0.25 |

**Critical:** INP replaced FID on **March 12, 2024**. FID was fully removed from all Chrome tools (CrUX API, PageSpeed Insights, Lighthouse) on **September 9, 2024**. Never reference FID in any output.

**Common LCP fixes:**
- Preload the LCP image: `<link rel="preload" as="image" href="hero.webp" fetchpriority="high">`
- Use `fetchpriority="high"` and `loading="eager"` on the hero image element
- Serve images in WebP format; use CDN
- Reduce server response time (TTFB < 600ms)

**Common CLS fixes:**
- Set explicit `width` and `height` attributes on all images and video embeds
- Reserve space for ads and dynamic injected content
- Avoid inserting content above existing content after page load

---

### 5. Canonical and Hreflang Basics

**Canonical:**
- Every page must have a self-referencing canonical (or point to the canonical version)
- Canonical must match the URL exactly (protocol, www, trailing slash)
- Avoid canonical chains (A→B→C — point A directly to C)

**Hreflang (multi-language / multi-region):**
- Every hreflang URL must be indexable
- hreflang must be bidirectional (if EN points to ES, ES must point back to EN)
- Include `x-default` for language chooser / default locale
- Implement via HTML `<link>` tags or XML sitemap (not HTTP headers for HTML pages)

---

### 6. Mobile Optimization

- **Viewport meta tag**: `<meta name="viewport" content="width=device-width, initial-scale=1">`
- **Mobile-first indexing**: 100% complete as of July 5, 2024 — Google exclusively uses mobile Googlebot for all sites
- Touch targets: minimum 48×48px with 8px spacing
- Base font size: minimum 16px
- No horizontal scroll on 375px viewport
- Do not serve different content to mobile vs desktop (mobile-first indexing will index the mobile version)

---

### 7. URL Structure

- Descriptive, hyphenated slugs (lowercase, no underscores)
- Logical hierarchy reflecting site architecture: `/category/subcategory/product/`
- URL length: flag anything over 100 characters
- Redirect chains: maximum 1 hop (A→B only, never A→B→C)
- 301 for permanent moves; 302 only for genuinely temporary redirects
- Consistent trailing slash policy (pick one, redirect the other)

---

### 8. Security Headers

| Header | Priority | Purpose |
|---|---|---|
| HTTPS enforced | Critical | Encrypted connection |
| HSTS | High | Prevents downgrade attacks |
| X-Content-Type-Options | High | Prevents MIME sniffing |
| X-Frame-Options / CSP frame-ancestors | Medium | Clickjacking protection |
| Content-Security-Policy | Medium | XSS mitigation |
| Referrer-Policy | Low | Controls referrer leakage |

---

### 9. IndexNow Protocol

IndexNow allows instant URL submission to Bing, Yandex, and Naver (not Google — Google has its own indexing API). Implement for faster indexation on non-Google search engines:

1. Generate a key file (e.g., `abc123.txt`) at root: `https://example.com/abc123.txt`
2. Submit via GET: `https://api.indexnow.org/indexnow?url=https://example.com/new-page&key=abc123`
3. Or submit in bulk via POST (up to 10,000 URLs)
4. Bing re-shares submissions with other IndexNow partners automatically

---

## Technical Scoring Weights

| Category | Weight |
|---|---|
| Crawlability | 15% |
| Indexability | 15% |
| SSR / JS Rendering | 15% |
| Core Web Vitals | 20% |
| Mobile | 10% |
| Security | 10% |
| URL Structure | 5% |
| Canonical / Hreflang | 5% |
| Sitemap quality | 5% |

---

## Sitemap Quality Gates

| Check | Severity |
|---|---|
| Invalid XML | Critical |
| > 50,000 URLs per file (without sitemap index) | Critical |
| Non-200 URLs in sitemap | High |
| Noindexed URLs in sitemap | High |
| Redirected URLs in sitemap | Medium |
| All identical `<lastmod>` values | Low |
| `<priority>` or `<changefreq>` present | Info (remove — Google ignores) |

**Programmatic / location pages warning:** 30+ near-duplicate location/doorway pages → require 60%+ unique content per page. 50+ pages → require explicit user justification (doorway page penalty risk).
