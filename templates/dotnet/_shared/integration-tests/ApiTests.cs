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
        string path = $"/missing/{Guid.NewGuid()}";

        await _client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        IReadOnlyDictionary<string, object?> line = (await factory.Logs.RequestLinesAsync(path, Ct)).Should().ContainSingle().Subject;
        line.Should().Contain("StatusCode", 404);
        line.Should().Contain("Endpoint", "unmatched");
        line.Should().Contain("UserId", "anonymous");
    }

    [Fact]
    public async Task CanonicalLogLine_NamesTheRouteTemplate()
    {
        await _client.GetAsync(new Uri("/health/live", UriKind.Relative), Ct);

        (await factory.Logs.RequestLinesAsync("/health/live", Ct))
            .Should().AllSatisfy(line => line.Should().Contain("Endpoint", "/health/live"));
    }
}
