---
name: seo-geo
description: "Trigger: SEO, GEO, AEO, AI search, structured data, schema, JSON-LD, llms.txt, E-E-A-T, citability, Google AI Overviews, ChatGPT/Perplexity citation, e-commerce SEO. Conventional + AI-era SEO/GEO conventions."
license: MIT
metadata:
  author: community-adapted
  version: "1.0"
---

## Activation Contract

Activate on any of: SEO audit, on-page review, schema generation, technical crawl analysis, content E-E-A-T review, GEO/AEO citability work, AI search visibility, structured data validation, e-commerce product SEO, or sitemap work.

## Hard Rules

- Write self-contained answer blocks of **134-167 words**; place the direct answer in the first **40-60 words**.
- Use **question-based H2/H3 headings** that mirror natural query patterns.
- Cite specific stats with attribution (e.g., "47.9% of ChatGPT citations — Ahrefs 2025").
- **Front-load important content** — ~44% of AI citations come from the first 30% of a page (position bias).
- Allow AI search crawlers in robots.txt: `GPTBot`, `OAI-SearchBot`, `ChatGPT-User`, `Claude-User`, `Claude-SearchBot`, `PerplexityBot`. Allow `ClaudeBot` (Anthropic training) unless the site is opting out of AI training. Block `CCBot` and `Google-Extended` only when explicitly required. Do NOT use deprecated tokens `anthropic-ai` or `Claude-Web` in new rules.
- **llms.txt is NOT a proven citation lever** — report presence but assign zero citation-ranking weight. Do not oversell it.
- **SSR/prerender all critical content** — CSR-only pages are invisible to most AI crawlers. Next.js and similar frameworks must SSR or SSG SEO-critical pages.
- Produce **valid JSON-LD** (`https://schema.org` @context, absolute URLs, ISO 8601 dates, no placeholders) for every page type audited.
- Surface **E-E-A-T signals**: visible author byline + credentials, publication + last-updated dates, primary-source citations.
- **INP replaces FID** as of March 12 2024. Never reference FID in output.
- **FAQPage** schema: Google retired FAQ rich results (May 7 2026). Flag existing markup as Info (still aids AI entity resolution), do not add new FAQPage unless GEO is the explicit goal.
- **HowTo** rich results removed September 2023 — never recommend.
- Never mention DataForSEO, Ahrefs API, Firecrawl, Banana, or any paid-API dependency as required. Reference them only as optional if already available.

## Decision Gates

| Scenario | Action |
|---|---|
| New page type → schema | See `references/schema-structured-data.md` |
| Product / e-commerce page | See `references/ecommerce-seo.md` |
| AI search / GEO citability | See `references/geo-aeo.md` |
| Crawl / render / robots / CWV | See `references/technical-seo.md` |
| Content quality / E-E-A-T / clusters | See `references/content-eeat.md` |
| Schema deprecation check | `seo-schema` agent rules in `references/schema-structured-data.md` |

## Execution Steps

1. **Identify scope** — technical audit, content review, schema generation, GEO scoring, e-commerce, or sitemap.
2. **Run GEO Health Score** when AI visibility is in scope (see `references/geo-aeo.md` for dimension weights).
3. **Check robots.txt** — confirm AI search crawlers are allowed; flag training crawlers separately.
4. **Validate or generate JSON-LD** — select type by page, validate checklist, output ready-to-paste code.
5. **Score E-E-A-T** — apply the Who/How/Why test; assign sub-scores for Experience, Expertise, Authoritativeness, Trust.
6. **Assess SSR vs CSR** — flag client-side-only content as an AI-accessibility risk.
7. **Prioritize findings** as Critical → High → Medium → Low.
8. **Output** a structured report with scores, evidence, and actionable recommendations.

## Output Contract

Every audit returns:
- **Overall SEO / GEO score (0-100)** with dimension breakdown
- **Schema status** — detected types, validation pass/fail, missing opportunities, generated JSON-LD
- **AI crawler access table** — allowed / blocked per bot
- **E-E-A-T summary** with specific evidence
- **Top 5 highest-impact changes** with effort estimate (Low / Medium / High)
- Platform-specific notes when GEO is in scope (Google AIO, ChatGPT, Perplexity, Bing Copilot)

## References

- `references/geo-aeo.md` — GEO Health Score, citability signals, per-platform tactics, position bias, llms.txt reality
- `references/schema-structured-data.md` — JSON-LD templates for every major page type, deprecation status
- `references/ecommerce-seo.md` — Product schema depth, category pages, faceted-nav, AI image compliance
- `references/technical-seo.md` — Crawlability, SSR vs CSR, Core Web Vitals, canonical, sitemaps
- `references/content-eeat.md` — E-E-A-T framework, topic clusters, on-page basics, search intent

---

*Distilled from community SEO/GEO skills: AgriciDaniel/claude-seo (MIT), aaron-he-zhu/seo-geo-claude-skills (Apache-2.0), 199-biotechnologies/claude-skill-seo-geo-optimizer (MIT).*
