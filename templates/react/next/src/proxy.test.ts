import { unstable_doesMiddlewareMatch } from "next/experimental/testing/server";
import { NextRequest } from "next/server";
import { describe, expect, it } from "vitest";
import { config, contentSecurityPolicy, proxy } from "./proxy";

describe("proxy", () => {
  it("sends the same new nonce to the page and in the policy", () => {
    const request = new NextRequest("http://localhost/");
    const response = proxy(request);
    const policy = response.headers.get("Content-Security-Policy") ?? "";
    const nonce = /'nonce-([^']+)'/.exec(policy)?.[1];

    const forwarded = response.headers.get("x-middleware-request-x-nonce");

    expect(nonce).toBeTruthy();
    expect(forwarded).toBe(nonce);
  });

  it("gives each request its own nonce", () => {
    const policies = [1, 2].map(() => {
      const request = new NextRequest("http://localhost/");
      return proxy(request).headers.get("Content-Security-Policy");
    });

    expect(policies[0]).not.toBe(policies[1]);
  });
});

describe("the pages the proxy protects", () => {
  const protects = (url: string, headers?: Record<string, string>) =>
    unstable_doesMiddlewareMatch({ config, url, ...(headers && { headers }) });

  it("includes every page, even one whose address starts like the API", () => {
    const home = protects("/");
    const apiary = protects("/apiary");
    const nested = protects("/robots.txt/more");

    expect(home).toBe(true);
    expect(apiary).toBe(true);
    expect(nested).toBe(true);
  });

  it("leaves out the API, the static files and the prefetches", () => {
    const api = protects("/api");
    const health = protects("/api/health");
    const chunk = protects("/_next/static/chunk.js");
    const robots = protects("/robots.txt");
    const prefetch = protects("/", { "next-router-prefetch": "1" });

    expect(api).toBe(false);
    expect(health).toBe(false);
    expect(chunk).toBe(false);
    expect(robots).toBe(false);
    expect(prefetch).toBe(false);
  });
});

describe("contentSecurityPolicy", () => {
  it("allows eval and style elements only in development", () => {
    const production = contentSecurityPolicy("n", false);
    const development = contentSecurityPolicy("n", true);

    expect(production).not.toContain("'unsafe-eval'");
    expect(production).toContain("; style-src 'self';");
    expect(development).toContain("'unsafe-eval'");
    expect(development).toContain("; style-src 'self' 'unsafe-inline';");
  });

  it("allows inline code in production only in style attributes", () => {
    const policy = contentSecurityPolicy("n", false);

    const inline = policy.split("; ").filter((directive) => directive.includes("'unsafe-"));

    expect(inline).toEqual(["style-src-attr 'unsafe-inline'"]);
  });

  it("does not upgrade requests, so that a site reached over plain HTTP still works", () => {
    const policy = contentSecurityPolicy("n", false);

    expect(policy).not.toContain("upgrade-insecure-requests");
  });
});
