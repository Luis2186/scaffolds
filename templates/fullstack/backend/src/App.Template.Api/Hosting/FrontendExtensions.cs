using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace App.Template.Api.Hosting;

/// <summary>
/// Serves the React application from wwwroot, where publishing puts it, so the browser sees one origin for the pages and the API.
/// </summary>
internal static class FrontendExtensions
{
    private const string Page = "index.html";

    /// <summary>
    /// The paths that open the page, because React Router shows them: not a file, and not under /api, where an unknown address is
    /// a 404 of the API.
    /// </summary>
    private const string PagePaths = "{*path:nonfile:regex(^(?!api(/|$)))}";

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
        IFileInfo page = app.Environment.WebRootFileProvider.GetFileInfo(Page);
        if (!page.Exists)
        {
            return;
        }

        StaticFileOptions files = new() { OnPrepareResponse = AddHeaders };

        app.UseWhen(http => !http.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase), pages => pages.UseResponseCompression());
        app.UseDefaultFiles();
        app.UseStaticFiles(files);
        app.MapFallbackToFile(PagePaths, Page, files);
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
        bool neverChanges = file.Context.Request.Path.StartsWithSegments("/assets", StringComparison.OrdinalIgnoreCase);
        headers.CacheControl = neverChanges ? "public, max-age=31536000, immutable" : "no-cache";
    }
}
