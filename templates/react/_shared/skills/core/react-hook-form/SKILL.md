---
name: react-hook-form
description: "Trigger: form, React Hook Form, useForm, zodResolver, form validation, controlled input, field array, form state, error handling. Type-safe React forms with React Hook Form + Zod."
license: MIT
metadata:
  author: community-adapted
  version: "1.0"
---

## Activation Contract

Activate when the task involves: creating or editing a form with RHF, wiring `zodResolver`, handling field errors, building dynamic field lists, integrating with Next.js Server Actions, or diagnosing form state issues.

Do NOT activate for pure Zod schema work unrelated to forms — use `zod-4` instead.

## Hard Rules

- Derive the form type from the schema: `type FormValues = z.infer<typeof schema>`. Never write a separate interface.
- Always pass `resolver: zodResolver(schema)` to `useForm`.
- Use `register` for native HTML inputs (uncontrolled). Use `Controller` ONLY for third-party/custom controlled components.
- Default to `mode: 'onBlur'`. Never use `mode: 'onChange'` unless the UX explicitly requires per-keystroke feedback.
- Render errors from `formState.errors`, not from local state.
- Use `FormProvider` + `useFormContext` for deeply nested forms. Never prop-drill form methods.
- Use `useFieldArray` for dynamic lists. Never manage array state manually alongside RHF.
- Set `defaultValues` for every field — required for correct reset and diff detection.
- Always call `reset(data)` when populating an edit form, never `setValue` in a loop.
- Handle async submit: track loading + server error states explicitly.
- **Client validation is UX only. ALWAYS validate on the server with the same schema** (cross-ref: `dotnet-validation`, `dotnet-security`, Next.js Server Actions via `nextjs-16`).

## Decision Gates

| Scenario | Pattern |
|----------|---------|
| Native input (`<input>`, `<select>`, `<textarea>`) | `register` |
| Third-party component (Radix, MUI, custom) | `Controller` |
| Form split across multiple components | `FormProvider` + `useFormContext` |
| Dynamic add/remove rows | `useFieldArray` |
| Edit form with existing data | `useForm({ defaultValues: data })` + `reset(data)` on load |
| Submit to Next.js Server Action | Share schema client+server; use `useActionState` or `startTransition` |
| Server returns field-level errors | Map with `setError('fieldName', { message })` |

## Execution Steps

1. Define the Zod schema (follow `zod-4` for Zod 4 syntax).
2. Derive `type FormValues = z.infer<typeof schema>`.
3. Call `useForm<FormValues>({ resolver: zodResolver(schema), mode: 'onBlur', defaultValues })`.
4. Wire inputs with `register` or `Controller`.
5. Wrap `onSubmit` in `handleSubmit`; handle async errors with `setError` or local error state.
6. Render `formState.errors.field?.message` near each field.
7. For edit forms: call `reset(serverData)` after data loads.
8. Pass the same schema to the server handler and re-validate there.

## Output Contract

- Schema-first: Zod schema is the single source of truth for shape AND messages.
- No duplicated types.
- Errors surface from `formState.errors`, never from parallel state.
- Submit handler is `async`, shows loading state, maps server errors back to fields.
- Server always re-validates — client validation is never the trust boundary.

## References

- [Patterns & Examples](references/patterns.md) — basic form, Controller, useFieldArray, FormProvider, async submit, Server Action integration
- [Anti-Patterns](references/anti-patterns.md) — what to avoid and why
- Cross-ref skills: `zod-4` (schema syntax), `react-19` (component model), `nextjs-16` (Server Actions), `dotnet-validation` / `dotnet-security` (server-side trust boundary)
