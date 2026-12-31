using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;

namespace StadensFall.Core.Dialogue;

/// <summary>The closed set of things a Player question may refer to (task 3.5, R37.1). It carries no gameplay meaning: it only says what sort of thing a validated reference points at.</summary>
public enum ReferentKind
{
    Person,

    /// <summary>A location, building, premises or business.</summary>
    Place,

    /// <summary>An object, vehicle or garment of the world (not an acquired record).</summary>
    Thing,

    /// <summary>An acquired record: the only form in which evidence can be referred to or shown (R37.8).</summary>
    Record,

    /// <summary>A statement that the Player has legitimately heard or acquired.</summary>
    Statement,
}

/// <summary>
/// What a validated reference of a Player question points at. A value of this type exists only for something that the permitted context contained: the validator never
/// creates one from model output alone (R37.3). There is deliberately no form for a personal note (OD-32, R24.6): a note is conversation material and not something a
/// question can resolve to or present.
/// </summary>
public abstract record Referent
{
    private protected Referent()
    {
    }

    public abstract ReferentKind Kind { get; }

    public sealed record OfPerson(Reference<PersonKind> Person) : Referent
    {
        public override ReferentKind Kind => ReferentKind.Person;
    }

    public sealed record OfPlace(EntityId Id) : Referent
    {
        public override ReferentKind Kind => ReferentKind.Place;
    }

    public sealed record OfThing(EntityId Id) : Referent
    {
        public override ReferentKind Kind => ReferentKind.Thing;
    }

    public sealed record OfRecord(RecordId Record) : Referent
    {
        public override ReferentKind Kind => ReferentKind.Record;
    }

    public sealed record OfStatement(StatementId Statement) : Referent
    {
        public override ReferentKind Kind => ReferentKind.Statement;
    }

    /// <summary>
    /// The referent form of a world entity, or null for a kind that a question cannot refer to through the world lists: records (they come only from the investigation),
    /// households, mysteries, packages and assets.
    /// </summary>
    public static Referent? ForEntity(EntityId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return id.Kind switch
        {
            EntityKind.Person => new OfPerson(new Reference<PersonKind>(id)),
            EntityKind.Location or EntityKind.Building or EntityKind.Premises or EntityKind.Business => new OfPlace(id),
            EntityKind.Object or EntityKind.Vehicle or EntityKind.Garment => new OfThing(id),
            _ => null,
        };
    }
}

/// <summary>
/// A person, place or thing that the caller says is permitted in the interpretation context (task 3.5): something the Player legitimately knows, or something the
/// interviewee's context permits. The caller builds these from what the Player has legitimately learned. Core has no registry of what the Player knows yet, so the list is
/// an explicit input and never read from the world. A label is the name the Player knows. Aliases are other names the Player knows it by.
/// </summary>
public sealed class KnownEntity
{
    public KnownEntity(EntityId id, string label, IEnumerable<string>? aliases = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        Referent = Referent.ForEntity(id)
            ?? throw new ArgumentException($"A {EntityKindNames.ToContentName(id.Kind)} cannot be put into the interpretation context as a known entity. Evidence enters only through acquired records.", nameof(id));
        Id = id;
        Label = label.Trim();
        Aliases = [.. (aliases ?? []).Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim()).Distinct(StringComparer.Ordinal)];
    }

    public EntityId Id { get; }

    public string Label { get; }

    public ImmutableArray<string> Aliases { get; }

    public Referent Referent { get; }
}

/// <summary>One permitted thing in an <see cref="InterpretationContext"/> with the handle that the model sees instead of an internal identifier.</summary>
public sealed class ContextEntry
{
    internal ContextEntry(string handle, Referent referent, string label, ImmutableArray<string> aliases)
    {
        Handle = handle;
        Referent = referent;
        Label = label;
        Aliases = aliases;
    }

    /// <summary>A short handle such as <c>P2</c> or <c>R1</c>. It is valid only for the context that issued it.</summary>
    public string Handle { get; }

    public Referent Referent { get; }

    public string Label { get; }

    public ImmutableArray<string> Aliases { get; }
}
