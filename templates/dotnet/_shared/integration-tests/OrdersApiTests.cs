using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace App.Template.IntegrationTests;

public sealed class OrdersApiTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Create_ReturnsLocationOfAPendingOrder()
    {
        HttpResponseMessage created = await _client.PostAsJsonAsync("/api/v1/orders", new { customerName = "Ada" }, Ct);

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        JsonElement order = await _client.GetFromJsonAsync<JsonElement>(created.Headers.Location, Ct);
        order.GetProperty("customerName").GetString().Should().Be("Ada");
        order.GetProperty("status").GetString().Should().Be("Pending");
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Create_WithoutCustomerName_Returns400WithTheProperty(string? customerName)
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/v1/orders", new { customerName }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        problem.GetProperty("errors")[0].GetProperty("property").GetString().Should().Be("CustomerName");
    }

    [Theory]
    [InlineData("Development", "{ bad")]
    [InlineData("Development", "")]
    [InlineData("Development", "null")]
    [InlineData("Production", "{ bad")]
    [InlineData("Production", "")]
    [InlineData("Production", "null")]
    public async Task Create_WithoutAReadableBody_Returns400(string environment, string body)
    {
        // Development throws when it cannot read a request, and Production does not: both have to answer the same.
        await using WebApplicationFactory<Program> api =
            factory.WithWebHostBuilder(builder => builder.UseEnvironment(environment));
        using HttpClient client = api.CreateClient();
        using StringContent content = new(body, Encoding.UTF8, "application/json");

        HttpResponseMessage response = await client.PostAsync(new Uri("/api/v1/orders", UriKind.Relative), content, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        problem.GetProperty("status").GetInt32().Should().Be(400);
    }

    [Fact]
    public async Task Create_WithTooLongCustomerName_Returns400()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync(
            "/api/v1/orders", new { customerName = new string('a', 201) }, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Cancel_PendingOrder_CancelsIt()
    {
        Guid id = await CreateOrderAsync();

        HttpResponseMessage response = await PostAsync(id, "cancel");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetStatusAsync(id)).Should().Be("Cancelled");
    }

    [Fact]
    public async Task Cancel_ShippedOrder_Returns409AndKeepsItShipped()
    {
        Guid id = await CreateOrderAsync();
        (await PostAsync(id, "ship")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        HttpResponseMessage response = await PostAsync(id, "cancel");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        problem.GetProperty("code").GetString().Should().Be("Orders.AlreadyShipped");
        (await GetStatusAsync(id)).Should().Be("Shipped");
    }

    [Fact]
    public async Task ShipAndCancel_AtTheSameTime_OnlyOneWins()
    {
        Guid id = await CreateOrderAsync();

        HttpResponseMessage[] responses = await Task.WhenAll(PostAsync(id, "ship"), PostAsync(id, "cancel"));

        responses.Select(r => r.StatusCode).Should()
            .BeEquivalentTo([HttpStatusCode.NoContent, HttpStatusCode.Conflict]);
    }

    [Fact]
    public async Task UnknownOrder_Returns404()
    {
        var id = Guid.NewGuid();

        (await _client.GetAsync(OrderUri(id), Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await PostAsync(id, "ship")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await PostAsync(id, "cancel")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FailedRequest_PutsItsErrorCodeOnTheCanonicalLogLine()
    {
        Uri uri = OrderUri(Guid.NewGuid());

        await _client.GetAsync(uri, Ct);

        IReadOnlyDictionary<string, object?> line = (await factory.Logs.RequestLinesAsync(uri.OriginalString, Ct)).Should().ContainSingle().Subject;
        line.Should().Contain("StatusCode", 404);
        line.Should().Contain("ErrorCode", "Orders.NotFound");
        line.Should().Contain("Endpoint", "api/v{version:apiVersion}/orders/{id:guid}");
    }

    private async Task<Guid> CreateOrderAsync()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/v1/orders", new { customerName = "Ada" }, Ct);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return body.GetProperty("id").GetGuid();
    }

    private async Task<string?> GetStatusAsync(Guid id)
    {
        JsonElement order = await _client.GetFromJsonAsync<JsonElement>(OrderUri(id), Ct);
        return order.GetProperty("status").GetString();
    }

    private Task<HttpResponseMessage> PostAsync(Guid id, string action) =>
        _client.PostAsync(OrderUri(id, "/" + action), content: null, Ct);

    private static Uri OrderUri(Guid id, string suffix = "") => new($"/api/v1/orders/{id}{suffix}", UriKind.Relative);
}
