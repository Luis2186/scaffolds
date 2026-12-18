import { expect, it } from "vitest";
import { cn } from "./cn";

it("keeps the last of two classes that set the same property", () => {
  expect(cn("px-2 text-ink", "px-4")).toBe("text-ink px-4");
});
