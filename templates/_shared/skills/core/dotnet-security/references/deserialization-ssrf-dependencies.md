# Safe Deserialization, SSRF Prevention & Dependency Scanning

## Safe Deserialization

### BinaryFormatter — Effectively Removed in .NET 9

In .NET 9, `BinaryFormatter`'s implementation always throws `PlatformNotSupportedException`; the APIs remain in the BCL as obsolete stubs. It is effectively removed — never use it. Any project migrating from older .NET Framework must replace it before targeting .NET 9+.

Background: `BinaryFormatter` was disabled by default in .NET 5, obsoleted with a security warning in .NET 6, and the runtime no longer executes its code in .NET 9. Use `System.Text.Json` as the replacement for JSON scenarios.

**Do not use**:
- `BinaryFormatter`
- `NetDataContractSerializer`
- `SoapFormatter`
- `LosFormatter`

These accept arbitrary type graphs from untrusted input, enabling Remote Code Execution (RCE).

### Safe Serializers

| Format | Safe choice | Notes |
|--------|------------|-------|
| JSON | `System.Text.Json` | Default in .NET 6+; use typed deserialization |
| JSON (advanced) | `Newtonsoft.Json` with `TypeNameHandling.None` | Never `TypeNameHandling.All` |
| XML | `XmlSerializer`, `DataContractSerializer` | Avoid `NetDataContractSerializer` |
| Binary | `BinaryReader` / `BinaryWriter` with explicit schema | Manually read fields by type |

### Rules

- **Never deserialize untrusted input into `object` or `dynamic`** — always deserialize into a known, constrained type.
- Validate the deserialized object against business rules before processing.
- Run deserialization code with minimum required permissions.
- Set size limits on input before deserialization (`MaxJsonTokenSize`, `MaxDepth`, `MaxArrayLength`).

```csharp
var options = new JsonSerializerOptions
{
    MaxDepth = 10,
    // Do not enable: AllowTrailingCommas, ReadCommentHandling beyond permissive settings
};
var result = JsonSerializer.Deserialize<MyDto>(json, options)
    ?? throw new InvalidOperationException("Null payload");
```

- For Newtonsoft.Json, set globally: `JsonConvert.DefaultSettings = () => new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None }`.

## SSRF Prevention

SSRF (Server-Side Request Forgery) lets an attacker make the server fetch internal resources (AWS metadata, localhost admin endpoints, cloud provider APIs).

### Input Validation

```csharp
// Validate URL scheme and host
bool IsAllowedUrl(string rawUrl, IReadOnlySet<string> allowedHosts)
{
    if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri))
        return false;
    if (uri.Scheme is not ("https"))          // allow https only
        return false;
    if (!allowedHosts.Contains(uri.Host))     // allowlist check
        return false;
    return true;
}
```

Block private/loopback addresses:
```csharp
if (IPAddress.TryParse(uri.Host, out var ip))
{
    // Reject loopback, link-local, private ranges
    // Note: IPAddress has no IsPrivate() method in any .NET version — check manually.
    if (IPAddress.IsLoopback(ip) || IsPrivateAddress(ip))
        return false;
}

/// <summary>
/// Returns true for IPv4 private ranges (RFC 1918) and link-local, plus IPv6 ULA/link-local.
/// IPAddress has no built-in IsPrivate() — this helper must be implemented manually.
/// </summary>
private static bool IsPrivateAddress(IPAddress ip)
{
    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
    {
        // IPv6 link-local (fe80::/10) and ULA (fc00::/7)
        var bytes = ip.GetAddressBytes();
        return (bytes[0] == 0xfe && (bytes[1] & 0xc0) == 0x80) // fe80::/10
            || (bytes[0] & 0xfe) == 0xfc;                       // fc00::/7
    }

    // IPv4: map to 4 bytes regardless of ::ffff:x.x.x.x representation
    var addr = ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
    var b = addr.GetAddressBytes();
    return b[0] == 10                                          // 10.0.0.0/8
        || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)         // 172.16.0.0/12
        || (b[0] == 192 && b[1] == 168)                       // 192.168.0.0/16
        || (b[0] == 169 && b[1] == 254);                      // 169.254.0.0/16 link-local
}
```

