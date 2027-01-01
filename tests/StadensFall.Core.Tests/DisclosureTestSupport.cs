using StadensFall.Core.Identity;
using StadensFall.Core.Information;

namespace StadensFall.Core.Tests;

/// <summary>Seed-driven helpers shared by the Property 19 and Property 2 tests (task 3.7).</summary>
internal sealed class Rng(int seed)
{
    private readonly Random _random = new(seed);

    public int Next(int max) => _random.Next(max);

    public int Next(int min, int max) => _random.Next(min, max);

    public bool Chance(int percent) => _random.Next(100) < percent;

    public T Pick<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];
}

internal static class Disclosure
{
    /// <summary>The number of propositions that the generated scenarios draw from.</summary>
    public const int PropCount = 6;

    public static readonly Reference<PersonKind> Subject = Info.Person("subject");

    public static readonly Reference<PersonKind> Other = Info.Person("other");

    public static PropositionId P(int index) => Info.Prop("d" + index);

    public static Assertion A(int proposition, bool affirms) => affirms ? Info.Yes(P(proposition)) : Info.No(P(proposition));

    public static string Text(int proposition, bool affirms) => $"test:prop/d{proposition}:{(affirms ? "Affirms" : "Denies")}";

    public static string Text(Assertion assertion) => $"{assertion.Proposition}:{assertion.Polarity}";
}
