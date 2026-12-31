using StadensFall.Application.Dialogue;

namespace StadensFall.TestSupport.Dialogue;

/// <summary>
/// The deterministic scripted dialogue provider of the automated tests (task 2.31, adapted to the full interface at task 3.1, requirement R36.5, design section 9 item 11).
/// It answers an exact request text with an exact authored reply and nothing else. It <b>does not demonstrate natural-language quality</b>: it understands no question,
/// has no model behind it and performs no real interpretation or wording. It only lets a test run the investigation loop without a real model, and it proves nothing
/// about interpretation, wording, grounding or latency (those belong to M02 and its evaluation corpus).
/// <para>
/// Operations. <see cref="RealiseAsync"/> looks up <see cref="RealiseRequest.Meaning"/> in the scripted replies (this is the path the M01 text harness uses, with the
/// key it always used) and returns the scripted text. <see cref="InterpretAsync"/> looks up <see cref="InterpretRequest.PlayerText"/> in the optional scripted
/// interpretations and returns the scripted model output as is. Neither operation parses or validates anything: the semantics of interpretation and wording belong to
/// tasks 3.5 and 3.10.
/// </para>
/// <para>
/// Behaviour. A request carries values only (R36.4), so the provider holds no game-state reference. A request without a scripted reply is a
/// <see cref="ProviderFailureKind.Rejected"/> failure result and never an invented answer (R36.3). A cancelled token is a <see cref="ProviderFailureKind.Cancelled"/> failure.
/// The provider keeps the requests it received, in order, so a test can assert what was asked. Nothing is random, no clock is read and no network is used.
/// </para>
/// </summary>
public sealed class ScriptedDialogueProvider : IDialogueProvider
{
    private readonly Dictionary<string, string> _replies;
    private readonly Dictionary<string, string> _interpretations;
    private readonly List<RealiseRequest> _realiseRequests = [];
    private readonly List<InterpretRequest> _interpretRequests = [];

    public ScriptedDialogueProvider(
        IEnumerable<KeyValuePair<string, string>> repliesByMeaning,
        IEnumerable<KeyValuePair<string, string>>? interpretationsByPlayerText = null)
    {
        _replies = Script(repliesByMeaning, nameof(repliesByMeaning));
        _interpretations = Script(interpretationsByPlayerText ?? [], nameof(interpretationsByPlayerText));
    }

    /// <summary>A local, non-routable placeholder endpoint and a model name that says what this is. Nothing connects to it.</summary>
    public ProviderInfo Info { get; } = new(new Uri("http://localhost/scripted"), "scripted-no-language-quality", "scripted");

    /// <summary>The realise requests received so far, oldest first. A cancelled request is not recorded.</summary>
    public IReadOnlyList<RealiseRequest> RealiseRequests => _realiseRequests;

    /// <summary>The interpret requests received so far, oldest first. A cancelled request is not recorded.</summary>
    public IReadOnlyList<InterpretRequest> InterpretRequests => _interpretRequests;

    public Task<ProviderResult<InterpretedQuestion>> InterpretAsync(InterpretRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ProviderResult<InterpretedQuestion>.Fail(ProviderFailureKind.Cancelled, "The request was cancelled."));
        }

        _interpretRequests.Add(request);
        return Task.FromResult(
            _interpretations.TryGetValue(request.PlayerText, out var output)
                ? ProviderResult<InterpretedQuestion>.Success(new InterpretedQuestion(output))
                : ProviderResult<InterpretedQuestion>.Fail(ProviderFailureKind.Rejected, "No scripted interpretation for this text."));
    }

    public Task<ProviderResult<RealisedText>> RealiseAsync(RealiseRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ProviderResult<RealisedText>.Fail(ProviderFailureKind.Cancelled, "The request was cancelled."));
        }

        _realiseRequests.Add(request);
        return Task.FromResult(
            _replies.TryGetValue(request.Meaning, out var reply)
                ? ProviderResult<RealisedText>.Success(new RealisedText(reply))
                : ProviderResult<RealisedText>.Fail(ProviderFailureKind.Rejected, "No scripted reply for this request."));
    }

    private static Dictionary<string, string> Script(IEnumerable<KeyValuePair<string, string>> entries, string parameter)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var table = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in entries)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            if (!table.TryAdd(key, value))
            {
                throw new ArgumentException($"The key '{key}' is scripted twice.", parameter);
            }
        }

        return table;
    }
}
