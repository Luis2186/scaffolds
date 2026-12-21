namespace App.Template.ArchitectureTests;

/// <summary>
/// The entities that are never edited by two requests at once, by the name of their class, and why.
/// <see cref="RowVersionTests"/> does not ask them for a row version. Nothing is excluded here yet.
/// </summary>
internal static class RowVersionExclusions
{
    public static readonly Dictionary<string, string> NotEdited = [];
}
