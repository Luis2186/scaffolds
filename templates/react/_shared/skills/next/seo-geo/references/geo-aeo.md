# GEO / AEO — AI Search Optimization Reference

## What GEO Is (and Isn't)

Google's official position: "Optimizing for generative AI search is still SEO. AEO and GEO are rebranded labels for the same work." AI Overviews, AI Mode, and traditional rankings share the same quality signals. Treat GEO findings as SEO fundamentals applied to AI-search surfaces.

---

## GEO Health Score (0-100)

Score each dimension independently, then weight:

| Dimension | Weight | What It Measures |
|---|---|---|
| Citability | 25% | Passage extractability, direct answers, stats with attribution |
| Structural Readability | 20% | Heading hierarchy, short paragraphs, Q&A format, tables/lists |
| Multi-Modal Content | 15% | Images + text, video, infographics, interactive tools |
| Authority & Brand Signals | 20% | Author credentials, dates, citations, entity presence |
| Technical Accessibility | 20% | SSR vs CSR, AI crawlers in robots.txt, page render speed |

**Thresholds:**
- 80-100: GEO-ready — high probability of AI citation
- 60-79: Solid base; target 1-2 dimension improvements
- 40-59: Foundational gaps — fix technical + citability first
- <40: Not AI-accessible; start with SSR and structure

---

## Citability Signals

