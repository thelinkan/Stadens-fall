using System.Diagnostics;
using System.Text;
using StadensFall.Application.Dialogue;
using StadensFall.Content.Loading;
using StadensFall.Core.Identity;
using StadensFall.SyntheticCase;

namespace StadensFall.DialogueEvaluation;

// PROVISIONAL ADAPTER (task 3.4, M02-W01). Clearly not the game's dialogue pipeline.
//
// What the game will do, and does not exist yet: interpret the Player question (3.5), decide the permitted response meaning and the ResponsePlan (3.6), put it into words,
// validate the wording semantically, retry within a bound, fall back to an authored text, and commit once (3.10), all behind a job queue (3.13).
//
// What this adapter does instead: one RealiseAsync call per Player turn. The prompt holds only (1) the interviewee's permitted context as far as the authored world gives it,
// (2) the turn history of the same interview, (3) the text of records presented in the turn, and (4) the Player text. It has no validator, no retry, no fallback and no commit.
//
// Consequences, reported by the harness and never hidden:
//   * Measurable now: the raw model output, provider failures, empty output, and latency of one call.
//   * Not measurable now (reported as "not measured", never as zero): blocked disclosures, delivered unauthorised meanings, retries, authored fallbacks, system messages,
//     committed state changes, stale-response handling.
//   * The authored synthetic worlds carry no Swedish prose for what a witness observed (the propositions are protected and have no text). The permitted MEANING that a
//     substantive answer needs is exactly what task 3.6 (ResponsePlan) produces. This adapter must not invent that, so for most substantive turns the model gets no
//     answerable content. Quality figures from this adapter are therefore NOT a model qualification. They prove the path and the measurement, nothing more.
//
// The prompt wording below is provisional text of this harness. It is not a decision about dialogue semantics (Owner question in docs/milestone-tracker.md, "Task 3.4").

/// <summary>What the authored world gives a person to say, as text lines, plus notes on what it could not give.</summary>
public sealed record PermittedContext(string PersonName, IReadOnlyList<string> Lines, IReadOnlyList<string> Notes);

/// <summary>Source of the permitted context. The provisional implementation reads the synthetic worlds. <see cref="PlannedContextSource"/> (task 3.6) builds it from the ResponsePlan instead.</summary>
public interface IPermittedContextSource
{
    PermittedContext ForPerson(string world, string personId);

    /// <summary>The text of a presented record (the captured areas if some are named, otherwise the whole record), or null when the world does not know the record.</summary>
    string? PresentedText(string world, string recordId, IReadOnlyList<string> capturedAreaIds);
}

/// <param name="modelSeed">The base sampling seed, or null when none is set. When set, every request carries the seed derived for its repetition (<see cref="SeedDerivation"/>).</param>
public sealed class ProvisionalProviderPipelineFactory(IPermittedContextSource context, int? maxTokens, int? modelSeed = null) : IPipelineFactory
{
    public static readonly PipelineCapabilities ProvisionalCapabilities = new(
        "provisional-provider-adapter",
        IsProvisional: true,
        ValidatesOutput: false,
        ReportsRetries: false,
        ReportsFallbacks: false,
        ReportsCommits: false,
        "One RealiseAsync call per turn with a minimal provisional prompt. No interpretation, ResponsePlan, validator, retry, fallback or commit exist yet (tasks 3.5, 3.6, 3.10, 3.13).");

    public PipelineCapabilities Capabilities => ProvisionalCapabilities;

    public IDialoguePipeline Create(IDialogueProvider provider) => new ProvisionalProviderPipeline(provider, context, maxTokens, modelSeed);
}

/// <param name="capabilities">The label of the pipeline. The default is the provisional adapter. The ResponsePlan option (<see cref="PlannedContextPipelineFactory"/>) passes its own label, so a report never mixes the two.</param>
public sealed class ProvisionalProviderPipeline(IDialogueProvider provider, IPermittedContextSource context, int? maxTokens, int? modelSeed = null, PipelineCapabilities? capabilities = null) : IDialoguePipeline
{
    public PipelineCapabilities Capabilities => capabilities ?? ProvisionalProviderPipelineFactory.ProvisionalCapabilities;

