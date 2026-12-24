# .NET side: build-time document

Verified against learn.microsoft.com "Generate OpenAPI documents" (ASP.NET Core 10/11).

- The .NET templates have this in `ApiDocument.cs` (`AddApiDocument`): the version, the addresses with `v1` instead of the undeclared `v{version}`, in a fixed order, and numbers as numbers (.NET describes them as "integer or string").
- .NET 10 emits OpenAPI 3.1 by default. .NET 11 emits 3.2 by default. Set the version explicitly so a framework upgrade does not change the contract.
- The template maps the document only in Development. Build-time generation does not need that endpoint.

```csharp
builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
});
```

`OpenApiSpecVersion` lives in `Microsoft.OpenApi`. The `AddOpenApi` call is in `ApiDocument.cs`: change it there.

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

The generator launches the app entry point with a mock server, so all startup code runs, in the environment of the machine: in Development that includes the migrations. Skip what needs infrastructure, or give it a value that is never used:

```csharp
string? entryAssembly = Assembly.GetEntryAssembly()?.GetName().Name;
if (entryAssembly != "GetDocument.Insider")
{
    builder.AddDatabase();
}
```

## Rules for a stable document

- Return `TypedResults.*`, so that the document takes each success from the code. A lambda that returns `IResult` hides it, and a `.Produces<T>()` written by hand can say something else without any check noticing. Declare only the errors, with `.ProducesProblem`.
- Set `WithName` (the `operationId`): the generator names SDK functions from it, so renaming it is a breaking change for the client.
- The document must be deterministic: no dates, hosts or ports inside it. The step in CI that regenerates it depends on this.
- Do not put secrets or PII in examples.

## Versioning

`AddApiVersioning` is already in the template. Each API version is one document (`v1`, `v2`); the React app generates from the version it uses.
