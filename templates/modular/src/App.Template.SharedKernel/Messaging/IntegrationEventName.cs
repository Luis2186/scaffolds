using System.Reflection;

namespace App.Template.SharedKernel.Messaging;

public static class IntegrationEventName
{
    public static string Of(Type eventType) =>
        eventType.GetCustomAttribute<IntegrationEventNameAttribute>()?.Name
        ?? throw new InvalidOperationException($"{eventType.FullName} needs an [IntegrationEventName].");
}
