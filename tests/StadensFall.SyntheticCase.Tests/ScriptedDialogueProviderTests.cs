using StadensFall.Application.Dialogue;
using StadensFall.TestSupport.Dialogue;
using Xunit;

namespace StadensFall.SyntheticCase.Tests;

/// <summary>Task 2.31 (R36.5): the scripted provider is deterministic, values-only and never invents an answer. It demonstrates no natural-language quality.</summary>
public sealed class ScriptedDialogueProviderTests
{
    private static ScriptedDialogueProvider Provider() =>
        new([new("ragnar|Var var du?", "Jag var hemma."), new("gunnel|Vad såg du?", "Jag såg en båt.")]);

    [Fact]
    public async Task The_same_prompt_always_gives_the_same_scripted_reply_and_the_requests_are_kept_in_order()
    {
        var provider = Provider();
        var first = await provider.GenerateAsync(new GenerateRequest("ragnar|Var var du?"), CancellationToken.None);
        var second = await provider.GenerateAsync(new GenerateRequest("ragnar|Var var du?"), CancellationToken.None);
        var other = await provider.GenerateAsync(new GenerateRequest("gunnel|Vad såg du?"), CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.Equal("Jag var hemma.", first.Value!.Text);
        Assert.Equal(first.Value, second.Value);
        Assert.Equal("Jag såg en båt.", other.Value!.Text);
        Assert.Equal(["ragnar|Var var du?", "ragnar|Var var du?", "gunnel|Vad såg du?"], provider.Requests.Select(r => r.Prompt));
    }

    [Fact]
    public async Task A_prompt_without_a_scripted_reply_is_a_failure_result_and_never_an_invented_answer()
    {
        var result = await Provider().GenerateAsync(new GenerateRequest("ragnar|Vem gjorde det?"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Value);
        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
    }

    [Fact]
    public async Task A_cancelled_request_is_a_cancelled_failure_and_is_not_recorded()
    {
        var provider = Provider();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var result = await provider.GenerateAsync(new GenerateRequest("ragnar|Var var du?"), cancelled.Token);

        Assert.Equal(ProviderFailureKind.Cancelled, result.Failure!.Kind);
        Assert.Empty(provider.Requests);
    }

    [Fact]
    public void A_prompt_that_is_scripted_twice_or_a_blank_reply_is_refused_and_the_provider_says_what_it_is()
    {
        Assert.Throws<ArgumentException>(() => new ScriptedDialogueProvider([new("a", "x"), new("a", "y")]));
        Assert.Throws<ArgumentException>(() => new ScriptedDialogueProvider([new("a", " ")]));
        Assert.Contains("no-language-quality", Provider().Info.ModelId, StringComparison.Ordinal);
        Assert.Equal("localhost", Provider().Info.Endpoint.Host);
    }
}
