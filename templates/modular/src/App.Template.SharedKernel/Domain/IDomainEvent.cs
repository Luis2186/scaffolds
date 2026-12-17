namespace App.Template.SharedKernel.Domain;

/// <summary>Something that already happened inside a module. Name it in the past tense.</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredOn { get; }
}
