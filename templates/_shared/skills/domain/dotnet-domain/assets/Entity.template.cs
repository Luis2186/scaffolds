// Template: Entity<TId> + AggregateRoot<TId> base classes.
// Drop into: src/{MyApp}.SharedKernel/Domain/ (replace {MyApp} with the actual root namespace).
//
// Files:
//   - Entity.cs              (the abstract Entity<TId> base)
//   - AggregateRoot.cs       (the abstract AggregateRoot<TId> base — derives from Entity<TId>)
//   - IHasDomainEvents.cs    (interface implemented by AggregateRoot<TId>)
//   - IDomainEvent.cs        (the marker interface for events)

// =====================================================================================
// File 1 — IDomainEvent.cs
// =====================================================================================

namespace MyApp.SharedKernel.Domain;

public interface IDomainEvent
{
    Guid Id { get; }
    DateTimeOffset OccurredOn { get; }
}


// =====================================================================================
// File 2 — IHasDomainEvents.cs
// =====================================================================================

namespace MyApp.SharedKernel.Domain;

public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }
    void ClearDomainEvents();
}


// =====================================================================================
// File 3 — Entity.cs
// =====================================================================================

namespace MyApp.SharedKernel.Domain;

public abstract class Entity<TId> where TId : struct, IEquatable<TId>
{
    public TId Id { get; protected set; }

    protected Entity() { }

    protected Entity(TId id) => Id = id;

    public override bool Equals(object? obj) =>
        obj is Entity<TId> other && Id.Equals(other.Id) && GetType() == other.GetType();

    public override int GetHashCode() => HashCode.Combine(Id, GetType());

    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !(left == right);
}


// =====================================================================================
// File 4 — AggregateRoot.cs
// =====================================================================================

namespace MyApp.SharedKernel.Domain;

public abstract class AggregateRoot<TId> : Entity<TId>, IHasDomainEvents
    where TId : struct, IEquatable<TId>
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    protected AggregateRoot() { }

    protected AggregateRoot(TId id) : base(id) { }

    protected void RaiseEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}