### Strong (implement these first)
- **Passage length: 134-167 words** — optimal window for AI citation extraction
- **Direct answer in first 40-60 words** of each section (don't bury the answer)
- Question-based H2/H3 headings that mirror natural query patterns
- Self-contained answer blocks that can be extracted without surrounding context
- Specific statistics with named sources: "X% — [Source], [Year]"
- Definition patterns: "X is…" or "X refers to…"
- Unique data points not replicated verbatim elsewhere

### Weak (flag these)
- Vague general statements without data
- Opinions without evidence
- Buried conclusions after long preambles
- No headings to delimit extractable sections

### Position Bias Rule
~44% of AI citations come from the **first 30% of a page** (SE Ranking, 1.3M-citation study). Front-load the most citable, self-contained content above the fold. Do not save the best answer for the end of a long article.

---

## Content Freshness for AI Citation

Content under **3 months old** is ~3x more likely to be cited in AI answers. Pages left stale for **6+ months** lose citation eligibility on time-sensitive topics. A scheduled content refresh program is one of the highest-leverage GEO investments.

---

## Brand Mention Signals vs. Backlinks

Brand mentions correlate 3x more strongly with AI visibility than backlinks (Ahrefs, Dec 2025, 75,000 brands):

| Signal | Correlation with AI Citations |
|---|---|
| YouTube mentions | ~0.737 (strongest) |
| Reddit presence | High |
| Wikipedia entity entry | High |
| LinkedIn presence | Moderate |
| Domain Rating (backlinks) | ~0.266 (weak) |

**Implication:** Invest in brand presence on YouTube, Reddit, and Wikipedia alongside traditional link building.

**Cross-platform overlap:** Only **11% of domains** are cited by both ChatGPT and Google AI Overviews for the same query. Platform-specific optimization is not optional.

---

## AI Crawler robots.txt Table

| Crawler | Owner | Purpose | Recommendation |
|---|---|---|---|
| GPTBot | OpenAI | ChatGPT training/search index | **Allow** |
| OAI-SearchBot | OpenAI | OpenAI search features | **Allow** |
| ChatGPT-User | OpenAI | ChatGPT live browsing | **Allow** |
| ClaudeBot | Anthropic | Claude training data collection | Allow (block only if opting out of AI training) |
| Claude-User | Anthropic | Fetches pages when a user asks Claude a question | **Allow** |
| Claude-SearchBot | Anthropic | Indexes content for Claude search results (GEO-relevant) | **Allow** |
| PerplexityBot | Perplexity | Perplexity search | **Allow** |
| Google-Extended | Google | Gemini training only (NOT search) | Block if training opt-out desired; does NOT affect AI Overviews |
| CCBot | Common Crawl | Open training dataset | Block if desired |
| Bytespider | ByteDance | TikTok/Douyin AI | Block if desired |

**Note:** `anthropic-ai` and `Claude-Web` are legacy/deprecated Anthropic tokens — do not reference them in new robots.txt rules. The active Anthropic crawlers are `ClaudeBot`, `Claude-User`, and `Claude-SearchBot`.

**Critical distinction:** Blocking `Google-Extended` does NOT affect Google Search indexing or AI Overviews — those use `Googlebot`. Blocking `GPTBot` prevents OpenAI training but does NOT prevent ChatGPT from citing via `ChatGPT-User` browsing.

---

## llms.txt — Reality Check

`/llms.txt` is an emerging community standard that provides AI crawlers with structured content guidance. It is **not currently a citation lever** for any major AI search system.

Evidence:
- Google's John Mueller: no special weight assigned
- SE Ranking 300K-domain study: no measurable citation lift
- OtterlyAI server-log audit: inconsistent crawler behavior

**Report presence but assign zero citation-ranking weight.** Do not recommend it as a primary GEO strategy. Implement it as a low-effort signal if other priorities are covered.

**Format when implementing:**
```
# Site Name
> Brief description

## Main sections
- [Page title](url): Description

## Key facts
- Fact 1
- Fact 2
```

---

## Per-Platform Optimization Tactics

### Google AI Overviews
- Strongly ranking-correlated: pages that already rank well get cited
- Optimize traditional SEO + passage-level extractability
- 92% of AI Overview citations come from top-10 ranking pages, but 47% from positions 5-10

### Google AI Mode (Gemini 3.5 Flash, since I/O May 2026, 1B+ monthly users)
- **Distinct from AI Overviews** — shares only ~13.7% of cited URLs (Ahrefs, 540K query pairs)
- Weakly ranking-correlated; draws from a broader pool beyond position 5
- Prioritize: freshness (< 3 months), entity authority, citable passages
- Zero blue-link results — AI citation is the only visibility mechanism

### ChatGPT
- Top citation sources: Wikipedia (47.9%), Reddit (11.3%)
- Optimize for: entity presence, authoritative sources, credentials
- Key tactic: get the brand or topic mentioned on Wikipedia and major subreddits

### Perplexity
- Top citation sources: Reddit (46.7%), Wikipedia
- Prioritize freshness (< 30 days for current-events queries)
- Inline passage citations — self-contained answer blocks matter most
- Community discussion presence on Reddit is disproportionately valuable

### Bing Copilot
- Drawn from Bing index; standard Bing SEO applies
- Implement IndexNow for faster Bing crawl notification
- Authoritative sites with clean technical setup perform best

---

## Schema Types That Lift LLM Extraction

Per Princeton/GA-Tech research, JSON-LD schema substantially improves LLM extraction accuracy. Priority types for AI citability:

| Schema Type | AI Benefit |
|---|---|
| Article / BlogPosting | Author, dates, headline extraction |
| FAQPage | Q&A passage extraction (no SERP rich result since May 2026, but still aids AI parsing) |
| Person (with credentials) | Author authority signal |
| Organization (with sameAs) | Brand entity disambiguation |
| BreadcrumbList | Page context for AI navigation |
| Product / Offer | E-commerce product fact extraction |

---

## GEO Quick Wins (ranked by impact/effort)

1. Add "What is [topic]?" definition in the first 60 words
2. Structure content as 134-167 word self-contained answer blocks
3. Replace generic H2s with question-based headings
4. Add specific statistics with named sources
5. Add visible publication and last-updated dates
6. Implement `Person` schema with credentials for all authors
7. Allow AI search crawlers in robots.txt
8. Ensure critical content is server-side rendered
9. Build or update Wikipedia entry for the brand / key topics
10. Publish original research or proprietary data (unique citability)