> **Warning — DNS rebinding / TOCTOU:** validating `uri.Host` and its resolved IP at request-validation time does not prevent a hostname from resolving to a different IP at fetch time (DNS rebinding). For high-security contexts, resolve the host once, validate the resolved IP, and connect directly to that pinned IP rather than re-resolving. See [OWASP SSRF Prevention Cheat Sheet](https://cheatsheetseries.owasp.org/cheatsheets/Server_Side_Request_Forgery_Prevention_Cheat_Sheet.html).

#### Pinned-IP connection via `SocketsHttpHandler.ConnectCallback` (.NET 5+)

`HttpClient` normally re-resolves DNS on every request. `SocketsHttpHandler.ConnectCallback` lets you resolve and validate the IP once per connection, then connect to the pinned address directly — eliminating the TOCTOU window:

```csharp
var handler = new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    ConnectCallback = async (context, cancellationToken) =>
    {
        // Resolve the target host to an IP address.
        var addresses = await Dns.GetHostAddressesAsync(
            context.DnsEndPoint.Host, cancellationToken);

        // Pick the first address and validate it is not private/loopback.
        var ip = addresses.FirstOrDefault()
            ?? throw new InvalidOperationException(
                $"DNS resolution returned no addresses for {context.DnsEndPoint.Host}");

        if (IPAddress.IsLoopback(ip) || IsPrivateAddress(ip))
            throw new InvalidOperationException(
                $"Resolved IP {ip} is a private/loopback address — request blocked.");

        // Connect directly to the resolved (and validated) IP — no second DNS lookup.
        var socket = new System.Net.Sockets.Socket(
            ip.AddressFamily,
            System.Net.Sockets.SocketType.Stream,
            System.Net.Sockets.ProtocolType.Tcp);
        await socket.ConnectAsync(new IPEndPoint(ip, context.DnsEndPoint.Port), cancellationToken);
        return new System.Net.Sockets.NetworkStream(socket, ownsSocket: true);
    }
};

// Use handler in a typed HttpClient registered via DI:
// builder.Services.AddHttpClient<ISsrfSafeClient, SsrfSafeClient>()
//     .ConfigurePrimaryHttpMessageHandler(() => handler);
```

> Note: `ConnectCallback` bypasses SNI hostname verification only at the TCP layer — TLS still validates the certificate against the original hostname (`context.DnsEndPoint.Host`). This is correct behaviour; do not disable SSL validation.

### HttpClient Configuration

```csharp
// Do NOT follow redirects for server-initiated requests
var handler = new HttpClientHandler { AllowAutoRedirect = false };
```

Never forward raw upstream response bodies to the client — extract only what is needed.

### Checklist

- [ ] URL scheme restricted to `https`
- [ ] Host validated against allowlist (not denylist)
- [ ] IP address resolved and checked for private ranges
- [ ] `AllowAutoRedirect = false` on `HttpClientHandler`
- [ ] Response size limited (`MaxResponseContentBufferSize`)
- [ ] Raw upstream response not forwarded to client

## Dependency Scanning & Supply Chain

### CLI Audit

```bash
# Check for known vulnerable packages
dotnet list package --vulnerable

# Include transitive dependencies
dotnet list package --vulnerable --include-transitive
```

Exit code is non-zero when vulnerabilities are found — wire into CI as a build gate.

### NuGet Audit in Project File

Add to `Directory.Build.props` or individual `.csproj`:
```xml
<PropertyGroup>
  <NuGetAudit>true</NuGetAudit>
  <NuGetAuditMode>all</NuGetAuditMode>         <!-- direct + transitive -->
  <NuGetAuditLevel>moderate</NuGetAuditLevel>  <!-- warn at moderate, error at high/critical -->
</PropertyGroup>
```

This surfaces vulnerabilities during `dotnet restore` / `dotnet build`.

### Dependabot

`.github/dependabot.yml` example:
```yaml
version: 2
updates:
  - package-ecosystem: nuget
    directory: "/"
    schedule:
      interval: weekly
    open-pull-requests-limit: 10
```

### GitHub Security Advisories

Watch (Star → Watch → Security alerts) on:
- `dotnet/runtime`
- `dotnet/aspnetcore`
- `dotnet/efcore`

### OWASP Dependency-Check (CI)

Run as part of the pipeline if NuGet audit is insufficient for compliance requirements:
```bash
dependency-check --project "MyApp" --scan ./src --format HTML --out ./reports
```

Fail the build on CVSS score >= 7 (high/critical).

### Package Source Security

- Pin package sources in `NuGet.Config`; avoid `<clear />` without re-adding trusted sources.
- Enable package signature verification:
```xml
<configuration>
  <config>
    <add key="signatureValidationMode" value="require" />
  </config>
</configuration>
```
- Prefer deterministic builds (`<Deterministic>true</Deterministic>`) for supply chain auditability.
