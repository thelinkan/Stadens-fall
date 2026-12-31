using StadensFall.Core.Investigation;
using StadensFall.SyntheticCase;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>
/// One step of a generated command sequence for Property 12 (task 2.33). Steps are player actions (commands, queries and harness verbs) and the simulated restores of the solution
/// store. Indices refer to what exists when the step runs and an index past the end is a deliberate invalid request.
/// </summary>
internal abstract record Op;

internal sealed record InspectOp(string Source) : Op;

internal sealed record AcquireOp(string Source, AcquisitionMethod Method, string? Area) : Op;

internal sealed record ArchiveAcquireOp(string Entry) : Op;

internal sealed record ArchiveOpenOp(string Entry) : Op;

internal sealed record ArchiveSearchOp : Op;

internal sealed record NoteOp(string Text) : Op;

internal sealed record AskOp(int Question) : Op;

internal sealed record PresentRecordOp(int Index, string Person) : Op;

internal sealed record PresentStatementOp(int Index, string Person) : Op;

/// <summary>Which acquired records a submission selects. <c>Route</c> is the means and the opportunity of the definition (see <see cref="Plan"/>).</summary>
internal enum Selection
{
    None,
    All,
    KeyOnly,
    Route,
    RouteAndNoteA,
    Mask,
}

internal sealed record SubmitOp(string Suspect, Selection Select, int Mask = 0) : Op;

internal enum InvalidKind
{
    NoSuspect,
    TwoSuspects,
    UnknownRecord,
}

internal sealed record SubmitInvalidOp(InvalidKind Kind) : Op;

internal sealed record AdvanceOp(int Minutes) : Op;

/// <summary>The solution query.</summary>
internal sealed record ViewSolutionOp : Op;

/// <summary>The harness verb that prints the solution when it is available.</summary>
internal sealed record SolutionVerbOp : Op;

internal sealed record JournalVerbOp : Op;

internal sealed record StatementsVerbOp : Op;

/// <summary>Captures the unlock state of the store, as a save would.</summary>
internal sealed record CaptureOp : Op;

/// <summary>Restores a captured state (the loaded save). Nothing happens when nothing was captured.</summary>
internal sealed record RestoreSavedOp(int Index) : Op;

/// <summary>Restores the Case_Start_Backup of the store (M01 stand-in for the case-start state, deferred to tasks 4.2, 4.4 and 4.7).</summary>
internal sealed record RestoreBackupOp : Op;

/// <summary>A retry: a fresh world of the same definition, the restored case start.</summary>
internal sealed record RetryOp : Op;

/// <summary>What a definition has for the Property 12 sequences beyond the <see cref="Plan"/>: the sources that trigger the two authored feedback notes (in note order) and their texts.</summary>
internal sealed record NoteTable(string SourceA, string TextA, string SourceB, string TextB)
{
    public static NoteTable Of(string name) => name switch
    {
        "hamn" => new(
            "forhor-tore",
            "Uppgifter från ett enskilt vittne behöver styrkas av annat material.",
            "hotellkvitto",
            "En av handlingarna i underlaget talar emot slutsatsen."),
        "skog" => new(
            "forhor-arne",
            "Ett vittnesmål som står ensamt behöver styrkas av annat material.",
            "motesprotokoll",
            "En handling i underlaget pekar åt ett annat håll än slutsatsen."),
        _ => throw new ArgumentException($"There is no note table for '{name}'.", nameof(name)),
    };
}

/// <summary>Which mix of steps a generated sequence has. Both reach every kind of step. The mix only decides which are likely.</summary>
internal enum Profile
{
    /// <summary>Submissions and restores of the solution store.</summary>
    Gate,

    /// <summary>Acquisition, interviews, the archive, presentations and the views.</summary>
    Projection,
}

