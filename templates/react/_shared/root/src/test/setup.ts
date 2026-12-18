import "@testing-library/jest-dom/vitest";
import { afterEach, beforeEach, vi } from "vitest";

// A request that no test mocked fails, naming it, instead of reaching the network.
// Mock it with vi.stubGlobal("fetch", ...) in the test; unstubGlobals restores this refusal afterwards.
beforeEach(() => {
  vi.stubGlobal("fetch", (input: RequestInfo | URL) => {
    const url = typeof input === "string" ? input : input instanceof URL ? input.href : input.url;
    return Promise.reject(new Error(`Unmocked request in a test: ${url}. Mock what this code reads.`));
  });
});

afterEach(() => {
  vi.unstubAllGlobals();
});
