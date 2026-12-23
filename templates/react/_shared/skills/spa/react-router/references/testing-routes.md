# Testing routes

Use `createMemoryRouter(routes, { initialEntries })` with the exported `routes` array, as `src/app/router.test.tsx` does.

```tsx
function renderAt(path: string) {
  render(<RouterProvider router={createMemoryRouter(routes, { initialEntries: [path] })} />);
}
```

- Lazy pages resolve asynchronously: use `await screen.findByRole(...)`.
- Wrap in `QueryClientProvider` with a fresh `QueryClient` per test (`retry: false`) when the route reads data.
- Mock `fetch` with `vi.stubGlobal`; the setup file rejects unmocked requests.
- Guard test: start at a protected path with no session, assert the login heading and that the `next` param is set; then with a session, assert the page.
- Error test: make a loader throw, assert the `route-error` heading and that no stack is shown.
- Navigation test: `userEvent.click` a link by role/name, assert the new heading; assert focus moved to the `<h1>` if the layout manages it.
- Test components that only use `<Link>` or `useNavigate` in a small memory router, not by mocking `react-router`.
- Keep the e2e check in `e2e/pages.spec.ts` (axe included).
