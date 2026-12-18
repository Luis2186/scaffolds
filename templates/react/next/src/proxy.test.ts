import { NextRequest } from "next/server";
import { describe, expect, it } from "vitest";
import { contentSecurityPolicy, proxy } from "./proxy";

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

describe("contentSecurityPolicy", () => {
  it("allows eval and inline styles only in development", () => {
    expect(contentSecurityPolicy("n", false)).not.toMatch(/unsafe-/);
    expect(contentSecurityPolicy("n", true)).toMatch(/'unsafe-eval'/);
  });
});
