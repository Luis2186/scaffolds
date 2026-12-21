import { expect, it } from "vitest";
import { cn } from "./cn";

it("keeps the last of two classes that set the same property", () => {
  const classes = cn("px-2 text-ink", "px-4");

  expect(classes).toBe("text-ink px-4");
});
