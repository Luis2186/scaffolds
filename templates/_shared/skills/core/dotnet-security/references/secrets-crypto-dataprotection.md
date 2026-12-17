# Secrets Management, Cryptography & Data Protection API

## Secrets Management

**Rule**: Secrets never live in source code or source-controlled config files.

| Environment | Mechanism |
|------------|-----------|
| Development | `dotnet user-secrets init` / `dotnet user-secrets set "Key" "Value"` — stored outside repo in `%APPDATA%\Microsoft\UserSecrets\` |
| CI/CD | Environment variables or secrets manager injected at pipeline level |
| Production | Azure Key Vault, AWS Secrets Manager, HashiCorp Vault via Managed Identity / Workload Identity — no static credentials |

Wire in `Program.cs`:
```csharp
// Dev only
builder.Configuration.AddUserSecrets<Program>();

// Prod: Azure Key Vault example
builder.Configuration.AddAzureKeyVault(
    new Uri(builder.Configuration["KeyVaultUri"]!),
    new DefaultAzureCredential());
```

Never commit `appsettings.Production.json` with real values. Never log connection strings or API keys — cross-ref: **dotnet-logging**.

## Data Protection API

Use `IDataProtector` for at-rest tokens, cookies, and short-lived signed values. It handles key rotation, algorithm selection, and expiry automatically.

```csharp
// Register (Program.cs)
builder.Services.AddDataProtection()
    .PersistKeysToAzureBlobStorage(...)   // or file system, Redis, etc.
    .ProtectKeysWithAzureKeyVault(...);

// Use in a service
public class TokenService(IDataProtectionProvider dp)
{
    private readonly IDataProtector _protector =
        dp.CreateProtector("MyApp.Tokens.v1");

    public string Protect(string value)   => _protector.Protect(value);
    public string Unprotect(string token) => _protector.Unprotect(token); // throws if tampered
}
```

For time-limited tokens (email confirm, password reset):
```csharp
var timed = _protector.ToTimeLimitedDataProtector();
var token = timed.Protect(payload, lifetime: TimeSpan.FromHours(1));
timed.Unprotect(token); // throws CryptographicException after 1 hour
```

**Never** hand-roll token generation with raw `Guid` or predictable values.

## Symmetric Encryption (when raw crypto is genuinely needed)

Use `AesGcm` (authenticated encryption — provides confidentiality + integrity):

```csharp
var key   = new byte[32]; RandomNumberGenerator.Fill(key);   // 256-bit key
var nonce = new byte[AesGcm.NonceByteSizes.MaxSize];
RandomNumberGenerator.Fill(nonce);                            // unique per operation
var tag   = new byte[AesGcm.TagByteSizes.MaxSize];
var cipher = new byte[plaintext.Length];

using var aes = new AesGcm(key, AesGcm.TagByteSizes.MaxSize);
aes.Encrypt(nonce, plaintext, cipher, tag);
// Store: nonce + tag + cipher (all needed for decryption)
```

Rules:
- Never reuse a nonce with the same key — rotate nonce per encryption operation.
- Prefer the Data Protection API; use raw `AesGcm` only when you control key lifecycle fully.
- Never use AES-CBC without an HMAC (unauthenticated = padding oracle risk).
- Never use DES, 3DES, or RC4.

## Password Hashing

Cross-ref: **dotnet-auth** (owns the authoritative guidance).

Summary for reference:
- ASP.NET Core Identity v3 (default on .NET 6+) uses PBKDF2-HMAC-SHA256 with **100,000 iterations** and a cryptographically random per-user salt.
- If using Identity, do not replace `IPasswordHasher<T>` without benchmarking your new work factor against this baseline.
- If you must hash passwords manually (without Identity), use at minimum PBKDF2-HMAC-SHA256 with ≥ 100,000 iterations and a unique per-user salt. Never use a low iteration count (e.g., 1,000) or a shared static salt — that reduces PBKDF2 to near-equivalent of plain SHA.
- Alternatives: `BCrypt.Net-Next` (bcrypt, work factor ≥ 12), `Sodium.Core` (Argon2id). 
- **Never**: MD5, SHA-1, SHA-256 alone (unsalted or with static salt), or any custom algorithm.

## Key Management

- Store cryptographic keys in a managed KMS (Azure Key Vault HSM, AWS KMS) — not in `appsettings.json` or environment variables.
- Rotate keys on a schedule; the Data Protection API handles key rotation ring automatically.
- For signing keys (JWT etc.), use asymmetric keys (RS256/ES256) with the private key in the KMS — cross-ref: **dotnet-auth**.
- Apply least privilege: the app needs only `encrypt/decrypt` (or `sign/verify`) — not `admin` / `key create`.

## Encryption in Transit

- TLS 1.2+ minimum; TLS 1.3 preferred.
- Cross-ref: **vsa-api** for HTTPS/HSTS middleware wiring.
- For inter-service communication: mutual TLS (mTLS) or short-lived tokens — never plain HTTP between services.
