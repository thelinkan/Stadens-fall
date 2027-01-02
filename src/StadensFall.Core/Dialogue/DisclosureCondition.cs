using System.Collections.Immutable;
using System.Text;
using StadensFall.Core.Archive;
using StadensFall.Core.Identity;
using StadensFall.Core.Information;
using StadensFall.Core.Investigation;

namespace StadensFall.Core.Dialogue;

/// <summary>
/// Which preserved evidence a condition names (task 3.12, Owner decision 2027-01-01, contracts 3.13): an evidence source of the world (a record, object, vehicle or garment) or the identity
/// of a police archive entry. It names WHERE a record comes from. What the record preserves is named separately (<see cref="DisclosureCondition.PresentedEvidence.Area"/>).
/// </summary>
public abstract record EvidenceOrigin
{
    private protected EvidenceOrigin()
    {
    }

    /// <summary>An evidence source in the world. A record satisfies it when it was acquired from this source.</summary>
    public sealed record Source(EntityId Id) : EvidenceOrigin;

    /// <summary>An archive entry. A record satisfies it when it is an authorised copy of this entry.</summary>
    public sealed record ArchiveEntry(ArchiveEntryId Id) : EvidenceOrigin;

    /// <summary>True when the record was made from this origin (provenance only: it says nothing about what the record preserved).</summary>
    public bool IsOriginOf(AcquiredRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return this switch
        {
            Source s => record.OriginalSource is { } original && original.Equals(s.Id),
            ArchiveEntry a => record.ArchiveEntry is { } entry && entry.Equals(a.Id),
            _ => false,
        };
    }
}

/// <summary>What is wrong with the shape of a condition. Reported by <see cref="DisclosureCondition.Problems"/>, never repaired.</summary>
public enum ConditionProblem
{
    /// <summary>The nesting is deeper than <see cref="DisclosureCondition.MaxDepth"/>.</summary>
    TooDeep,

    /// <summary>The condition has more nodes than <see cref="DisclosureCondition.MaxNodes"/>.</summary>
    TooLarge,

    /// <summary>An <c>all</c> or <c>any</c> has fewer than two operands (a conjunction or alternative of one thing is not explicit).</summary>
    TooFewOperands,

    /// <summary>An <c>all</c> or <c>any</c> has more than <see cref="DisclosureCondition.MaxOperands"/> operands.</summary>
    TooManyOperands,

    /// <summary>An <c>all</c> or <c>any</c> lists the same operand twice.</summary>
    DuplicateOperand,
}

/// <summary>
/// The authored condition of a narrative entry (task 3.12, Owner decision 2027-01-01, contracts 3.13): a small, CLOSED, declarative, typed language with exactly these forms and no other:
/// <list type="number">
/// <item><see cref="PresentedEvidence"/>: specified acquired evidence (a source and, where the condition needs only one part of it, the captured area) was presented to THE PERSON OF THE ENTRY.</item>
/// <item><see cref="AllOf"/> and <see cref="AnyOf"/>: explicit conjunctions and alternatives of conditions.</item>
/// <item><see cref="EventOccurred"/>: an explicitly identified authorised event has occurred (whether it occurred is data of the person's holdings, never decided here).</item>
/// <item><see cref="PriorStatement"/>: the person has made a statement that an explicitly identified earlier account (a narrative entry) permitted. It only establishes that the statement was made.</item>
/// <item><see cref="PresentedStatement"/>: a RECORDED statement of the person that an explicitly identified account permitted was presented to the person (the Player's own earlier, known statement
/// of that person). It is a different fact from <see cref="PriorStatement"/>: a statement can have been made without ever being presented.</item>
/// </list>
/// There is no negation, no comparison, no count, no threshold, no arithmetic, no text and no cooperation, mood or trust input, so the language cannot express "any N of", a score or a
/// confession triggered by cooperation. It is bounded (<see cref="MaxDepth"/>, <see cref="MaxNodes"/>, <see cref="MaxOperands"/>; approved by the Owner 2027-01-01). <see cref="Unevaluable"/> is the fail-closed form of a
/// condition that the engine cannot evaluate: validated content never produces one, and it never grants a disclosure.
/// </summary>
[NotForPlayerProjection]
public abstract record DisclosureCondition
{
    /// <summary>The deepest nesting, counting the root as 1 (approved by the Owner 2027-01-01).</summary>
    public const int MaxDepth = 3;

