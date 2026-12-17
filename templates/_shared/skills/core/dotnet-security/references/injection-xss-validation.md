# Injection, XSS, Output Encoding, Mass Assignment & File Upload

## SQL Injection Prevention

**Rule**: Never concatenate user input into SQL strings — ever.

Safe patterns:
- EF Core LINQ queries (`context.Users.Where(u => u.Id == id)`) — parameterized automatically.
- EF Core raw SQL with interpolation: `context.Database.ExecuteSqlInterpolated($"SELECT * FROM Users WHERE Id = {id}")` — safe (uses `SqlParameter` internally).
- EF Core raw SQL with explicit params: `context.Database.ExecuteSqlRaw("SELECT * FROM Users WHERE Id = @id", new SqlParameter("@id", id))`.
- Dapper: `conn.QueryAsync<User>("SELECT * FROM Users WHERE Id = @Id", new { Id = id })`.
- ADO.NET: `SqlCommand` + `SqlParameter`; call `Prepare()` before `ExecuteNonQuery`.

Unsafe:
```csharp
// NEVER do this
var sql = "SELECT * FROM Users WHERE Name = '" + userName + "'";
context.Database.ExecuteSqlRaw(sql);
```

Cross-ref: **dotnet-ef**, **dotnet-dapper**.

## OS Command Injection

- Prefer managed APIs over shell execution.
- If `Process.Start` is required, validate input with `IPAddress.TryParse`, `Enum.TryParse`, or a strict allowlist — never pass raw user strings.
- Never interpolate user input into a shell command string.

## LDAP Injection

- Use a managed LDAP SDK (e.g., `System.DirectoryServices.Protocols`) with parameterized filters.
- If building filter strings, escape `\`, `*`, `(`, `)`, `\0`, `/` per RFC 4515.

## XSS — Output Encoding

ASP.NET Core Razor automatically HTML-encodes `@variable` output. The risk points are:

| Output context | Encoder | Usage |
|---------------|---------|-------|
| HTML body/attribute | `HtmlEncoder.Default.Encode(value)` | Default in Razor `@` |
| JavaScript string | `JavaScriptEncoder.Default.Encode(value)` | Inside `<script>` tags |
| URL parameter | `UrlEncoder.Default.Encode(value)` | Query strings, hrefs |

Available via `System.Text.Encodings.Web` (no extra package on .NET 6+).

**Never**:
- `@Html.Raw(userInput)` — bypasses encoding.
- `[AllowHtml]` on model properties without a compelling, reviewed reason.
- Trust sanitized HTML from client — re-sanitize server-side with a vetted library (e.g., HtmlSanitizer) if rich HTML is required.

### Content Security Policy

Set a `Content-Security-Policy` header to constrain script/style sources. Minimum starting policy:

```
Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self'; frame-ancestors 'none'
```

Prefer nonce- or hash-based CSP over `'unsafe-inline'`. Wire via middleware → cross-ref: **vsa-api**.

## Mass Assignment / Over-Posting

Never bind a domain entity directly to a controller action parameter:

```csharp
// UNSAFE — user can POST IsAdmin=true
[HttpPost]
public IActionResult Update(User user) { ... }
```

Safe pattern — use an explicit DTO:
```csharp
public record UpdateUserRequest(string DisplayName, string Bio);

[HttpPost]
public IActionResult Update(UpdateUserRequest request)
{
    var user = await _repo.GetByIdAsync(currentUserId);
    user.DisplayName = request.DisplayName;
    user.Bio = request.Bio;
    // IsAdmin, Role, etc. are never touched
}
```

If binding an entity is unavoidable, allowlist fields:
```csharp
[Bind("DisplayName,Bio")]
public IActionResult Update(User user) { ... }
```

## File Upload Safety

- Validate MIME type server-side — do not trust `Content-Type` header alone. Use magic bytes or a library.
- Validate file extension against an explicit allowlist (e.g., `.pdf`, `.jpg`).
- Enforce maximum file size at middleware level (e.g., `app.UseRequestSizeLimit(10_000_000)`).
- Generate a server-side UUID filename — never use the client-supplied filename.
- Store uploads **outside the web root** (not `wwwroot/`) or in blob storage.
- Scan uploads with an AV/malware scanner before processing.
- Do not serve uploaded files from the same origin without `Content-Disposition: attachment` and a restrictive CSP.
