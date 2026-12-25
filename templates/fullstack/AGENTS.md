# App.Template

One application in two parts: an API in .NET and a frontend in React. They live, are versioned and are deployed together.

```text
backend/     The API. Its structure and rules: backend/AGENTS.md and backend/docs/conventions.md
frontend/    The React application. Its structure and rules: frontend/AGENTS.md and frontend/docs/conventions.md
openapi/     The document of the API, which building it writes. The client of the frontend is generated from it
docs/        Decisions about the whole application
scripts/     Develop, check and test both parts together
```

**Before changing a part, read its `AGENTS.md` and its `docs/conventions.md`.** Run the commands of a part in its folder.

## How they work together

- The browser sees one origin. In development Vite sends `/api` to the .NET API (`frontend/vite.config.ts`). Once published, the API serves the pages from its `wwwroot` (`FrontendExtensions` in the API). So there is no CORS, and a session can be a cookie that JavaScript cannot read.
- `dotnet publish` of the API builds the frontend and includes it: the result is one application.
- The API and the frontend are deployed together, so an endpoint can change without a new version. The types find the uses of a name or a field that changed. They do not find a new validation rule or another status, so test those in both parts. When something else calls the API, follow the breaking-change check of the `api-contract` skill.
- Everything under `/api` belongs to the API. A route of the frontend never starts with `/api`.
- The security headers of the pages, with the Content-Security-Policy, are in `FrontendExtensions`. There is no nginx: where a skill mentions `nginx/headers.conf`, change that class.

## Change something in both parts

1. Change the API first, with its tests. Give each endpoint a `WithName`, which names its function in the client, and return `TypedResults`, from which the document takes the answer.
2. Run `bash scripts/generate-api.sh`. If the frontend used what changed, `pnpm --dir frontend typecheck` now says where.
3. Use the function of `frontend/src/shared/api/generated` in the feature of the frontend, with its tests.
4. Commit `openapi/` and the client with the change. CI fails when they are not the ones of the API.
5. If the person sees a new flow, add it to `frontend/e2e`, which tests the published application with its database.

## Check it

| What | Command |
|---|---|
| The API | `bash backend/scripts/run-tests.sh` |
| The frontend | `bash scripts/check-frontend.sh` |
| The client of the API is up to date | `bash scripts/generate-api.sh --check` |
| Both together, in a browser | `bash scripts/e2e.sh` |
