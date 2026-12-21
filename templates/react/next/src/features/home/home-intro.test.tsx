import { render, screen } from "@testing-library/react";
import { expect, it } from "vitest";
import { HomeIntro } from "./home-intro";

it("names the site in its heading", () => {
  render(<HomeIntro />);

  const heading = screen.getByRole("heading", { level: 1, name: "app-template" });

  expect(heading).toBeInTheDocument();
});
