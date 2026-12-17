# .NET Security Anti-Patterns (AP-* Identifiers)

Each entry: identifier, bad pattern, why it is dangerous, and the correct fix.

---

## AP-INJ-01 — String-Concatenated SQL Query

**Bad**:
```csharp
var sql = "SELECT * FROM Orders WHERE CustomerId = '" + customerId + "'";
connection.Execute(sql);
```

**Why dangerous**: Classic SQL injection. Any unsanitized `customerId` value can terminate the query and append arbitrary SQL.

**Fix**: Use parameterized queries via EF Core, Dapper `@param`, or `SqlParameter`. Cross-ref: **dotnet-ef**, **dotnet-dapper**.

---

## AP-INJ-02 — Raw `@Html.Raw()` with User Data

**Bad**:
```cshtml
@Html.Raw(Model.UserProvidedContent)
```

**Why dangerous**: Bypasses Razor's automatic HTML encoding — any `<script>` in the content executes in the browser (Stored XSS).

**Fix**: Use plain `@Model.UserProvidedContent` (auto-encoded). If rich HTML is required, sanitize server-side with a vetted library before rendering.

---

## AP-INJ-03 — Direct Entity Binding (Mass Assignment)

**Bad**:
```csharp
[HttpPost]
public async Task<IActionResult> UpdateProfile(User user)
{
    _context.Update(user);
    await _context.SaveChangesAsync();
}
```

**Why dangerous**: Client can POST any field on `User` (e.g., `IsAdmin=true`, `Role=Admin`) and it will be persisted.

**Fix**: Accept a dedicated DTO with only the fields the user is allowed to change. Map manually to the entity.

---

## AP-SEC-01 — Secrets in `appsettings.json`

**Bad**:
```json
{
  "ConnectionStrings": {
    "Default": "Server=prod-db;Password=SuperSecret123;"
  },
  "Jwt": { "Secret": "my-very-secret-key" }
}
```

**Why dangerous**: Any developer with repo access (or anyone who steals a build artifact) has production credentials.

**Fix**: `dotnet user-secrets` in dev; Azure Key Vault / AWS Secrets Manager / environment variables in production. Cross-ref: **secrets-crypto-dataprotection.md**.

---

## AP-SEC-02 — `BinaryFormatter` Deserialization

**Bad**:
```csharp
var formatter = new BinaryFormatter();
var obj = formatter.Deserialize(stream); // stream from user upload
```

**Why dangerous**: `BinaryFormatter` deserializes arbitrary .NET types, enabling RCE via gadget chains. Removed in .NET 9; disabled by default since .NET 5.

**Fix**: Use `System.Text.Json.JsonSerializer.Deserialize<MyDto>(stream)` with a concrete target type.

---

## AP-SEC-03 — Custom Password Hashing

**Bad**:
```csharp
var hash = Convert.ToBase64String(
    SHA256.HashData(Encoding.UTF8.GetBytes(password)));
```

**Why dangerous**: SHA-256 alone (no salt, no work factor) is trivially cracked with rainbow tables or GPU attacks. MD5 is even worse.

**Fix**: Use ASP.NET Core Identity (PBKDF2 + per-user salt) or `BCrypt.Net-Next`. Cross-ref: **dotnet-auth**.

---

## AP-SEC-04 — Hand-Rolled AES-CBC Without MAC

**Bad**:
```csharp
using var aes = Aes.Create();
aes.Mode = CipherMode.CBC;
// ... encrypt and store without authentication tag
```

**Why dangerous**: AES-CBC without a MAC is vulnerable to padding oracle attacks (BEAST, POODLE variants). Attacker can decrypt ciphertext byte-by-byte.

**Fix**: Use `AesGcm` (provides confidentiality + integrity natively) or the Data Protection API.

---

## AP-SSRF-01 — Unvalidated Outbound URL from User Input

**Bad**:
```csharp
var url = Request.Query["url"];
var response = await httpClient.GetStringAsync(url);
return Ok(response);
```

