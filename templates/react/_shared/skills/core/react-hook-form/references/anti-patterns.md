# React Hook Form — Anti-Patterns

## 1. Duplicating types instead of using z.infer

```tsx
// ❌ WRONG — type duplicates the schema; drift is guaranteed
const schema = z.object({ email: z.email(), name: z.string() });

interface FormValues {       // ← manual duplicate
  email: string;
  name: string;
}

// ✅ CORRECT — single source of truth
const schema = z.object({ email: z.email(), name: z.string() });
type FormValues = z.infer<typeof schema>;
```

**Why it breaks**: Schema changes don't propagate to the type. TypeScript won't catch mismatches between what the schema validates and what the form handles.

---

## 2. Validating on every keystroke (mode: 'onChange')

```tsx
// ❌ WRONG — fires validation on every character typed
useForm({ resolver: zodResolver(schema), mode: "onChange" });

// ✅ CORRECT — validate when the user leaves the field
useForm({ resolver: zodResolver(schema), mode: "onBlur" });
```

**Why it breaks**: Error messages appear before the user finishes typing, causing confusion and poor UX. It also triggers unnecessary re-renders on every keystroke.

---

## 3. Using Controller for everything

```tsx
// ❌ WRONG — Controller adds overhead; use register for native inputs
<Controller
  name="email"
  control={control}
  render={({ field }) => <input type="email" {...field} />}
/>

// ✅ CORRECT — register is enough for native inputs
<input type="email" {...register("email")} />
```

**Why it breaks**: `Controller` manages an additional React state layer. For native inputs, `register` uses uncontrolled refs — faster and less code.

---

## 4. Trusting client-side validation alone

```tsx
// ❌ WRONG — server action accepts data without re-validating
"use server";
export async function createUser(data: UserValues) {
  await db.users.create(data); // ← attacker bypasses the browser form entirely
}

// ✅ CORRECT — always re-validate on the server
"use server";
import { userSchema } from "@/lib/schemas/user";

export async function createUser(raw: unknown) {
  const result = userSchema.safeParse(raw);
  if (!result.success) return { errors: result.error.flatten().fieldErrors };
  await db.users.create(result.data);
}
```

**Why it breaks**: Forms run in the browser. Any user can call the server endpoint directly with arbitrary payloads, bypassing all client-side checks.

---

## 5. Mixing uncontrolled register with controlled state

```tsx
// ❌ WRONG — two sources of truth for the same field
const [email, setEmail] = useState("");

<input
  value={email}                           // controlled by useState
  onChange={(e) => setEmail(e.target.value)}
  {...register("email")}                  // also registered in RHF
/>

// ✅ CORRECT — pick one. For native inputs: register only.
<input {...register("email")} />

// For controlled value needs: use Controller or watch()
const emailValue = watch("email");
```

**Why it breaks**: React warns about switching between controlled/uncontrolled. More importantly, RHF's internal state and your `useState` will diverge on reset, causing stale values and broken validation.

---

## 6. Using setValue in a loop to populate an edit form

```tsx
// ❌ WRONG — triggers a render per field, misses defaultValues contract
useEffect(() => {
  setValue("name", user.name);
  setValue("email", user.email);
  setValue("role", user.role);
}, [user]);

// ✅ CORRECT — single call, syncs all fields, marks form as not-dirty
useEffect(() => {
  reset(user);
}, [user, reset]);
```

**Why it breaks**: `setValue` does not reset `isDirty` or `dirtyFields`. After the loop, the form thinks all fields are dirty, breaking change-detection UX and form reset behavior.

---

## 7. Not setting defaultValues

```tsx
// ❌ WRONG — missing defaultValues causes uncontrolled→controlled warning
useForm<FormValues>({ resolver: zodResolver(schema) });

// ✅ CORRECT — every field must have a default
useForm<FormValues>({
  resolver: zodResolver(schema),
  defaultValues: { name: "", email: "", age: 0 },
});
```

**Why it breaks**: Without defaults, inputs start as `undefined` (uncontrolled). The first `setValue` or `reset` switches them to controlled, triggering a React warning and potential subtle bugs.
