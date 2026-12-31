using System.Collections.Immutable;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Time;

namespace StadensFall.Core.Investigation;

/// <summary>
/// The type of a source. Owner decision (2.20 follow-up): <see cref="Document"/> and <see cref="PhysicalItem"/> are the initial engine-defined
/// kinds, and further kinds are added when a task requires them. Which actions a source offers is never derived from this value alone but from
/// <see cref="Source.Permitted"/>, which is authored per source and subject to engine-enforced capability, access and state restrictions (R26.5).
/// </summary>
public enum SourceKind
{
    Document,
    PhysicalItem,
}

/// <summary>Whether the Player can reach the source now (R24.4). A source that is moved, locked away or gone is <see cref="Inaccessible"/>.</summary>
public enum SourceState
{
    Accessible,
    Inaccessible,
}

/// <summary>Custody of a source (design section 6). Only <see cref="SecuredAtStation"/> is reached by a command at M01. Examination handling is M06-W02.</summary>
public enum Custody
{
    InSitu,
    SecuredAtStation,
    AtExaminationLocation,
}

/// <summary>How material is preserved (R24.1, ID 3.3): a photograph, an authorised copy, or securing the original.</summary>
public enum AcquisitionMethod
{
    Photograph,
    Copy,
    Secure,
}

/// <summary>The acquisition methods a source offers. Authored per source: it depends on type, state and rules, never on a relevance label (R26.5).</summary>
[Flags]
public enum AcquisitionMethods
{
    None = 0,
    Photograph = 1,
    Copy = 2,
    Secure = 4,
}

/// <summary>
/// A named, authored part of a source that a partial photograph can capture (R24.3). The area is logical only: no coordinates and no camera
/// mechanics. Its text is dated like the source content, so an area can change over time and a scheduled value is not capturable before its start.
/// </summary>
[NotForPlayerProjection]
public sealed record CaptureArea
{
    public CaptureArea(CaptureAreaId id, History<string> content)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(content);
        Id = id;
        Content = content;
    }

    public CaptureAreaId Id { get; }

    public History<string> Content { get; }
}

/// <summary>
/// Something in the world that can be read, photographed, copied or secured (design section 6). The displayed content is a
/// <see cref="History{T}"/>: it changes over time, and only the value valid at the present world time is ever read. A scheduled
/// future value is not readable until its start (R11.11, contracts 7.6). The type is world state and never part of a projection.
/// </summary>
[NotForPlayerProjection]
public sealed record Source
{
    public Source(
        EntityId id,
        SourceKind kind,
        EntityId locatedAt,
        SourceState state,
        Custody custody,
        AcquisitionMethods permitted,
        History<string> content,
        IEnumerable<CaptureArea>? captureAreas = null,
        bool allowsWholeCapture = true,
        string? contextText = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(locatedAt);
        ArgumentNullException.ThrowIfNull(content);
        // An immutable copy, so that no caller can cast the exposed collection back to a list (M01 post-gate review, 2026-12-30).
        var areas = (captureAreas ?? []).ToImmutableArray();
        if (areas.Any(a => a is null) || areas.Select(a => a.Id).Distinct().Count() != areas.Length)
        {
            throw new ArgumentException("A capture area is missing or defined twice.", nameof(captureAreas));
        }

        if (!Enum.IsDefined(kind) || !Enum.IsDefined(state) || !Enum.IsDefined(custody))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), "Unknown source kind, state or custody.");
        }

        if ((permitted & ~(AcquisitionMethods.Photograph | AcquisitionMethods.Copy | AcquisitionMethods.Secure)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(permitted), permitted, "Unknown acquisition method.");
        }

        Id = id;
        Kind = kind;
        LocatedAt = locatedAt;
        State = state;
        Custody = custody;
        Permitted = permitted;
        Content = content;
        CaptureAreas = areas;
        AllowsWholeCapture = allowsWholeCapture;
        ContextText = contextText;
    }

    /// <summary>The named areas a partial photograph can capture. Empty when the source defines none.</summary>
    public IReadOnlyList<CaptureArea> CaptureAreas { get; }

    /// <summary>True when a photograph without an area captures the whole content valid now. A source can restrict photographs to its areas.</summary>
    public bool AllowsWholeCapture { get; }

    /// <summary>Authored description of where and how the source is found, copied into each record made from it. Must contain only what the Player may legitimately know.</summary>
    public string? ContextText { get; }

    public CaptureArea? FindArea(CaptureAreaId id) => CaptureAreas.FirstOrDefault(a => a.Id.Equals(id));

    /// <summary>The same source with another custody. Everything else, including location and state, is kept.</summary>
    public Source WithCustody(Custody custody) =>
        new(Id, Kind, LocatedAt, State, custody, Permitted, Content, CaptureAreas, AllowsWholeCapture, ContextText);

    public EntityId Id { get; }

    public SourceKind Kind { get; }

    public EntityId LocatedAt { get; }

    public SourceState State { get; }

    public Custody Custody { get; }

    public AcquisitionMethods Permitted { get; }

    /// <summary>The text a reader sees, by world time.</summary>
    public History<string> Content { get; }

    /// <summary>True when the method is offered for this source by its type, state and rules.</summary>
    public bool Offers(AcquisitionMethod method) => (Permitted & ToFlag(method)) != 0;

    internal static AcquisitionMethods ToFlag(AcquisitionMethod method) => method switch
    {
        AcquisitionMethod.Photograph => AcquisitionMethods.Photograph,
        AcquisitionMethod.Copy => AcquisitionMethods.Copy,
        AcquisitionMethod.Secure => AcquisitionMethods.Secure,
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown acquisition method."),
    };
}
