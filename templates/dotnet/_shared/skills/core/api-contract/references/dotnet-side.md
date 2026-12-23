# .NET side: build-time document

Verified against learn.microsoft.com "Generate OpenAPI documents" (ASP.NET Core 10/11).

- .NET 10 emits OpenAPI 3.1 by default. .NET 11 emits 3.2 by default. Set the version explicitly so a framework upgrade does not change the contract.
- The template registers `AddOpenApi()` in `HostingExtensions` and maps the document only in Development. Build-time generation does not need that endpoint.

```csharp
builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
});
```

`OpenApiSpecVersion` lives in `Microsoft.OpenApi`. The `AddOpenApi` call is inside `AddApiDefaults` (`templates/dotnet/_shared/hosting`): change it there.

## Package

Add to `Directory.Packages.props` with the same version as `Microsoft.AspNetCore.OpenApi` (10.0.16 at the time of writing; 10.0.x is the line for net10.0):

```xml
<PackageVersion Include="Microsoft.Extensions.ApiDescription.Server" Version="10.0.16" />
```

In the Api `.csproj`:

```xml
<ItemGroup>
  <PackageReference Include="Microsoft.Extensions.ApiDescription.Server" PrivateAssets="all" />
</ItemGroup>
<PropertyGroup>
  <!-- Relative to the project file: the document goes to <repo>/openapi/v1.json -->
  <OpenApiDocumentsDirectory>$(MSBuildThisFileDirectory)../../openapi</OpenApiDocumentsDirectory>
  <OpenApiGenerateDocumentsOptions>--file-name v1 --document-name v1 --openapi-version OpenApi3_1</OpenApiGenerateDocumentsOptions>
</PropertyGroup>
```

Adjust the number of `../` to the project depth. With several documents and a name other than `v1`, the file is `{Project}_{Document}.json`.

## Build-time startup

The generator launches the app entry point with a mock server, so all startup code runs. Skip what needs infrastructure:

```csharp
string? entryAssembly = Assembly.GetEntryAssembly()?.GetName().Name;
if (entryAssembly != "GetDocument.Insider")
{
    builder.AddDatabase();
}
```

## Rules for a stable document

- Return `TypedResults.*` and declare `Produces`/`ProducesResponseType`, otherwise the response type is missing from the document.
- Set `WithName` (the `operationId`): the generator names SDK functions from it, so renaming it is a breaking change for the client.
- The document must be deterministic: no dates, hosts or ports inside it. The step in CI that regenerates it depends on this.
- Do not put secrets or PII in examples.

## Versioning

`AddApiVersioning` is already in the template. Each API version is one document (`v1`, `v2`); the React app generates from the version it uses.
