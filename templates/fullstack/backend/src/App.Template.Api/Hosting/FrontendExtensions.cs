using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace App.Template.Api.Hosting;

/// <summary>
/// Serves the React application from wwwroot, where publishing puts it, so the browser sees one origin for the pages and the API.
/// </summary>
internal static class FrontendExtensions
{
    private const string Page = "/index.html";

    /// <summary>Everything comes from this origin. Add another origin only to the directive that needs it.</summary>
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; "
        + "object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    public static void AddFrontend(this WebApplicationBuilder builder) =>
        builder.Services.AddResponseCompression(options =>
        {
            // Safe over HTTPS, because UseFrontend compresses only what is public, never an answer of the API.
            options.EnableForHttps = true;
            options.MimeTypes = [.. ResponseCompressionDefaults.MimeTypes, "image/svg+xml"];
        });

    public static void UseFrontend(this WebApplication app)
    {
        // In development Vite serves the pages, and there is nothing to serve here.
        IFileProvider webRoot = app.Environment.WebRootFileProvider;
        if (!webRoot.GetFileInfo(Page).Exists)
        {
            if (!app.Environment.IsDevelopment())
            {
                app.Logger.LogWarning("There are no pages to serve: {ContentRoot} has no wwwroot/index.html", app.Environment.ContentRootPath);
            }

            return;
        }

        StaticFileOptions files = new() { OnPrepareResponse = AddHeaders };

        app.UseWhen(http => !IsApi(http.Request), pages => pages.UseResponseCompression());
        // React Router shows the page of any address that is not a file. This is not an endpoint (MapFallbackToFile), because
        // an endpoint for every address changes what the API answers to a wrong method: 404 instead of 405, and the reverse.
        app.Use((http, next) =>
        {
            if (OpensThePage(http, webRoot))
            {
                http.Request.Path = Page;
            }

            return next(http);
        });
        app.UseStaticFiles(files);
    }

    private static bool IsApi(HttpRequest request) => request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);

    private static bool IsAsset(HttpRequest request) => request.Path.StartsWithSegments("/assets", StringComparison.OrdinalIgnoreCase);

    /// <summary>A dot does not make a file: /customers/acme.com is a page. A missing file of /assets stays a 404. Any other opens the page.</summary>
    private static bool OpensThePage(HttpContext http, IFileProvider webRoot)
    {
        HttpRequest request = http.Request;
        bool reads = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);
        bool free = http.GetEndpoint() is null && !IsApi(request) && !IsAsset(request);
        return reads && free && !webRoot.GetFileInfo(request.Path).Exists;
    }

    private static void AddHeaders(StaticFileResponseContext file)
    {
        IHeaderDictionary headers = file.Context.Response.Headers;
        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers.StrictTransportSecurity = "max-age=31536000";

        // The names in /assets change with their content. The rest is checked each time, or a browser keeps asking for files
        // of an old version.
        bool neverChanges = IsAsset(file.Context.Request);
        headers.CacheControl = neverChanges ? "public, max-age=31536000, immutable" : "no-cache";
    }
}
