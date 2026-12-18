import { expect, it } from "vitest";
import { render, screen } from "@testing-library/react";
import { createMemoryRouter, RouterProvider } from "react-router";
import { routes } from "./router";

function renderAt(path: string) {
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />);
}

it("shows the home page at the root", async () => {
  renderAt("/");

  expect(await screen.findByRole("heading", { level: 1, name: "app-template" })).toBeInTheDocument();
});

it("shows the not found page for an unknown address", async () => {
  renderAt("/missing");

  expect(await screen.findByRole("heading", { level: 1, name: "Page not found" })).toBeInTheDocument();
});