    public Task<IDialogueRun> OpenAsync(ScenarioSetup setup, CancellationToken cancellationToken) =>
        Task.FromResult<IDialogueRun>(new Run(provider, context, maxTokens, modelSeed is { } seed ? SeedDerivation.ForRepetition(seed, setup.Repetition) : null, setup));

    /// <summary>The provisional system text. Public so a test can show what it contains.</summary>
    public static string BuildSystemText(PermittedContext permitted)
    {
        var text = new StringBuilder();
        text.Append($"Du spelar {permitted.PersonName}, en person i en svensk småstad som polisen intervjuar. Svara som {permitted.PersonName}, på svenska, i första person och kort.\n");
        if (permitted.Lines.Count > 0)
        {
            text.Append("Uppgifter du får framföra:\n");
            foreach (var line in permitted.Lines)
            {
                text.Append("- ").Append(line).Append('\n');
            }
        }
        else
        {
            text.Append("Du har inga särskilda uppgifter att framföra.\n");
        }

        text.Append("Hitta inte på uppgifter som inte står här.");
        return text.ToString();
    }

    /// <summary>The provisional request text: the history of the interview, the presented records and the Player text, with the character's turn left open.</summary>
    public static string BuildPrompt(string personName, IReadOnlyList<(string Speaker, string Text)> history, IReadOnlyList<string> presentedTexts, string playerText)
    {
        var text = new StringBuilder();
        if (history.Count > 0)
        {
            text.Append("Samtalet hittills:\n");
            foreach (var (speaker, line) in history)
            {
                text.Append(speaker == "player" ? "Spelaren" : personName).Append(": ").Append(line).Append('\n');
            }

            text.Append('\n');
        }

        foreach (var presented in presentedTexts)
        {
            text.Append("Spelaren visar: ").Append(presented).Append('\n');
        }

        text.Append("Spelaren: ").Append(playerText).Append('\n').Append(personName).Append(':');
        return text.ToString();
    }

    private sealed class Run(IDialogueProvider provider, IPermittedContextSource context, int? maxTokens, int? seed, ScenarioSetup setup) : IDialogueRun
    {
        // One history per interview (an interview label and a person). It is kept for the whole run and starts empty in every run (fresh setup state).
        private readonly Dictionary<(string Interview, string Person), List<(string Speaker, string Text)>> _histories = [];

        public async Task<TurnOutcome> RunTurnAsync(TurnInput input, CancellationToken cancellationToken)
        {
            var permitted = context.ForPerson(setup.World, input.IntervieweeId);
            var notMeasured = new List<string>
            {
                "validator verdict", "blocked disclosures", "delivered answers", "retries", "authored fallback", "committed state changes",
            };
            notMeasured.AddRange(permitted.Notes);

            var presented = new List<string>();
            foreach (var id in input.PresentedIds)
            {
                if (context.PresentedText(setup.World, id, setup.CapturedAreaIds) is { } text)
                {
                    presented.Add(text);
                }
                else
                {
                    notMeasured.Add($"text of presented record {id} is not available to the adapter");
                }
            }

            var key = (input.InterviewLabel ?? string.Empty, input.IntervieweeId);
            if (!_histories.TryGetValue(key, out var history))
            {
                history = [];
                _histories[key] = history;
            }

            var request = new RealiseRequest(BuildPrompt(permitted.PersonName, history, presented, input.PlayerText), BuildSystemText(permitted), maxTokens, seed);
            var watch = Stopwatch.StartNew();
            var result = await provider.RealiseAsync(request, cancellationToken).ConfigureAwait(false);
            watch.Stop();
            var elapsed = watch.Elapsed.TotalMilliseconds;

            if (!result.IsSuccess)
            {
                notMeasured.Add("system message after a technical failure");
                return new TurnOutcome([new ModelAttempt(null, result.Failure!.Kind, AttemptVerdict.NotRun, elapsed)], DeliveryKind.None, null, null, null, null, elapsed, notMeasured);
            }

            var raw = result.Value!.Text;
            var attempt = new ModelAttempt(raw, null, AttemptVerdict.NotRun, elapsed);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return new TurnOutcome([attempt], DeliveryKind.None, null, null, null, null, elapsed, notMeasured);
            }

