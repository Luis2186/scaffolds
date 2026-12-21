using System.Net.Http.Json;
using System.Text.Json;
using App.Template.Modules.Orders.Contracts;
using App.Template.Modules.Orders.Persistence;
using App.Template.SharedKernel.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace App.Template.IntegrationTests;

public sealed class OutboxTests(ApiFactory factory)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CancellingAnOrder_NotifiesTheCustomer()
    {
        Guid orderId = await CreateOrderAsync();

        await PostAsync(orderId, "cancel");

        await EventuallyAsync(async () => await CountNotificationsAsync(orderId) == 1);
    }

    [Fact]
    public async Task DeliveringTheSameEventTwice_NotifiesOnce()
    {
        Guid orderId = await CreateOrderAsync();
        await PostAsync(orderId, "cancel");
        await EventuallyAsync(async () => await CountNotificationsAsync(orderId) == 1);
        Guid messageId = await FindMessageIdAsync(orderId);
        await EventuallyAsync(() => IsProcessedAsync(messageId));

        await QueryAsync(messages => messages
            .Where(m => m.Id == messageId)
            .ExecuteUpdateAsync(set => set.SetProperty(m => m.ProcessedOn, (DateTimeOffset?)null), Ct));
        await EventuallyAsync(() => IsProcessedAsync(messageId));

        (await CountNotificationsAsync(orderId)).Should().Be(1);
    }

    [Fact]
    public async Task EventThatCannotBeDelivered_IsKeptForRetryAndDoesNotBlockOthers()
    {
        var id = Guid.NewGuid();
        string name = IntegrationEventName.Of(typeof(OrderCancelledIntegrationEvent));
        OutboxMessage broken = new(id, name, "[]", DateTimeOffset.UnixEpoch);
        await AddAsync(broken);

        await EventuallyAsync(() => QueryAsync(messages =>
            messages.AnyAsync(m => m.Id == broken.Id && m.Attempts > 0 && m.Error != null && m.ProcessedOn == null, Ct)));

        Guid orderId = await CreateOrderAsync();
        await PostAsync(orderId, "cancel");
        await EventuallyAsync(async () => await CountNotificationsAsync(orderId) == 1);
    }

    [Fact]
    public async Task StoredEvent_UsesItsStableNameAndNotItsClass()
    {
        Guid orderId = await CreateOrderAsync();
        await PostAsync(orderId, "cancel");
        Guid messageId = await FindMessageIdAsync(orderId);

        // Pending events carry this name. Changing it would leave them without a handler.
        (await QueryAsync(messages => messages.Where(m => m.Id == messageId).Select(m => m.Type).SingleAsync(Ct)))
            .Should().Be("orders.order-cancelled");
    }

    [Fact]
    public async Task EventWithoutHandler_IsKeptWithItsError()
    {
        var id = Guid.NewGuid();
        OutboxMessage unknown = new(id, "orders.nobody-listens", "{}", DateTimeOffset.UnixEpoch);
        await AddAsync(unknown);

        await EventuallyAsync(() => QueryAsync(messages =>
            messages.AnyAsync(m => m.Id == unknown.Id && (m.Attempts > 0 || m.ProcessedOn != null), Ct)));

        OutboxMessage stored = await QueryAsync(messages =>
            messages.AsNoTracking().SingleAsync(m => m.Id == unknown.Id, Ct));
        stored.ProcessedOn.Should().BeNull();
        stored.Error.Should().Contain("orders.nobody-listens");
    }

    [Fact]
    public async Task EventOutOfAttempts_IsReportedUntilSomeoneRetriesIt()
    {
        (await ReadinessAsync()).Should().Be("Healthy");
        var id = Guid.NewGuid();
        OutboxMessage failing = new(id, "orders.any", "{}", DateTimeOffset.UnixEpoch);
        while (failing.Attempts < OutboxMessage.MaxAttempts - 1)
        {
            failing.MarkFailed("It has not worked yet", DateTimeOffset.UnixEpoch);
        }

        // The processor makes the last attempt.
        await AddAsync(failing);
        await EventuallyAsync(async () => await ReadinessAsync() == "Degraded");

        // The recovery that AGENTS.md describes.
        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        await QueryAsync(messages => messages
            .Where(m => m.Id == failing.Id)
            .ExecuteUpdateAsync(
                set => set.SetProperty(m => m.Attempts, 0).SetProperty(m => m.NextAttemptOn, now), Ct));
        (await ReadinessAsync()).Should().Be("Healthy");
        await EventuallyAsync(() => QueryAsync(messages =>
            messages.AnyAsync(m => m.Id == failing.Id && m.Attempts > 0, Ct)));
    }

    /// <summary>Fails if the API stops being ready: an event that was not delivered must not take it down.</summary>
    private async Task<string> ReadinessAsync()
    {
        HttpResponseMessage response = await _client.GetAsync(new Uri("/health/ready", UriKind.Relative), Ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(Ct);
    }

    private async Task AddAsync(OutboxMessage message)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        OrdersDbContext db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync(Ct);
    }

    private async Task<Guid> CreateOrderAsync()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/v1/orders", new { customerName = "Ada" }, Ct);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
    }

    private async Task PostAsync(Guid orderId, string action) =>
        (await _client.PostAsync(new Uri($"/api/v1/orders/{orderId}/{action}", UriKind.Relative), content: null, Ct))
            .EnsureSuccessStatusCode();

    private async Task<int> CountNotificationsAsync(Guid orderId)
    {
        Uri uri = new($"/api/v1/notifications?orderId={orderId}", UriKind.Relative);
        return (await _client.GetFromJsonAsync<JsonElement>(uri, Ct)).GetArrayLength();
    }

    private async Task<Guid> FindMessageIdAsync(Guid orderId)
    {
        List<OutboxMessage> messages = await QueryAsync(all => all.AsNoTracking().ToListAsync(Ct));
        string id = orderId.ToString();
        return messages.Single(m => m.Content.Contains(id, StringComparison.Ordinal)).Id;
    }

    private Task<bool> IsProcessedAsync(Guid messageId) =>
        QueryAsync(messages => messages.AnyAsync(m => m.Id == messageId && m.ProcessedOn != null, Ct));

    private async Task<T> QueryAsync<T>(Func<DbSet<OutboxMessage>, Task<T>> query)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        OrdersDbContext db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        return await query(db.OutboxMessages);
    }

    private static async Task EventuallyAsync(Func<Task<bool>> condition)
    {
        DateTimeOffset deadline = TimeProvider.System.GetUtcNow() + Timeout;
        while (!await condition())
        {
            DateTimeOffset now = TimeProvider.System.GetUtcNow();
            (now < deadline).Should().BeTrue("the condition should be met within {0}", Timeout);
            await Task.Delay(100, Ct);
        }
    }
}
