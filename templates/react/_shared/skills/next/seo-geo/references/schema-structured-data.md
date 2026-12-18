# Schema / Structured Data Reference

## Core Rules

- Always use **JSON-LD** format (Google's stated preference over Microdata / RDFa)
- `@context` must be `"https://schema.org"` (https, not http)
- All URLs must be **absolute** (not relative)
- Dates must be **ISO 8601** (`YYYY-MM-DD`)
- No placeholder text in production markup
- Validate at: https://search.google.com/test/rich-results and https://validator.schema.org

---

## Schema Type Status (as of June 2026)

### Active — Recommend Freely
Organization, LocalBusiness, SoftwareApplication, WebApplication, Product, ProductGroup, Offer, Service, Article, BlogPosting, NewsArticle, Review, AggregateRating, BreadcrumbList, WebSite, WebPage, Person, ProfilePage, ContactPage, VideoObject, ImageObject, Event, JobPosting, Course, DiscussionForumPosting

### No Rich Results — But Still Useful for AI
- **FAQPage**: Google retired FAQ rich results for ALL sites on May 7, 2026 (supersedes the August 2023 gov/health restriction). No SERP feature. The markup still aids AI Mode / AI Overviews entity resolution and LLM citation extraction — flag existing FAQPage at Info priority, not Critical. Do NOT recommend removal. For genuine user Q&A pages, use **QAPage** instead.

### Deprecated — Never Recommend
| Type | Retired | Notes |
|---|---|---|
| HowTo | September 2023 | No replacement for rich results |
| SpecialAnnouncement | July 31, 2025 | Fully deprecated |
| CourseInfo, EstimatedSalary, LearningVideo | June 2025 | Retired |
| ClaimReview | June 2025 | Retired from rich results |
| VehicleListing | June 2025 | Retired from rich results |

### JavaScript / SSR Note
Structured data injected via JavaScript (React Helmet, Next/Head, etc.) may face delayed processing by Google. For time-sensitive markup — especially Product/Offer — include JSON-LD in the **initial server-rendered HTML**.

---

## Validation Checklist (apply to every block)

- [ ] `@context` is `"https://schema.org"`
- [ ] `@type` is valid and not deprecated
- [ ] All required properties present
- [ ] Property values match expected types
- [ ] No placeholder text
- [ ] All URLs are absolute
- [ ] All dates are ISO 8601
- [ ] `price` is a number string (not `"$29.99"` — no currency symbol)
- [ ] `priceCurrency` is ISO 4217 (USD, EUR, GBP, etc.)

---

## Templates by Page Type

### Article / BlogPosting

Use on: blog posts, news articles, how-to articles, editorial content.

```json
{
  "@context": "https://schema.org",
  "@type": "Article",
  "headline": "Title of the article (under 110 chars)",
  "author": {
    "@type": "Person",
    "name": "Author Full Name",
    "url": "https://example.com/author/name",
    "sameAs": ["https://linkedin.com/in/name", "https://twitter.com/name"]
  },
  "datePublished": "2025-01-15",
  "dateModified": "2025-06-01",
  "image": "https://example.com/images/article-hero.jpg",
  "publisher": {
    "@type": "Organization",
    "name": "Publisher Name",
    "logo": {
      "@type": "ImageObject",
      "url": "https://example.com/logo.png"
    }
  },
  "description": "Brief description of the article (150-160 chars).",
  "mainEntityOfPage": {
    "@type": "WebPage",
    "@id": "https://example.com/article-slug"
  }
}
```

### FAQPage

Use on: FAQ pages, knowledge bases. **No Google rich result since May 7, 2026 — only implement if AI citability is the goal.**

```json
{
  "@context": "https://schema.org",
  "@type": "FAQPage",
  "mainEntity": [
    {
      "@type": "Question",
      "name": "What is [topic]?",
      "acceptedAnswer": {
        "@type": "Answer",
        "text": "A direct, self-contained answer of 134-167 words. Include specific facts and attribution."
      }
    }
  ]
}
```

### HowTo — DO NOT USE

Removed from Google rich results in September 2023. Do not recommend.

### BreadcrumbList

Use on: all pages except the homepage. Add alongside the primary schema type.

```json
{
  "@context": "https://schema.org",
  "@type": "BreadcrumbList",
  "itemListElement": [
    {
      "@type": "ListItem",
      "position": 1,
      "name": "Home",
      "item": "https://example.com/"
    },
    {
      "@type": "ListItem",
      "position": 2,
      "name": "Category Name",
      "item": "https://example.com/category/"
    },
    {
      "@type": "ListItem",
      "position": 3,
      "name": "Page Title",
      "item": "https://example.com/category/page-slug/"
    }
  ]
}
```

### Organization

Use on: homepage, About page. Establishes brand entity for AI disambiguation.

```json
{
  "@context": "https://schema.org",
  "@type": "Organization",
  "name": "Company Name",
  "url": "https://example.com",
  "logo": "https://example.com/logo.png",
  "contactPoint": {
    "@type": "ContactPoint",
    "telephone": "+1-555-000-0000",
    "contactType": "customer service"
  },
  "sameAs": [
    "https://www.facebook.com/company",
    "https://www.linkedin.com/company/name",
    "https://twitter.com/company",
    "https://en.wikipedia.org/wiki/Company_Name"
  ]
}
```

### Person (with credentials)

Use on: author bio pages, team pages. Critical for E-E-A-T and AI author-authority signals.

```json
{
  "@context": "https://schema.org",
  "@type": "Person",
  "name": "Full Name",
  "jobTitle": "Job Title / Specialization",
  "url": "https://example.com/team/name",
  "image": "https://example.com/team/name.jpg",
  "description": "Brief bio with credentials, experience, and areas of expertise.",
  "sameAs": [
    "https://linkedin.com/in/name",
    "https://en.wikipedia.org/wiki/Name"
  ],
  "worksFor": {
    "@type": "Organization",
    "name": "Company Name"
  },
  "alumniOf": "University / Certification Body",
  "hasCredential": {
    "@type": "EducationalOccupationalCredential",
    "name": "Certification Name"
  }
}
```

### Product (basic)

See `ecommerce-seo.md` for full Product schema with Offer, pricing, variants, shipping, and return policy.

```json
{
  "@context": "https://schema.org",
  "@type": "Product",
  "name": "Product Name",
  "image": ["https://example.com/product-hero.jpg"],
  "description": "Clear product description with key features.",
  "brand": {
    "@type": "Brand",
    "name": "Brand Name"
  },
  "offers": {
    "@type": "Offer",
    "url": "https://example.com/product-slug",
    "priceCurrency": "USD",
    "price": "49.99",
    "availability": "https://schema.org/InStock",
    "seller": {
      "@type": "Organization",
      "name": "Seller Name"
    }
  }
}
```

---

## Which Schema Type for Which Page

| Page Type | Primary Schema | Additional |
|---|---|---|
| Homepage | Organization | WebSite |
| Blog post | Article / BlogPosting | BreadcrumbList, Person |
| News article | NewsArticle | BreadcrumbList |
| Product page | Product + Offer | BreadcrumbList, AggregateRating |
| Category / collection | CollectionPage | BreadcrumbList |
| FAQ / knowledge base | FAQPage (GEO only) | — |
| Author bio | Person | ProfilePage |
| Service page | Service | Organization, BreadcrumbList |
| Local business | LocalBusiness | PostalAddress, OpeningHoursSpecification |
| How-to content | Article (not HowTo) | BreadcrumbList |
| Event | Event | — |
| Video | VideoObject | — |

---

## AI Citability Lift from Schema

Per Princeton/GA-Tech research, valid JSON-LD substantially improves LLM extraction accuracy. Priority for AI citation: Article (author + dates), FAQPage (structured Q&A blocks), Person (credentials), Organization (brand entity + sameAs), BreadcrumbList (context signal).

Always add `sameAs` arrays to Organization and Person entities — this is the primary signal AI systems use for entity disambiguation and authority attribution.
