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
}
