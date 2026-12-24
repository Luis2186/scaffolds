import { defineConfig } from "orval";

// Generates the client of the API from its OpenAPI document: pnpm generate:api. Never edit what it writes.
export default defineConfig({
  api: {
    input: "./openapi/v1.json",
    output: {
      target: "src/shared/api/generated/client.ts",
      schemas: { path: "src/shared/api/generated/schemas", type: "zod" },
      client: "fetch",
      mode: "single",
      clean: true,
      urlEncodeParameters: true,
      override: {
        header: false,
        // Each answer is parsed with its schema, and a refused request throws: see src/shared/api/problem.ts.
        fetch: { runtimeValidation: true, includeHttpResponseReturnType: false, forceSuccessResponse: true },
      },
    },
  },
});
