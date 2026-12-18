# Test Documentation (`{page-name}.md`)

One file per page, beside its spec. It documents the CASES, nothing else.

```markdown
### E2E Tests: {Feature Name}

**Suite ID:** `{SUITE-ID}`
**Feature:** {Feature description}

---

## Test Case: `{TEST-ID}` - {Test case title}

**Priority:** `{critical|high|medium|low}`

**Tags:**
- type → @e2e
- feature → @{feature-name}

**Description/Objective:** {Brief description}

**Preconditions:**
- {Prerequisites for the test to run}

### Flow Steps:
1. {Step}

### Expected Result:
- {Outcome}

### Key verification points:
- {Assertion}

### Notes:
- {Additional considerations}
```

## Excluded on purpose

No instructions for running tests, no file-structure explanations, no code examples, no
troubleshooting. Those live once, elsewhere. Keep a case under 60 lines.
