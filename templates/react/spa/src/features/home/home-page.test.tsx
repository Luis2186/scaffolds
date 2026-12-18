import { expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { HomePage } from "./home-page";

it("names the application in its heading", () => {
  render(<HomePage />);

  expect(screen.getByRole("heading", { level: 1, name: "app-template" })).toBeInTheDocument();
});
