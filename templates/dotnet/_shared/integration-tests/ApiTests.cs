using System.Net;

namespace App.Template.IntegrationTests;

public sealed class ApiTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    [InlineData("/openapi/v1.json")]
    public async Task OperationalEndpoints_Answer(string path) =>
        (await _client.GetAsync(new Uri(path, UriKind.Relative), Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

    [Fact]
    public async Task EveryRequest_WritesOneCanonicalLogLine()
    {
        await _client.GetAsync(new Uri("/health/live", UriKind.Relative), Ct);

        IReadOnlyDictionary<string, object?> line = await factory.Logs.RequestLineAsync("/health/live", Ct);

        line.Should().Contain("StatusCode", 200);
        line.Should().Contain("Endpoint", "/health/live");
        line.Should().Contain("UserId", "anonymous");
    }
}