**Why dangerous**: Attacker passes `http://169.254.169.254/latest/meta-data/` (AWS metadata) or `http://localhost:8080/admin` to exfiltrate internal data.

**Fix**: Validate scheme + host against an allowlist; block private IP ranges; disable redirect following. Cross-ref: **deserialization-ssrf-dependencies.md**.

---

## AP-SSRF-02 — Following Redirects on Server Requests

**Bad**:
```csharp
var handler = new HttpClientHandler(); // AllowAutoRedirect = true by default
var client = new HttpClient(handler);
await client.GetAsync(validatedUrl); // redirect could bypass allowlist
```

**Why dangerous**: The initial URL passes allowlist validation but a 302 redirect points to an internal service.

**Fix**: `AllowAutoRedirect = false`; validate the final URL after any redirect chain manually if redirects are required.

---

## AP-CSRF-01 — Missing Antiforgery on State-Changing Endpoints

**Bad**:
```csharp
[HttpPost]
public IActionResult DeleteAccount(int id)  // No [ValidateAntiForgeryToken]
{ ... }
```

**Why dangerous**: A malicious site can trigger this endpoint from the victim's browser (CSRF) if the user is authenticated via cookie.

**Fix**: Apply `AutoValidateAntiforgeryTokenAttribute` globally. Cross-ref: **transport-headers-csrf.md**.

---

## AP-CSRF-02 — `AllowAnyOrigin` with Credentials

**Bad**:
```csharp
policy.AllowAnyOrigin().AllowCredentials(); // throws in .NET 6+, was silently insecure before
```

**Why dangerous**: Allows any site to make credentialed cross-origin requests on behalf of the user. .NET 6+ throws at startup; older versions were silently vulnerable.

**Fix**: Use `WithOrigins("https://trusted.example.com").AllowCredentials()`.

---

## AP-LEAK-01 — Stack Trace Exposed in Error Response

**Bad**:
```csharp
app.UseExceptionHandler(err => err.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()!.Error;
    await ctx.Response.WriteAsJsonAsync(new { error = ex.ToString() }); // full stack trace
}));
```

**Why dangerous**: Stack traces reveal internal paths, class names, framework versions, and logic — attackers use them to craft targeted exploits.

**Fix**: Return Problem Details with a generic message and a correlation ID. Log the full trace server-side. Cross-ref: **vsa-api**, **dotnet-logging**.

---

## AP-LEAK-02 — Verbose Account Enumeration Error

**Bad**:
```csharp
if (user == null) return Unauthorized("User not found");
if (!passwordValid) return Unauthorized("Wrong password");
```

**Why dangerous**: Lets attackers enumerate valid usernames by observing different error messages.

**Fix**: Return a single generic message: `"The username or password is incorrect."` regardless of which check failed. Use constant-time comparison for passwords.

---

## AP-DEP-01 — Unscanned Vulnerable Packages in Production

**Bad**: No `dotnet list package --vulnerable` in CI; no NuGet audit; no Dependabot.

**Why dangerous**: Known CVEs in transitive dependencies go undetected until actively exploited.

**Fix**: Add `<NuGetAudit>true</NuGetAudit>` to `Directory.Build.props`; run `dotnet list package --vulnerable --include-transitive` as a CI build gate; configure Dependabot. Cross-ref: **deserialization-ssrf-dependencies.md**.

---

## AP-PRIV-01 — DB Connection with `sa` / DBO Permissions

**Bad**: Application connection string uses `sa` or a DB owner account.

**Why dangerous**: SQL injection or app-layer bug can drop tables, read all data, or execute OS commands via `xp_cmdshell`.

**Fix**: Create a dedicated DB user with only `SELECT`/`INSERT`/`UPDATE`/`DELETE` on the tables the app actually needs. Revoke `CREATE`, `DROP`, `EXECUTE` for stored procs not used.
