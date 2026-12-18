import { unstable_doesMiddlewareMatch } from "next/experimental/testing/server";
import { NextRequest } from "next/server";
import { describe, expect, it } from "vitest";
import { config, contentSecurityPolicy, proxy } from "./proxy";

describe("proxy", () => {
  it("sends the same new nonce to the page and in the policy", () => {
    const response = proxy(new NextRequest("http://localhost/"));
    const policy = response.headers.get("Content-Security-Policy") ?? "";
    const nonce = /'nonce-([^']+)'/.exec(policy)?.[1];

    expect(nonce).toBeTruthy();
    expect(response.headers.get("x-middleware-request-x-nonce")).toBe(nonce);
  });

  it("gives each request its own nonce", () => {
    const policies = [1, 2].map(() => proxy(new NextRequest("http://localhost/")).headers.get("Content-Security-Policy"));

    expect(policies[0]).not.toBe(policies[1]);
  });
});

describe("the pages the proxy protects", () => {
  const protects = (url: string, headers?: Record<string, string>) =>
    unstable_doesMiddlewareMatch({ config, url, ...(headers && { headers }) });

  it("includes every page, even one whose address starts like the API", () => {
    expect(protects("/")).toBe(true);
    expect(protects("/apiary")).toBe(true);
    expect(protects("/robots.txt/more")).toBe(true);
  });

  it("leaves out the API, the static files and the prefetches", () => {
    expect(protects("/api")).toBe(false);
    expect(protects("/api/health")).toBe(false);
    expect(protects("/_next/static/chunk.js")).toBe(false);
    expect(protects("/robots.txt")).toBe(false);
    expect(protects("/", { "next-router-prefetch": "1" })).toBe(false);
  });
});

describe("contentSecurityPolicy", () => {
  it("allows eval and inline styles only in development", () => {
    expect(contentSecurityPolicy("n", false)).not.toMatch(/unsafe-/);
    expect(contentSecurityPolicy("n", true)).toMatch(/'unsafe-eval'/);
  });

  it("does not upgrade requests, so that a site reached over plain HTTP still works", () => {
    expect(contentSecurityPolicy("n", false)).not.toContain("upgrade-insecure-requests");
  });
});