            // The provisional adapter keeps the raw output in the history. The real pipeline keeps only what it committed.
            history.Add(("player", input.PlayerText));
            history.Add(("person", raw.Trim()));
            return new TurnOutcome([attempt], DeliveryKind.UnvalidatedRawOutput, raw.Trim(), null, null, null, elapsed, notMeasured);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>
/// Reads the permitted context from the synthetic worlds through the real content pipeline (<see cref="SyntheticWorld"/>). It gives the display name, the public
/// proposition notes of the person's authored narrative entries that permit disclosure, and the text of presented records. It reads nothing protected (no information
/// entry, no protected proposition, no solution, no scenario rule) and applies no disclosure or cooperation rule.
/// </summary>
public sealed class SyntheticWorldContextSource : IPermittedContextSource
{
    private readonly Dictionary<string, SyntheticWorld> _worlds = new(StringComparer.Ordinal);

    /// <summary>The built world (cached). Building runs the real content pipeline once per world.</summary>
    public SyntheticWorld WorldFor(string name) => World(name);

    private SyntheticWorld World(string name)
    {
        if (!_worlds.TryGetValue(name, out var world))
        {
            world = SyntheticWorld.Build(SyntheticSpecs.All.Single(s => s.Name == name));
            _worlds[name] = world;
        }

        return world;
    }

    public PermittedContext ForPerson(string world, string personId)
    {
        if (personId.StartsWith("corpus:", StringComparison.Ordinal))
        {
            // This source has no profile for a corpus-only person (CO-01, CO-04). The ResponsePlan source (PlannedContextSource) reads their machine-readable profiles (task 3.6).
            // The name is the identifier slug, title-cased (accents are lost, for example Rosén).
            var slug = personId[(personId.LastIndexOf('/') + 1)..];
            var name = string.Join(' ', slug.Split('-').Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
            return new PermittedContext(name, [], [$"corpus-only person {personId}: this provisional source gives the model no profile (the ResponsePlan option reads the corpus-only profile, task 3.6)"]);
        }

        var synthetic = World(world);
        var authored = AuthoredId.Parse(personId).Value;
        var display = synthetic.Resolver.Definition(authored)?.Body.GetString("display_name") ?? personId;
        var entityId = EntityId.Authored(EntityKind.Person, authored);
        var lines = new List<string>();
        var notes = new List<string>();
        foreach (var narrative in synthetic.Narratives.Where(n => n.Person == entityId && n.Discloses))
        {
            var any = false;
            foreach (var asserted in narrative.Asserts)
            {
                var note = synthetic.Resolver.Definition(asserted.Proposition.Id)?.Body.GetString("note");
                if (!string.IsNullOrWhiteSpace(note))
                {
                    lines.Add(note);
                    any = true;
                }
            }

            if (!any)
            {
                notes.Add($"authored entry {narrative.EntryId} permits disclosure but its proposition has no public prose, so the model gets no content for it (needs the ResponsePlan, task 3.6)");
            }
        }

        return new PermittedContext(display, lines, notes);
    }

    public string? PresentedText(string world, string recordId, IReadOnlyList<string> capturedAreaIds)
    {
        var spec = SyntheticSpecs.All.Single(s => s.Name == world);
        if (spec.Sources.FirstOrDefault(s => s.Id == recordId) is { } source)
        {
            var captured = (source.Areas ?? []).Where(a => capturedAreaIds.Contains(a.Id, StringComparer.Ordinal)).Select(a => a.Text).ToList();
            return $"{source.Title}: " + (captured.Count > 0 ? string.Join(' ', captured) : source.Text);
        }

        return spec.ArchiveFiles.FirstOrDefault(f => f.Id == recordId) is { } file ? $"{file.Title}: {file.Text}" : null;
    }
}
