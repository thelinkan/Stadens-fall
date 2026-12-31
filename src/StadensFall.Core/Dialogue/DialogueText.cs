using System.Text;

namespace StadensFall.Core.Dialogue;

/// <summary>Technical bounds of question interpretation (task 3.5). They limit size and cost. None of them is a gameplay rule.</summary>
public static class InterpretationLimits
{
    /// <summary>The longest Player text that is interpreted. A longer text is refused for the Player to shorten, never cut.</summary>
    public const int MaxPlayerTextLength = 1000;

    /// <summary>The most statement or question units that one Player text may be split into.</summary>
    public const int MaxUnits = 6;

    /// <summary>The most entity or evidence references that one unit may carry.</summary>
    public const int MaxReferencesPerUnit = 8;

    /// <summary>The most entries that the interpretation context holds, including the interviewee.</summary>
    public const int MaxContextEntries = 150;

    /// <summary>How many earlier Player texts of the same interview the context may carry for follow-ups.</summary>
    public const int MaxRememberedTexts = 3;

    /// <summary>How many recently referred-to things an interview remembers for pronouns and ellipsis.</summary>
    public const int MaxFocus = 12;

    /// <summary>The longest label prefix that a record gets in the context.</summary>
    public const int MaxRecordLabelLength = 60;
}

/// <summary>
/// Plain-text helpers for checking what a model proposal cites from the Player's text. They are culture-independent and pure. Nothing here understands Swedish grammar
/// beyond one rule: a name may carry the genitive <c>s</c>.
/// </summary>
public static class DialogueText
{
    /// <summary>Lower-cases the text, keeps letters and digits and turns every run of anything else into one space. So punctuation, case and line breaks never matter.</summary>
    public static string Normalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var result = new StringBuilder(text.Length);
        var gap = false;
        foreach (var c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                if (gap && result.Length > 0)
                {
                    result.Append(' ');
                }

                gap = false;
                result.Append(char.ToLowerInvariant(c));
            }
            else
            {
                gap = true;
            }
        }

        return result.ToString();
    }

    public static string[] Tokens(string text) =>
        Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>True when two tokens are the same word or one is the genitive of the other (<c>ek</c> and <c>eks</c>).</summary>
    public static bool SameName(string a, string b) =>
        string.Equals(a, b, StringComparison.Ordinal)
        || (a.Length > 1 && b.Length == a.Length + 1 && b[^1] == 's' && b.StartsWith(a, StringComparison.Ordinal))
        || (b.Length > 1 && a.Length == b.Length + 1 && a[^1] == 's' && a.StartsWith(b, StringComparison.Ordinal));

    /// <summary>True when the mention tokens appear in the text as one unbroken run of whole words (a genitive <c>s</c> is allowed). The check for a cited name.</summary>
    public static bool CitesAsWords(string[] textTokens, string[] mentionTokens)
    {
        if (mentionTokens.Length == 0 || mentionTokens.Length > textTokens.Length)
        {
            return false;
        }

        for (var start = 0; start + mentionTokens.Length <= textTokens.Length; start++)
        {
            var all = true;
            for (var i = 0; i < mentionTokens.Length && all; i++)
            {
                all = SameName(textTokens[start + i], mentionTokens[i]);
            }

            if (all)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when every mention token is a word of the one name (a label or an alias), genitive allowed. So <c>Ragnar</c> and <c>Ragnar Eks</c> match <c>Ragnar Ek</c> and <c>Karlsson</c> does not.</summary>
    public static bool IsPartOfName(string[] mentionTokens, string name)
    {
        if (mentionTokens.Length == 0)
        {
            return false;
        }

        var nameTokens = Tokens(name);
        return mentionTokens.All(m => nameTokens.Any(n => SameName(n, m)));
    }
}
