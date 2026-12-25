using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace App.Template.Api.Hosting;

/// <summary>The OpenAPI document. Clients are generated from it, so the same API must always write the same document.</summary>
internal static class ApiDocument
{
    /// <summary>The name of the document is the version it describes.</summary>
    private const string Version = "v1";

    public static void AddApiDocument(this IServiceCollection services) =>
        services.AddOpenApi(Version, options =>
        {
            // Explicit, so that an update of .NET does not change the contract.
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Paths = WithVersionAndInOrder(document.Paths);
                return Task.CompletedTask;
            });
            options.AddSchemaTransformer((schema, _, _) =>
            {
                DescribeNumbersAsNumbers(schema);
                return Task.CompletedTask;
            });
        });

    /// <summary>
    /// The API also reads a number written as text, so .NET describes it as "integer or string". It never answers one, and a
    /// client would have to handle both.
    /// </summary>
    private static void DescribeNumbersAsNumbers(OpenApiSchema schema)
    {
        if (schema.Type is { } type && (type & (JsonSchemaType.Integer | JsonSchemaType.Number)) != 0)
        {
            schema.Type = type & ~JsonSchemaType.String;
            schema.Pattern = null;
        }
    }

    /// <summary>
    /// The version is part of the address, not a parameter that a client chooses. The order is alphabetical, because the one of
    /// the endpoints depends on how the compiler finds the files.
    /// </summary>
    private static OpenApiPaths WithVersionAndInOrder(OpenApiPaths paths)
    {
        SortedDictionary<string, IOpenApiPathItem> sorted = new(paths, StringComparer.Ordinal);
        OpenApiPaths result = [];
        foreach ((string path, IOpenApiPathItem item) in sorted)
        {
            string address = path.Replace("v{version}", Version, StringComparison.Ordinal);
            result.Add(address, item);
        }

        return result;
    }
}
