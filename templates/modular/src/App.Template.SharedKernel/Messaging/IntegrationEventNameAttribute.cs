namespace App.Template.SharedKernel.Messaging;

/// <summary>
/// The name that an event has in the outbox, as "module.what-happened". It does not depend on the class,
/// so the class can be renamed or moved. Never change it: there may be events waiting with it.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class IntegrationEventNameAttribute(string name) : Attribute
{
    public string Name => name;
}
