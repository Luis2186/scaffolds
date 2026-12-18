# React Hook Form — Patterns & Examples

## 1. Basic Form (schema → type → useForm → register → errors → submit)

> **Zod 4 syntax:** The examples below use `{ error: "..." }` for validation messages — this is
> Zod 4 syntax. Zod 3 uses `{ message: "..." }` instead. Our baseline is Zod 4 (`zod-4` skill).

```tsx
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";

const loginSchema = z.object({
  email: z.email({ error: "Invalid email" }),           // Zod 4 — Zod 3: { message: "..." }
  password: z.string().min(8, { error: "Minimum 8 characters" }), // Zod 4
});

type LoginValues = z.infer<typeof loginSchema>;

export function LoginForm() {
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<LoginValues>({
    resolver: zodResolver(loginSchema),
    mode: "onBlur",
    defaultValues: { email: "", password: "" },
  });

  const onSubmit = async (data: LoginValues) => {
    await signIn(data);
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)}>
      <input type="email" {...register("email")} />
      {errors.email && <span>{errors.email.message}</span>}

      <input type="password" {...register("password")} />
      {errors.password && <span>{errors.password.message}</span>}

      <button type="submit" disabled={isSubmitting}>
        {isSubmitting ? "Signing in…" : "Sign in"}
      </button>
    </form>
  );
}
```

## 2. Controller — Third-Party / Controlled Component

Use `Controller` when the component does not accept a `ref` or uses a callback-based value API.

```tsx
import { useForm, Controller } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";
import { Select } from "@radix-ui/react-select"; // example 3rd-party

const schema = z.object({
  country: z.string().min(1, { error: "Required" }), // Zod 4 — Zod 3: { message: "Required" }
});

type Values = z.infer<typeof schema>;

export function AddressForm() {
  const { control, handleSubmit, formState: { errors } } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { country: "" },
  });

  return (
    <form onSubmit={handleSubmit(console.log)}>
      <Controller
        name="country"
        control={control}
        render={({ field }) => (
          <Select value={field.value} onValueChange={field.onChange}>
            {/* options */}
          </Select>
        )}
      />
      {errors.country && <span>{errors.country.message}</span>}
      <button type="submit">Save</button>
    </form>
  );
}
```

## 3. useFieldArray — Dynamic List

```tsx
import { useForm, useFieldArray } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";

const schema = z.object({
  items: z.array(
    z.object({ name: z.string().min(1), qty: z.number().int().positive() })
  ).min(1),
});

type Values = z.infer<typeof schema>;

export function OrderForm() {
  const { register, control, handleSubmit, formState: { errors } } =
    useForm<Values>({
      resolver: zodResolver(schema),
      defaultValues: { items: [{ name: "", qty: 1 }] },
    });

  const { fields, append, remove } = useFieldArray({ control, name: "items" });

  return (
    <form onSubmit={handleSubmit(console.log)}>
      {fields.map((field, index) => (
        <div key={field.id}>
          <input {...register(`items.${index}.name`)} placeholder="Name" />
          {errors.items?.[index]?.name && (
            <span>{errors.items[index].name.message}</span>
          )}
          <input
            type="number"
            {...register(`items.${index}.qty`, { valueAsNumber: true })}
          />
          <button type="button" onClick={() => remove(index)}>Remove</button>
        </div>
      ))}
      <button type="button" onClick={() => append({ name: "", qty: 1 })}>
        Add item
      </button>
      <button type="submit">Submit</button>
    </form>
  );
}
```

## 4. FormProvider + useFormContext — Nested Components

```tsx
// parent.tsx
import { useForm, FormProvider } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { profileSchema } from "./schema";
import type { ProfileValues } from "./schema";
import { AddressSection } from "./AddressSection";

export function ProfileForm() {
  const methods = useForm<ProfileValues>({
    resolver: zodResolver(profileSchema),
    defaultValues: { name: "", address: { street: "", city: "" } },
  });

  return (
    <FormProvider {...methods}>
      <form onSubmit={methods.handleSubmit(console.log)}>
        <input {...methods.register("name")} />
        <AddressSection />
        <button type="submit">Save</button>
      </form>
    </FormProvider>
  );
}

// AddressSection.tsx — no prop drilling
import { useFormContext } from "react-hook-form";
import type { ProfileValues } from "./schema";

export function AddressSection() {
  const { register, formState: { errors } } = useFormContext<ProfileValues>();

  return (
    <fieldset>
      <input {...register("address.street")} placeholder="Street" />
      {errors.address?.street && <span>{errors.address.street.message}</span>}
      <input {...register("address.city")} placeholder="City" />
    </fieldset>
  );
}
```

