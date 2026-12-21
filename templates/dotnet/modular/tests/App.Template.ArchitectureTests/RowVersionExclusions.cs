namespace App.Template.ArchitectureTests;

/// <summary>
/// The entities that are never edited by two requests at once, by the name of their class, and why.
/// <see cref="RowVersionTests"/> does not ask them for a row version.
/// </summary>
internal static class RowVersionExclusions
{
    public static readonly Dictionary<string, string> NotEdited = new()
    {
        ["OutboxMessage"] = "It is written once, and only the outbox processor changes it, one message at a time",
#if (sample)
        ["Notification"] = "It is created when an event arrives and never edited",
#endif
    };
}