internal static class SequenceGenerator
{
    public static (SyntheticSpec Spec, List<Op> Ops) Generate(int seed, Profile profile)
    {
        var r = new Random(seed);
        var spec = SyntheticSpecs.All[r.Next(SyntheticSpecs.All.Count)];
        var plan = Plan.Of(spec.Name);
        var notes = NoteTable.Of(spec.Name);
        var restricted = spec.ArchiveFiles.Single(f => f.RequiredAccessId is not null).Alias;
        var gate = profile == Profile.Gate;

        AcquireOp Route() => Parse(r.Next(7) switch
        {
            0 => plan.Key,
            1 => plan.Presence,
            2 => plan.Motive,
            3 => plan.Interview,
            4 => plan.Independent,
            5 => $"photo {plan.AreaSource} {plan.Area1}",
            _ => $"photo {plan.AreaSource} {plan.Area2}",
        });

        AcquireOp Anything()
        {
            var source = spec.Sources[r.Next(spec.Sources.Count)];
            var method = (AcquisitionMethod)r.Next(3);
            var area = method == AcquisitionMethod.Photograph && r.Next(2) == 0 ? (source.Areas?.Count > 0 ? source.Areas[r.Next(source.Areas.Count)].Alias : "ingen-del") : null;
            if (r.Next(12) == 0)
            {
                area = plan.Area1;
            }

            return new AcquireOp(source.Alias, method, area);
        }

        string Suspect() => r.Next(4) switch
        {
            0 or 1 => plan.Right,
            2 => plan.Wrong,
            _ => spec.People[r.Next(spec.People.Count)].Alias,
        };

        string AnyPerson() => spec.People[r.Next(spec.People.Count)].Alias;
        string Entry() => r.Next(5) switch
        {
            0 => restricted,
            1 => "senare",
            _ => spec.ArchiveFiles[r.Next(spec.ArchiveFiles.Count)].Alias,
        };

        Op Submit() => r.Next(8) switch
        {
            0 => new SubmitOp(Suspect(), Selection.None),
            1 => new SubmitOp(Suspect(), Selection.All),
            2 => new SubmitOp(plan.Right, Selection.KeyOnly),
            3 or 4 => new SubmitOp(plan.Right, Selection.Route),
            5 => new SubmitOp(Suspect(), Selection.RouteAndNoteA),
            _ => new SubmitOp(Suspect(), Selection.Mask, r.Next(1 << 12)),
        };

        var table = new List<(int Weight, Func<Op> Make)>
        {
            (gate ? 22 : 18, Route),
            (gate ? 6 : 12, Anything),
            (gate ? 3 : 6, () => new AcquireOp(r.Next(2) == 0 ? notes.SourceA : notes.SourceB, AcquisitionMethod.Copy, null)),
            (gate ? 4 : 9, () => new ArchiveAcquireOp(Entry())),
            (gate ? 1 : 4, () => new ArchiveOpenOp(Entry())),
            (gate ? 1 : 3, () => new ArchiveSearchOp()),
            (gate ? 1 : 4, () => new NoteOp(r.Next(6) == 0 ? string.Empty : "Anteckning " + r.Next(100))),
            (gate ? 3 : 12, () => new AskOp(r.Next(spec.Questions.Count))),
            (gate ? 2 : 8, () => new PresentRecordOp(r.Next(1, 6), AnyPerson())),
            (gate ? 1 : 5, () => new PresentStatementOp(r.Next(1, 5), AnyPerson())),
            (gate ? 3 : 7, () => new InspectOp(spec.Sources[r.Next(spec.Sources.Count)].Alias)),
            (gate ? 24 : 11, Submit),
            (gate ? 3 : 1, () => new SubmitInvalidOp((InvalidKind)r.Next(3))),
            (1, () => new AdvanceOp(r.Next(1, 5000))),
            (gate ? 6 : 3, () => new ViewSolutionOp()),
            (gate ? 3 : 2, () => new SolutionVerbOp()),
            (gate ? 2 : 6, () => new JournalVerbOp()),
            (gate ? 2 : 6, () => new StatementsVerbOp()),
            (gate ? 6 : 2, () => new CaptureOp()),
            (gate ? 7 : 2, () => new RestoreSavedOp(r.Next(4))),
            (gate ? 6 : 2, () => new RestoreBackupOp()),
            (gate ? 2 : 1, () => new RetryOp()),
        };

        var total = table.Sum(t => t.Weight);
        var ops = new List<Op>();
        if (gate && r.Next(5) < 3)
        {
            ops.Add(Parse(plan.Key));
            ops.Add(Parse(plan.Presence));
        }

        for (var length = r.Next(gate ? 8 : 10, gate ? 26 : 32); ops.Count < length;)
        {
            var pick = r.Next(total);
            foreach (var (weight, make) in table)
            {
                if (pick < weight)
                {
                    ops.Add(make());
                    break;
                }

                pick -= weight;
            }
        }

        return (spec, ops);
    }