## 5. Async Submit — Loading + Server Error Mapping

```tsx
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { z } from "zod";

const schema = z.object({
  username: z.string().min(3),
  email: z.email(),
});

type Values = z.infer<typeof schema>;

export function RegisterForm() {
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<Values>({
    resolver: zodResolver(schema),
    defaultValues: { username: "", email: "" },
  });

  const onSubmit = async (data: Values) => {
    try {
      await registerUser(data);
    } catch (err) {
      if (err.code === "USERNAME_TAKEN") {
        // Map server error back to the field
        setError("username", { message: "Username already taken" });
      } else {
        setError("root", { message: "Something went wrong. Try again." });
      }
    }
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)}>
      {errors.root && <p role="alert">{errors.root.message}</p>}
      <input {...register("username")} />
      {errors.username && <span>{errors.username.message}</span>}
      <input type="email" {...register("email")} />
      {errors.email && <span>{errors.email.message}</span>}
      <button disabled={isSubmitting}>Register</button>
    </form>
  );
}
```

## 6. Next.js Server Action Integration — Shared Schema

The Zod schema lives in a shared module imported by both the client form and the server action. The server ALWAYS re-validates — never trusts client-parsed data.

```ts
// lib/schemas/contact.ts  ← shared
import { z } from "zod";

export const contactSchema = z.object({
  name: z.string().min(1),
  email: z.email(),
  message: z.string().min(10),
});

export type ContactValues = z.infer<typeof contactSchema>;
```

```ts
// app/contact/actions.ts  ← server
"use server";
import { contactSchema } from "@/lib/schemas/contact";

export async function submitContact(formData: unknown) {
  // Re-validate on the server — client output is untrusted
  const result = contactSchema.safeParse(formData);
  if (!result.success) {
    return { errors: result.error.flatten().fieldErrors };
  }
  await saveContact(result.data);
  return { success: true };
}
```

```tsx
// app/contact/ContactForm.tsx  ← client
"use client";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { contactSchema, type ContactValues } from "@/lib/schemas/contact";
import { submitContact } from "./actions";

export function ContactForm() {
  const { register, handleSubmit, setError, formState: { errors, isSubmitting } } =
    useForm<ContactValues>({
      resolver: zodResolver(contactSchema),
      mode: "onBlur",
      defaultValues: { name: "", email: "", message: "" },
    });

  const onSubmit = async (data: ContactValues) => {
    const result = await submitContact(data);
    if (result?.errors) {
      Object.entries(result.errors).forEach(([field, messages]) => {
        setError(field as keyof ContactValues, { message: messages?.[0] });
      });
    }
  };

  return (
    <form onSubmit={handleSubmit(onSubmit)}>
      <input {...register("name")} placeholder="Name" />
      {errors.name && <span>{errors.name.message}</span>}
      <input type="email" {...register("email")} placeholder="Email" />
      {errors.email && <span>{errors.email.message}</span>}
      <textarea {...register("message")} placeholder="Message" />
      {errors.message && <span>{errors.message.message}</span>}
      {errors.root && <p role="alert">{errors.root.message}</p>}
      <button disabled={isSubmitting}>Send</button>
    </form>
  );
}
```

## 7. Edit Form — Populate with Existing Data

```tsx
"use client";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { useEffect } from "react";
import { userSchema, type UserValues } from "@/lib/schemas/user";

export function EditUserForm({ userId }: { userId: string }) {
  const { register, handleSubmit, reset, formState: { errors, isSubmitting } } =
    useForm<UserValues>({
      resolver: zodResolver(userSchema),
      defaultValues: { name: "", email: "" }, // required — prevents uncontrolled warning
    });

  useEffect(() => {
    fetchUser(userId).then((data) => reset(data)); // ✅ reset, not setValue loop
  }, [userId, reset]);

  return (
    <form onSubmit={handleSubmit(console.log)}>
      <input {...register("name")} />
      {errors.name && <span>{errors.name.message}</span>}
      <input type="email" {...register("email")} />
      {errors.email && <span>{errors.email.message}</span>}
      <button disabled={isSubmitting}>Update</button>
    </form>
  );
}
```
