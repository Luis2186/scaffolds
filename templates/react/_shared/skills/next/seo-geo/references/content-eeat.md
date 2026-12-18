# Content Quality, E-E-A-T, and Topic Clusters Reference

## The "Who / How / Why" Test (Google's canonical heuristic)

Apply this first on every page audit before detailed scoring:

| Question | What to Look For | Red Flags |
|---|---|---|
| **Who** created it? | Visible byline, author bio, professional credentials | Anonymous authorship; "Staff Writer"; no bio page |
| **How** was it created? | Process disclosure, original research, first-hand experience, human oversight of AI content | Generic phrasing; no unique insight; no author involvement |
| **Why** does it exist? | Genuine intent to help the reader | Thin content written for traffic; keyword targeting without expertise; mass AI generation |

When all three answers are weak, the page is at risk under Google's core ranking helpfulness signals. The Helpful Content System was merged into the core ranking algorithm during the **March 2024 core update** — it no longer operates as a standalone classifier. Enforcement is continuous with every core update.

---

## E-E-A-T Framework (September 2025 Quality Rater Guidelines)

### Experience (20% of E-E-A-T signal weight)
First-hand signals that the author has direct experience with the topic:
- Original research, case studies, before/after results
- Personal anecdotes, documented process, proprietary data
- Photos and videos from direct experience
- Unique dataset or findings not available elsewhere

### Expertise (25%)
Demonstrable knowledge and professional depth:
- Author credentials, certifications, and formal education
- Professional background directly relevant to the topic
- Technical depth appropriate for the intended audience
- Accurate, well-sourced claims with named references

### Authoritativeness (25%)
External recognition and industry standing:
- Backlinks and citations from authoritative sources
- Brand mentions in industry publications
- Expert quotes with named sources and affiliations
- Author published in recognized outlets
- Entity presence in Wikipedia, Wikidata

### Trustworthiness (30% — the highest-weighted factor)
Signals of transparency and honesty:
- Visible contact information and physical address
- Privacy policy and terms of service
- Customer testimonials and third-party reviews
- Clear publication date and last-updated date
- Transparent corrections and updates
- Secure site (HTTPS enforced)
- For YMYL topics: medical, financial, or legal professional review

---

## CORE-EEAT Checklist (spirit of the 80-item community framework)

**Content fundamentals:**
- [ ] Headline is specific, not generic (includes data point or clear promise)
- [ ] Primary keyword in title, H1, and first 100 words
- [ ] Introduction answers the user's core question within the first 150 words
- [ ] Conclusion summarizes key takeaways (not just "contact us")
- [ ] Word count meets page type floor (see table below) without padding

**Expertise signals:**
- [ ] Author name is visible and links to a bio page
- [ ] Bio page lists credentials, certifications, and relevant experience
- [ ] Bio page includes `Person` JSON-LD schema
- [ ] Claims are attributed to named sources (not "studies show")
- [ ] Technical terminology is accurate and consistent

**Authority signals:**
- [ ] Original data, research, or a unique perspective is present
- [ ] External sources are cited (links open to authoritative, live pages)
- [ ] Author has bylines on other recognized sites (linkable)
- [ ] Brand / topic entity has a Wikipedia or Wikidata entry

**Trust signals:**
- [ ] Publication date is visible (not hidden in footer metadata)
- [ ] Last-updated date shown if content has been revised
- [ ] Contact information is accessible within 1 click of every page
- [ ] AI-assisted content is disclosed where readers would reasonably expect it

**AI citation readiness:**
- [ ] Direct answer to the main question appears in first 40-60 words
- [ ] At least one self-contained 134-167 word answer block exists
- [ ] Question-based H2/H3 headings used throughout
- [ ] Specific statistics with named source and year
- [ ] `Article` JSON-LD with `author`, `datePublished`, `dateModified`

---

## Content Minimums by Page Type

These are topical coverage **floors**, not targets. Google has confirmed word count is NOT a direct ranking factor. Comprehensive coverage of the topic outweighs raw word count.

