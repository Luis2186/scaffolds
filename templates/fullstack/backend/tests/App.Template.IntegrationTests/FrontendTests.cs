using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace App.Template.IntegrationTests;

/// <summary>How the API serves the frontend. The pages here are small files; the browser tests of frontend/e2e use the real ones.</summary>
public sealed class FrontendTests : IDisposable
{
    private const string PageText = "<title>The page</title>";

    private readonly DirectoryInfo _webRoot = Directory.CreateTempSubdirectory("frontend-");
    private readonly WebApplicationFactory<Program> _host;
    private readonly HttpClient _client;
    private readonly HttpClient _apiAlone;

    public FrontendTests(ApiFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        DirectoryInfo assets = _webRoot.CreateSubdirectory("assets");
        string page = Path.Combine(_webRoot.FullName, "index.html");
        string script = Path.Combine(assets.FullName, "app-1a2b.js");
        File.WriteAllText(page, PageText);
        File.WriteAllText(script, "export {};");

        _host = factory.WithWebHostBuilder(builder => builder.UseWebRoot(_webRoot.FullName));
        _client = _host.CreateClient();
        _apiAlone = factory.CreateClient();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        _apiAlone.Dispose();
        _host.Dispose();
        _webRoot.Delete(recursive: true);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/customers/42")]
    [InlineData("/customers/acme.com")]
    [InlineData("/apiary")]
    public async Task APath_OpensThePage_WithItsSecurityHeaders(string path)
    {
        using HttpResponseMessage response = await GetAsync(path);

        string body = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        body.Should().Be(PageText);
        Header(response, "Content-Security-Policy").Should().Contain("script-src 'self';").And.NotContain("unsafe-");
        Header(response, "X-Content-Type-Options").Should().Be("nosniff");
        Header(response, "Referrer-Policy").Should().Be("strict-origin-when-cross-origin");
        Header(response, "Strict-Transport-Security").Should().Be("max-age=31536000");
        Header(response, "Cache-Control").Should().Be("no-cache");
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/v1/missing")]
    public async Task AnUnknownAddressOfTheApi_IsAProblem_NotThePage(string path)
    {
        using HttpResponseMessage response = await GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
    }

    [Fact]
    public async Task AFileOfTheBuild_IsCachedForever()
    {
        using HttpResponseMessage response = await GetAsync("/assets/app-1a2b.js");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        Header(response, "Cache-Control").Should().Be("public, max-age=31536000, immutable");
    }

    [Fact]
    public async Task AFileThatIsGone_IsNotFound_NotThePage()
    {
        using HttpResponseMessage response = await GetAsync("/assets/app-old.js");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("GET", "/api/v1/orders")]
    [InlineData("PUT", "/api/v1/orders")]
    [InlineData("POST", "/api/v1/missing")]
    [InlineData("DELETE", "/api/v1/missing")]
    [InlineData("POST", "/openapi/v1.json")]
    public async Task ServingThePages_DoesNotChangeWhatTheApiAnswers(string method, string path)
    {
        using HttpRequestMessage toBoth = new(new HttpMethod(method), path);
        using HttpRequestMessage toApi = new(new HttpMethod(method), path);

        using HttpResponseMessage withPages = await _client.SendAsync(toBoth, Ct);
        using HttpResponseMessage alone = await _apiAlone.SendAsync(toApi, Ct);

        withPages.StatusCode.Should().Be(alone.StatusCode);
        withPages.Content.Headers.Allow.Should().BeEquivalentTo(alone.Content.Headers.Allow);
    }

    private async Task<HttpResponseMessage> GetAsync(string path)
    {
        Uri address = new(path, UriKind.Relative);
        return await _client.GetAsync(address, Ct);
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out IEnumerable<string>? values) ? values.Single() : null;
}