    /// <summary>The largest number of nodes of one condition (approved by the Owner 2027-01-01).</summary>
    public const int MaxNodes = 16;

    /// <summary>The most operands of one <c>all</c> or <c>any</c> (approved by the Owner 2027-01-01).</summary>
    public const int MaxOperands = 8;

    private protected DisclosureCondition()
    {
    }

    /// <summary>
    /// Specified acquired evidence was presented to the person. <paramref name="Area"/> names the captured part that a record must preserve. With no area, the record must be a whole
    /// capture. A record of the same source that captured another part, or only part of it, does not satisfy the condition: a record satisfies it only if it preserves what the condition names
    /// (<see cref="TypedConditionEvaluator.Satisfies"/>: the area is among the <see cref="RecordPayload.PreservedAreas"/> that the record fixed when it was acquired. Text is never compared).
    /// </summary>
    public sealed record PresentedEvidence(EvidenceOrigin Origin, CaptureAreaId? Area = null) : DisclosureCondition;

    /// <summary>Every operand holds.</summary>
    public sealed record AllOf(ImmutableArray<DisclosureCondition> Operands) : DisclosureCondition;

    /// <summary>At least one operand holds.</summary>
    public sealed record AnyOf(ImmutableArray<DisclosureCondition> Operands) : DisclosureCondition;

    /// <summary>The identified authorised event has occurred (<see cref="IntervieweeHoldings.OccurredEvents"/>). The engine produces no event here (task 6.4).</summary>
    public sealed record EventOccurred(EventId Event) : DisclosureCondition;

    /// <summary>The person has made a statement that the identified narrative entry permitted. It identifies the prior account that a change of account follows.</summary>
    public sealed record PriorStatement(PniEntryId Entry) : DisclosureCondition;

    /// <summary>
    /// A recorded statement of the person that the identified narrative entry permitted was presented to the person (task 3.12, Owner decision 2027-01-01, contracts 3.13). Only a statement of the
    /// person's own earlier account that the Player knows and presented through the existing presentation of a statement counts. A claim of the Player, a quotation in free text, a statement of
    /// another person and a presentation to another person never do. Satisfied once, it stays satisfied, and presenting it again changes nothing.
    /// </summary>
    public sealed record PresentedStatement(PniEntryId Entry) : DisclosureCondition;

    /// <summary>A condition that cannot be evaluated. Never produced by validated content. It is always <see cref="ConditionOutcome.Unevaluable"/>.</summary>
    public sealed record Unevaluable(string Reason) : DisclosureCondition;

    public static DisclosureCondition Conjunction(params DisclosureCondition[] operands) => new AllOf([.. operands]);

    public static DisclosureCondition Alternative(params DisclosureCondition[] operands) => new AnyOf([.. operands]);

    public static DisclosureCondition Presented(EvidenceOrigin origin, CaptureAreaId? area = null) => new PresentedEvidence(origin, area);

    /// <summary>The operands of an <c>all</c> or <c>any</c>, otherwise empty.</summary>
    public ImmutableArray<DisclosureCondition> Children => this switch
    {
        AllOf a => a.Operands,
        AnyOf a => a.Operands,
        _ => [],
    };

    /// <summary>Nesting depth, counting the root as 1.</summary>
    public int Depth => 1 + (Children.IsDefaultOrEmpty ? 0 : Children.Max(c => c.Depth));

    /// <summary>The number of nodes.</summary>
    public int Nodes => 1 + (Children.IsDefaultOrEmpty ? 0 : Children.Sum(c => c.Nodes));