| Page Type | Minimum Words | Goal |
|---|---|---|
| Homepage | 500 | Brand clarity + primary intent |
| Service page | 800 | Problem, solution, proof, CTA |
| Blog post / article | 1,500 | Full topical coverage |
| Product page | 300+ (400+ complex products) | Unique specs + UGC reviews |
| Location page | 500-600 | Genuine local differentiation |
| Category page | 200+ above the grid | Intro copy + navigation signals |

**Readability target:** Flesch Reading Ease 60-70 for general audience; match target audience sophistication. Readability is a proxy for accessibility, not a direct ranking factor (John Mueller confirmed this; Yoast deprioritized Flesch in v19.3).

---

## AI Content Guidelines (September 2025 QRG)

AI-generated content is acceptable when it demonstrates genuine E-E-A-T.

**Acceptable AI content:**
- Demonstrates original insight and unique perspective
- Has human review and editorial oversight
- Contains accurate, verifiable claims
- Includes first-hand experience or proprietary data

**Low-quality AI content markers (flag these):**
- Generic phrasing without specificity
- No unique insight beyond what any LLM would generate
- Repetitive structure across multiple pages
- No author attribution
- Factual inaccuracies or hallucinated statistics
- "People also ask" style content with shallow answers

---

## On-Page Basics

### Title Tag
- 50-60 characters (avoids truncation)
- Primary keyword near the front
- Brand name at the end (not the beginning for non-homepage pages)
- No keyword stuffing

### Meta Description
- 150-155 characters
- Contains primary keyword + clear value proposition
- Call to action where appropriate
- Unique per page (no duplicate meta descriptions)

### Heading Hierarchy
- Single `H1` per page, matches primary topic / intent
- `H2` for major sections; `H3` for subsections
- Question-based headings where content answers a specific query
- No skipped heading levels (H1 → H3 without H2)

### Internal Linking
- 3-5 relevant internal links per 1,000 words
- Descriptive anchor text (not "click here" or "read more")
- Link to related content, supporting articles, and pillar pages
- No orphan pages (every page reachable within 3 clicks of homepage)

### External Linking
- Link to primary sources (studies, official docs, government data)
- Open external links in new tab
- Avoid excessive outbound links (dilutes topic focus)

---

## Topic Clusters / Semantic Architecture

### Hub-and-Spoke Model

**Pillar page**: broadest keyword; comprehensive coverage of the main topic (2,500-4,000 words).
**Cluster pages / spokes**: specific subtopics; 1,200-1,800 words; each links back to the pillar.

**SERP overlap thresholds for clustering decisions:**
- 7-10 shared top-10 URLs between two keywords → same post
- 4-6 shared → same cluster
- 2-3 shared → interlink (separate posts, cross-linked)
- 0-1 shared → separate clusters

**Internal link requirements:**
- Every spoke links to the pillar (mandatory)
- Pillar links to every spoke (mandatory)
- Spoke-to-spoke links within the same cluster (recommended)
- No orphan pages in the cluster

### Search Intent Classification

| Intent | Signal | Content Type |
|---|---|---|
| Informational | "how", "what", "why", "guide" | Article, explainer, FAQ |
| Commercial | "best", "review", "compare", "vs" | Comparison page, review |
| Transactional | "buy", "price", "discount", "cheap" | Product page, landing page |
| Navigational | Brand name + site name | Brand page (low competition value) |

Never target navigational keywords with new content — they serve existing brand traffic only.

---

## Content Freshness Signals

- Publication date visible on-page (not buried in `<meta>` only)
- Last-updated date shown when content has been substantively revised
- Flag content older than 12 months on fast-changing topics for refresh review
- Content freshness is especially critical for AI citation: pages stale 6+ months lose AI citation eligibility on time-sensitive topics (SE Ranking, 1.3M-citation study)
- A structured content refresh calendar is a high-leverage investment for GEO
