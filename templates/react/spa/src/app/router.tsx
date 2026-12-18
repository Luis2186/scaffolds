import { createBrowserRouter } from "react-router";
import { RootLayout } from "./root-layout";
import { RouteError } from "./route-error";

// One entry per page. A page loads when it is first visited, so the first screen downloads only its own code.
export const routes = [
  {
    path: "/",
    Component: RootLayout,
    ErrorBoundary: RouteError,
    children: [
      {
        index: true,
        lazy: async () => ({ Component: (await import("../features/home/home-page")).HomePage }),
      },
      {
        path: "*",
        lazy: async () => ({ Component: (await import("../features/not-found/not-found-page")).NotFoundPage }),
      },
    ],
  },
];

export const router = createBrowserRouter(routes);
