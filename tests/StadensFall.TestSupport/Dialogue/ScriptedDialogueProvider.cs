using StadensFall.Application.Dialogue;

namespace StadensFall.TestSupport.Dialogue;

/// <summary>
/// The deterministic scripted dialogue provider of the automated tests (task 2.31, requirement R36.5, design section 9 item 11). It answers an exact prompt with an exact
/// authored reply and nothing else. It <b>does not demonstrate natural-language quality</b>: it understands no question, interprets nothing, realises nothing and
/// has no model behind it. It only lets a test run the investigation loop without a real model, and it proves nothing about interpretation, wording, grounding or latency
/// (those belong to M02 and its evaluation corpus).
/// <para>
/// It implements the minimal M01 contract that exists today (<see cref="IDialogueProvider.GenerateAsync"/>, the spike-level contract of task 1.5). The interpret and realise
/// operations of task 3.1 do not exist yet and are not invented here: when task 3.1 replaces the interface, this class is adapted in that task.
/// </para>
/// <para>
/// Behaviour. A request carries values only (R36.4), so the provider holds no game-state reference. A prompt that has no scripted reply is a
/// <see cref="ProviderFailureKind.Rejected"/> failure result and never an invented answer (R36.3). A cancelled token is a <see cref="ProviderFailureKind.Cancelled"/> failure.
/// The provider keeps the requests it received, in order, so a test can assert what was asked. Nothing is random, no clock is read and no network is used.
/// </para>
/// </summary>
public sealed class ScriptedDialogueProvider : IDialogueProvider
{
    private readonly Dictionary<string, string> _replies;
    private readonly List<GenerateRequest> _requests = [];

    public ScriptedDialogueProvider(IEnumerable<KeyValuePair<string, string>> repliesByPrompt)
    {
        ArgumentNullException.ThrowIfNull(repliesByPrompt);
        _replies = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (prompt, reply) in repliesByPrompt)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
            ArgumentException.ThrowIfNullOrWhiteSpace(reply);
            if (!_replies.TryAdd(prompt, reply))
            {
                throw new ArgumentException($"The prompt '{prompt}' is scripted twice.", nameof(repliesByPrompt));
            }
        }
    }

    /// <summary>A local, non-routable placeholder endpoint and a model name that says what this is. Nothing connects to it.</summary>
    public ProviderInfo Info { get; } = new(new Uri("http://localhost/scripted"), "scripted-no-language-quality");

    /// <summary>The requests received so far, oldest first.</summary>
    public IReadOnlyList<GenerateRequest> Requests => _requests;

    public Task<ProviderResult<GenerateResponse>> GenerateAsync(GenerateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(ProviderResult<GenerateResponse>.Fail(ProviderFailureKind.Cancelled, "The request was cancelled."));
        }

        _requests.Add(request);
        return Task.FromResult(
            _replies.TryGetValue(request.Prompt, out var reply)
                ? ProviderResult<GenerateResponse>.Success(new GenerateResponse(reply))
                : ProviderResult<GenerateResponse>.Fail(ProviderFailureKind.Rejected, "No scripted reply for this prompt."));
    }
}
