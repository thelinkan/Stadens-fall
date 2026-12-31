namespace StadensFall.SyntheticCase;

/// <summary>
/// Ready-made harness scripts for the two synthetic definitions (task 2.31). They are plain text, so a test, a developer or a later task (2.32, 2.34) can replay, extend or
/// shorten them. Each definition has two scripts that solve the case along different routes, and both are deterministic.
/// <list type="bullet">
/// <item><see cref="FullInvestigation"/>: reads and preserves sources, questions people, uses the archive, submits wrongly and insufficiently, and ends in a successful submission.</item>
/// <item><see cref="AlternativeRoute"/>: reaches success through the other sufficient combination, with the contradicting document included in the submission.</item>
/// </list>
/// A script says nothing about which source matters: it is only a sequence of player actions.
/// </summary>
public static class SyntheticScripts
{
    public static string FullInvestigation(SyntheticSpec spec) => ByName(spec, HamnFull, SkogFull);

    public static string AlternativeRoute(SyntheticSpec spec) => ByName(spec, HamnAlternative, SkogAlternative);

    private static string ByName(SyntheticSpec spec, string hamn, string skog) => spec.Name switch
    {
        "hamn" => hamn,
        "skog" => skog,
        _ => throw new ArgumentException($"There is no script for the definition '{spec.Name}'.", nameof(spec)),
    };

    private const string HamnFull = """
        # Hamnstaden. r1 besöksbokens sida 1, r2 nyckeln, r3 arkivets sammanfattning, r4 förhöret med Gunnel, r5 besöksbokens sida 2, r6 hotellkvittot.
        sources
        inspect besoksbok
        inspect nyckel
        journal
        photo besoksbok sida-1
        secure nyckel
        archive-search
        archive-open intern
        archive-open senare
        archive-open sammanfattning
        archive-acquire sammanfattning
        copy forhor-gunnel
        photo besoksbok sida-2
        copy hotellkvitto
        ask gunnel Vad såg du vid Båthuset?
        ask tore Vem såg du vid Båthuset?
        ask siv Var du vid Båthuset?
        ask ragnar Var var du kvällen den 7 mars?
        ask olle Var du vid Båthuset?
        statements
        present s2 siv
        present r1 gunnel
        note Tores uppgift gäller ett avstånd i mörker.
        journal
        solution
        submit siv r1 r2
        submit ragnar r1
        submit ragnar r2
        submit ragnar r1 r2 r6
        solution
        submit ragnar r1 r2
        solution
        """;

    private const string HamnAlternative = """
        # Hamnstaden, andra vägen. r1 skuldebrevet, r2 besöksbokens sida 2, r3 förhöret med Gunnel, r4 hotellkvittot.
        copy skuldbrev
        photo besoksbok sida-2
        copy forhor-gunnel
        copy hotellkvitto
        submit ragnar r1 r2 r3 r4
        solution
        """;

    private const string SkogFull = """
        # Skogsbyn. r1 kassabokens kvartal 1, r2 stugnyckeln, r3 vägbommens logg, r4 förhöret med Britt, r5 arkivets sammanfattning, r6 mötesprotokollet, r7 förhöret med Arne.
        sources
        inspect kassabok
        inspect stugnyckel
        journal
        photo kassabok kvartal-1
        secure stugnyckel
        copy vagbomslogg
        copy forhor-britt
        archive-search
        archive-open revision
        archive-open senare
        archive-open sammanfattning
        archive-acquire sammanfattning
        copy motesprotokoll
        copy forhor-arne
        ask britt Vad såg du vid stugan?
        ask arne Vems bil stod vid stugan?
        ask karin Vad har du hört om Elin?
        ask lena Var du vid stugan?
        ask stig Var du vid stugan?
        statements
        present s2 lena
        present r1 britt
        note Arnes uppgift står ensam.
        journal
        solution
        submit lena r2 r3
        submit bo r3
        submit bo r1
        submit bo r2 r3 r6
        solution
        submit bo r2 r3
        solution
        """;

    private const string SkogAlternative = """
        # Skogsbyn, andra vägen. r1 kassabokens kvartal 1, r2 vägbommens logg, r3 förhöret med Britt, r4 mötesprotokollet.
        photo kassabok kvartal-1
        copy vagbomslogg
        copy forhor-britt
        copy motesprotokoll
        submit bo r1 r2 r3 r4
        solution
        """;
}
