# E-commerce SEO Reference

## Product Page SEO Checklist

### Title Tag
- Contains primary product keyword
- Includes brand name
- Under 60 characters (avoids SERP truncation)
- Recommended format: `[Product Name] — [Key Feature] | [Brand]`

### Meta Description
- Contains product keyword + key benefit
- Call-to-action present (Shop, Buy, Free shipping, etc.)
- Under 155 characters

### Headings
- Single H1 matching the primary product name
- H2s for: Features, Specifications, Reviews, Related Products
- No duplicate H1s across product variants

### Product Images
- Alt text: product name + distinguishing feature
- Descriptive file names (not `IMG_001.jpg`)
- WebP format with JPEG fallback
- At least 3 images per product (hero, detail, lifestyle)
- Dimensions ≥ 800px (required for Google Shopping eligibility)
- Lazy loading on below-fold images only

### Content
- Unique product description (not manufacturer copy-paste)
- Product description body ≥ 200 words
- Specifications in a table (not just prose)
- User reviews on-page (UGC trust signals)

### Internal Linking
- Breadcrumb navigation: Home > Category > Subcategory > Product
- Related products / cross-sell / upsell section
- Link back to category page with keyword-rich anchor text
- Reviews link to full review page if separate

---

## Product Schema — Full Depth

### Required Fields (Google Merchant)

```json
{
  "@context": "https://schema.org",
  "@type": "Product",
  "name": "Product Name",
  "image": ["https://example.com/product-hero.jpg"],
  "description": "Unique product description with key features.",
  "brand": { "@type": "Brand", "name": "Brand Name" },
  "offers": {
    "@type": "Offer",
    "url": "https://example.com/product-slug",
    "priceCurrency": "USD",
    "price": "49.99",
    "availability": "https://schema.org/InStock",
    "seller": { "@type": "Organization", "name": "Store Name" }
  }
}
```

### Recommended Fields (unlock rich results + higher AI extraction)

```json
{
  "@context": "https://schema.org",
  "@type": "Product",
  "name": "Product Name",
  "sku": "SKU-12345",
  "gtin13": "0012345678905",
  "mpn": "MANUFACTURER-PN",
  "image": [
    "https://example.com/product-hero.jpg",
    "https://example.com/product-detail.jpg"
  ],
  "description": "Unique product description.",
  "brand": { "@type": "Brand", "name": "Brand Name" },
  "color": "Midnight Black",
  "material": "Aluminum",
  "aggregateRating": {
    "@type": "AggregateRating",
    "ratingValue": "4.7",
    "reviewCount": "312"
  },
  "review": [
    {
      "@type": "Review",
      "author": { "@type": "Person", "name": "Reviewer Name" },
      "datePublished": "2025-03-10",
      "reviewRating": {
        "@type": "Rating",
        "ratingValue": "5"
      },
      "reviewBody": "Genuine review text from a real customer."
    }
  ],
  "offers": {
    "@type": "Offer",
    "url": "https://example.com/product-slug",
    "priceCurrency": "USD",
    "price": "49.99",
    "priceValidUntil": "2026-12-31",
    "availability": "https://schema.org/InStock",
    "itemCondition": "https://schema.org/NewCondition",
    "seller": { "@type": "Organization", "name": "Store Name" },
    "shippingDetails": {
      "@type": "OfferShippingDetails",
      "shippingRate": {
        "@type": "MonetaryAmount",
        "value": "0",
        "currency": "USD"
      },
      "deliveryTime": {
        "@type": "ShippingDeliveryTime",
        "handlingTime": {
          "@type": "QuantitativeValue",
          "minValue": 0,
          "maxValue": 1,
          "unitCode": "DAY"
        },
        "transitTime": {
          "@type": "QuantitativeValue",
          "minValue": 2,
          "maxValue": 5,
          "unitCode": "DAY"
        }
      }
    },
    "hasMerchantReturnPolicy": {
      "@type": "MerchantReturnPolicy",
      "applicableCountry": "US",
      "returnPolicyCategory": "https://schema.org/MerchantReturnFiniteReturnWindow",
      "merchantReturnDays": 30,
      "returnMethod": "https://schema.org/ReturnByMail",
      "returnFees": "https://schema.org/FreeReturn"
    }
  }
}
```