    /// <summary>The problems with the shape of the condition, in a fixed order. Empty when it is within the limits.</summary>
    public ImmutableArray<ConditionProblem> Problems()
    {
        var problems = new List<ConditionProblem>();
        if (Depth > MaxDepth)
        {
            problems.Add(ConditionProblem.TooDeep);
        }

        if (Nodes > MaxNodes)
        {
            problems.Add(ConditionProblem.TooLarge);
        }

        Collect(this, problems);
        return [.. problems.Distinct().Order()];

        static void Collect(DisclosureCondition node, List<ConditionProblem> into)
        {
            if (node is AllOf or AnyOf)
            {
                var operands = node.Children.IsDefault ? [] : node.Children;
                if (operands.Length < 2)
                {
                    into.Add(ConditionProblem.TooFewOperands);
                }

                if (operands.Length > MaxOperands)
                {
                    into.Add(ConditionProblem.TooManyOperands);
                }

                if (operands.Select(o => o.Canonical()).Distinct(StringComparer.Ordinal).Count() != operands.Length)
                {
                    into.Add(ConditionProblem.DuplicateOperand);
                }
            }

            foreach (var child in node.Children.IsDefault ? [] : node.Children)
            {
                Collect(child, into);
            }
        }
    }

    /// <summary>A canonical text of the condition: operands of <c>all</c> and <c>any</c> in a fixed order, so two equal conditions have the same text. Developer-facing only.</summary>
    public string Canonical()
    {
        var text = new StringBuilder();
        Write(this, text);
        return text.ToString();

        static void Write(DisclosureCondition node, StringBuilder into)
        {
            switch (node)
            {
                case PresentedEvidence p:
                    into.Append("presented(").Append(p.Origin switch
                    {
                        EvidenceOrigin.Source s => "source " + s.Id,
                        EvidenceOrigin.ArchiveEntry a => "archive " + a.Id,
                        _ => "?",
                    });
                    if (p.Area is { } area)
                    {
                        into.Append(" area ").Append(area);
                    }

                    into.Append(')');
                    break;
                case EventOccurred e:
                    into.Append("event(").Append(e.Event).Append(')');
                    break;
                case PriorStatement s:
                    into.Append("prior(").Append(s.Entry).Append(')');
                    break;
                case PresentedStatement p:
                    into.Append("presented_statement(").Append(p.Entry).Append(')');
                    break;
                case Unevaluable u:
                    into.Append("unevaluable(").Append(u.Reason).Append(')');
                    break;
                default:
                    into.Append(node is AllOf ? "all(" : "any(");
                    into.AppendJoin(',', (node.Children.IsDefault ? [] : node.Children).Select(c => c.Canonical()).Order(StringComparer.Ordinal));
                    into.Append(')');
                    break;
            }
        }
    }

    /// <summary>Every earlier account (narrative entry) that the condition mentions anywhere, in a <see cref="PriorStatement"/> or in a <see cref="PresentedStatement"/>.</summary>
    public ImmutableHashSet<PniEntryId> MentionedPriors() => this switch
    {
        PriorStatement s => [s.Entry],
        PresentedStatement s => [s.Entry],
        AllOf or AnyOf => Children.IsDefaultOrEmpty ? [] : Children.Aggregate(ImmutableHashSet<PniEntryId>.Empty, (set, o) => set.Union(o.MentionedPriors())),
        _ => [],
    };

    /// <summary>
    /// Whether the condition can be satisfied at all, given which earlier accounts can ever be stated. A prior statement needs an account that <paramref name="statable"/> contains. Everything
    /// else can be satisfied in principle (evidence can be presented, an event can occur). This is the only way two conditions of the closed language can be shown not to hold together,
    /// because the language has no negation and every form, once true, stays true.
    /// </summary>
    public bool CanBeSatisfied(IReadOnlyCollection<PniEntryId> statable) => this switch
    {
        PriorStatement s => statable.Contains(s.Entry),
        PresentedStatement s => statable.Contains(s.Entry),
        AllOf a => a.Operands.IsDefault || a.Operands.All(o => o.CanBeSatisfied(statable)),
        AnyOf a => !a.Operands.IsDefault && a.Operands.Any(o => o.CanBeSatisfied(statable)),
        Unevaluable => false,
        _ => true,
    };
}