    /// <summary>The harness line of a <see cref="Plan"/> role (<c>photo besoksbok sida-1</c>) as an acquisition step.</summary>
    public static AcquireOp Parse(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var method = parts[0] switch
        {
            "photo" => AcquisitionMethod.Photograph,
            "copy" => AcquisitionMethod.Copy,
            "secure" => AcquisitionMethod.Secure,
            _ => throw new ArgumentException($"Unknown acquisition verb in '{line}'.", nameof(line)),
        };
        return new AcquireOp(parts[1], method, parts.Length > 2 ? parts[2] : null);
    }

    /// <summary>
    /// A deterministic script that reaches every kind of step and every kind of outcome: reading, route and note-source records, the archive (visible, restricted and later entries),
    /// all four scripted questions, presentations, a rejection, a supplementation, a wrong suspect with the full route, invalid submissions, the success, every query and every
    /// simulated restore, a retry and a second success. The teeth use it to show that each fault is detected, whatever the random seeds do.
    /// </summary>
    public static (SyntheticSpec Spec, List<Op> Ops) FullScript(string name)
    {
        var spec = SyntheticSpecs.All.Single(s => s.Name == name);
        var plan = Plan.Of(name);
        var notes = NoteTable.Of(name);
        var restricted = spec.ArchiveFiles.Single(f => f.RequiredAccessId is not null).Alias;
        List<Op> ops =
        [
            new InspectOp(plan.KeySource),
            Parse(plan.Key),
            Parse(plan.Presence),
            Parse($"photo {plan.AreaSource} {plan.Area2}"),
            new AcquireOp(notes.SourceA, AcquisitionMethod.Copy, null),
            new AcquireOp(notes.SourceB, AcquisitionMethod.Copy, null),
            new AcquireOp(plan.KeySource, AcquisitionMethod.Copy, null),
            new ArchiveSearchOp(),
            new ArchiveOpenOp("sammanfattning"),
            new ArchiveOpenOp(restricted),
            new ArchiveOpenOp("senare"),
            new ArchiveAcquireOp("sammanfattning"),
            new ArchiveAcquireOp(restricted),
            new AskOp(0),
            new AskOp(1),
            new AskOp(2),
            new AskOp(3),
            new StatementsVerbOp(),
            new PresentStatementOp(1, plan.Wrong),
            new PresentRecordOp(1, plan.Wrong),
            new PresentRecordOp(99, plan.Wrong),
            new NoteOp("Anteckning 1"),
            new NoteOp(string.Empty),
            new AdvanceOp(30),
            new ViewSolutionOp(),
            new SubmitOp(plan.Right, Selection.None),
            new SubmitOp(plan.Right, Selection.KeyOnly),
            new SubmitOp(plan.Wrong, Selection.Route),
            new SubmitOp(plan.Right, Selection.All),
            new SubmitInvalidOp(InvalidKind.NoSuspect),
            new SubmitInvalidOp(InvalidKind.TwoSuspects),
            new SubmitInvalidOp(InvalidKind.UnknownRecord),
            new SolutionVerbOp(),
            new ViewSolutionOp(),
            new JournalVerbOp(),
            new SubmitOp(plan.Right, Selection.RouteAndNoteA),
            new ViewSolutionOp(),
            new SolutionVerbOp(),
            new JournalVerbOp(),
            new StatementsVerbOp(),
            new CaptureOp(),
            new SubmitOp(plan.Right, Selection.None),
            new ViewSolutionOp(),
            new RestoreBackupOp(),
            new ViewSolutionOp(),
            new SolutionVerbOp(),
            new SubmitOp(plan.Right, Selection.KeyOnly),
            new ViewSolutionOp(),
            new RestoreSavedOp(0),
            new ViewSolutionOp(),
            new RestoreBackupOp(),
            new RetryOp(),
            new ViewSolutionOp(),
            Parse(plan.Key),
            Parse(plan.Presence),
            new SubmitOp(plan.Right, Selection.Route),
            new ViewSolutionOp(),
            new JournalVerbOp(),
        ];
        return (spec, ops);
    }
}
