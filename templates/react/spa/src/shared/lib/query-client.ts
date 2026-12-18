import { QueryClient } from "@tanstack/react-query";

// One client for the whole application, so that every screen shares the same cache.
export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      // Data is fresh for 30 seconds: moving between pages does not ask the server again at once.
      staleTime: 30_000,
      retry: 1,
    },
  },
});