### Schema Completeness Scores

| Fields Present | Score |
|---|---|
| Required fields only | 50/100 |
| + aggregateRating | 65/100 |
| + sku / gtin / mpn | 75/100 |
| + shippingDetails | 85/100 |
| + hasMerchantReturnPolicy | 90/100 |
| + reviews (3+) | 100/100 |

### Validation Rules

- `price` must be a number string — `"49.99"` not `"$49.99"` (no currency symbol)
- `availability` must use the full Schema.org enum URL
- `image` should be an array with ≥ 1 high-resolution absolute URL
- `priceCurrency` must be ISO 4217
- `brand.name` must not be empty or "N/A"
- `priceValidUntil` must be ISO 8601
- `aggregateRating` requires both `ratingValue` AND `reviewCount`

---

## ProductGroup — Variant Handling

Use `ProductGroup` when one product has multiple variants (color, size, material):

```json
{
  "@context": "https://schema.org",
  "@type": "ProductGroup",
  "name": "Product Family Name",
  "description": "Family description.",
  "url": "https://example.com/product-family",
  "brand": { "@type": "Brand", "name": "Brand Name" },
  "variesBy": ["https://schema.org/color", "https://schema.org/size"],
  "hasVariant": [
    {
      "@type": "Product",
      "name": "Product Name — Red / Small",
      "sku": "SKU-RED-S",
      "color": "Red",
      "size": "Small",
      "offers": {
        "@type": "Offer",
        "price": "49.99",
        "priceCurrency": "USD",
        "availability": "https://schema.org/InStock"
      }
    }
  ]
}
```

---

## Category / Collection Pages

Category pages are not Product pages — use `CollectionPage`:

```json
{
  "@context": "https://schema.org",
  "@type": "CollectionPage",
  "name": "Category Name",
  "description": "What this category covers.",
  "url": "https://example.com/category/",
  "breadcrumb": { "...BreadcrumbList..." }
}
```

**Content requirements for category pages:**
- Unique introductory copy above the product grid (200+ words)
- Keyword-optimized H1 matching the category intent
- Internal links to top subcategories and pillar content
- Pagination handled correctly (canonical to page 1 or indexed separately per strategy)

---

## Faceted Navigation — Canonical Handling

Faceted navigation (filter URLs like `/products?color=red&size=small`) creates duplicate/near-duplicate content at scale:

| Scenario | Recommended Approach |
|---|---|
| Filters create indexable value (e.g., brand, material) | Canonical to filtered URL; include in sitemap |
| Filters are purely UI (sort order, color swatch) | Canonical to base category URL; noindex or `?` parameter in Search Console |
| Pagination | Canonical each page to itself; include all in sitemap |

**Never** use `rel=nofollow` on internal filter links — this wastes crawl budget without blocking indexation.

---

## AI-Generated Product Images

If product images are AI-generated, mark them with the IPTC Digital Source Type metadata:

```
IPTC DigitalSourceType: TrainedAlgorithmicMedia
```

Google Merchant Center requires disclosure of AI-generated imagery. Missing this label may cause Merchant Center feed disapproval.

---

## E-commerce Page Scoring Weights

| Category | Weight |
|---|---|
| Schema completeness | 25% |
| Title & meta description | 15% |
| Image optimization | 20% |
| Content quality & uniqueness | 20% |
| Internal linking | 10% |
| Technical (Core Web Vitals, mobile, canonical) | 10% |

---

## Common E-commerce Technical Pitfalls

- **CSR-only product schema**: Many Shopify/Magento/Next.js stores inject JSON-LD client-side. AI crawlers and Googlebot may not process it. Always verify schema exists in the initial HTML response.
- **Duplicate product pages**: Variants without proper canonicals or `ProductGroup` create index bloat.
- **Thin category pages**: Grid + nav with no unique copy. Add 200+ words of introductory content.
- **Hero image LCP**: Product images above the fold drive LCP. Pre-size, use WebP, add `loading="eager"` and `fetchpriority="high"` on the hero image.
- **Missing aggregateRating**: Single biggest schema upgrade for rich result eligibility — even 1 structured review unlocks star display.
