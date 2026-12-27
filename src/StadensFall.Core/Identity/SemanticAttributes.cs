using StadensFall.Core.Information;
using StadensFall.Core.Time;
namespace StadensFall.Core.Identity;
// R55.8 to R55.11, design section 2 and D15. Semantic attributes are stored independently of any visual model.
// Minimal form of task 2.4. Deliberately deferred: hooking this into PersonProfile (together with the generator, task 3.x and 4.x
// tasks that create people: attaching these attributes to PersonProfile is scheduled at tasks 2.9 and 4.9), and dated presence history.
// Allowed values of colours, hairstyle and sizes are deliberately NOT defined here: the attributes are free Known<string>, Known<int>
// and Known<decimal>, and the vocabularies and ranges are content-defined (appearance catalogue, task 4.9) and validated at task 2.9.
/// <summary>
/// The semantic attributes of one person at one moment (R55.8): birth information and the other stored values. Every value is a
/// <see cref="Known{T}"/>, so "not known" is never confused with "none" or with a default. Age is not stored: it is derived from
/// <see cref="Birth"/> and the world date (R55.10, <see cref="AgeAt"/>). This record supplies objective values only; what a
/// witness says about them comes from the witness's knowledge (R11.8).
/// </summary>
public sealed record SemanticAttributes
{
    public SemanticAttributes(
        Known<CivilDate> birth,
        Known<int> heightCm,
        Known<int> weightKg,
        Known<string> eyeColour,
        Known<string> hairColour,
        Known<string> hairstyle,
        Known<decimal> shoeSize)
    {
        ArgumentNullException.ThrowIfNull(birth);
        ArgumentNullException.ThrowIfNull(heightCm);
        ArgumentNullException.ThrowIfNull(weightKg);
        ArgumentNullException.ThrowIfNull(eyeColour);
        ArgumentNullException.ThrowIfNull(hairColour);
        ArgumentNullException.ThrowIfNull(hairstyle);
        ArgumentNullException.ThrowIfNull(shoeSize);
        Birth = birth;
        HeightCm = heightCm;
        WeightKg = weightKg;
        EyeColour = eyeColour;
        HairColour = hairColour;
        Hairstyle = hairstyle;
        ShoeSize = shoeSize;
    }
    /// <summary>Birth date. Exact, approximate (around, between, described) or unknown.</summary>
    public Known<CivilDate> Birth { get; }
    public Known<int> HeightCm { get; }
    public Known<int> WeightKg { get; }
    public Known<string> EyeColour { get; }
    public Known<string> HairColour { get; }
    public Known<string> Hairstyle { get; }
    /// <summary>Shoe size (a decimal, because half sizes exist).</summary>
    public Known<decimal> ShoeSize { get; }
    /// <summary>
    /// The age in completed years on the civil date <paramref name="when"/>, derived from <see cref="Birth"/> (R55.10). A person born
    /// on 29 February has the birthday on 1 March in other years. Never invented:
    /// <list type="bullet">
    /// <item>exact birth: <c>Exact(age)</c>, or <c>Absent</c> before the birth (no age exists yet);</item>
    /// <item>birth "between" two dates: <c>Exact</c> when both ends give the same age, otherwise <c>Approximate(Between(younger, older))</c>;</item>
    /// <item>birth "around" a date: the age for that date as an approximation (<c>Around</c>);</item>
    /// <item>unknown or only described birth: <c>Unknown</c> or an approximation without a value; absent birth: <c>Absent</c>.</item>
    /// </list>
    /// When <paramref name="when"/> lies before or inside the uncertain birth range, the result is an approximation without a value.
    /// </summary>
    public Known<int> AgeAt(CivilDate when) =>
        Birth.Match(
            exact: birth => when < birth ? Known.Absent<int>() : Known.Of(CompletedYears(birth, when)),
            approximate: approximation => approximation.Form switch
            {
                ApproximationForm.Around when when < approximation.Estimate => Described("The birth date is only approximately known and may lie after the requested date."),
                ApproximationForm.Around => Known.Approximately(Approximation<int>.Around(CompletedYears(approximation.Estimate, when))),
                ApproximationForm.Between when when < approximation.Lower => Known.Absent<int>(),
                ApproximationForm.Between when when < approximation.Upper => Described("The requested date lies inside the uncertain birth range."),
                ApproximationForm.Between => BetweenAges(CompletedYears(approximation.Upper, when), CompletedYears(approximation.Lower, when)),
                _ => Described("The birth date is only described, not given."),
            },
            unknown: Known.Unknown<int>,
            absent: Known.Absent<int>);
    private static Known<int> Described(string qualifier) => Known.Approximately(Approximation<int>.Described(qualifier));
    private static Known<int> BetweenAges(int younger, int older) =>
        younger == older ? Known.Of(younger) : Known.Approximately(Approximation<int>.Between(younger, older));
    /// <summary>Completed years from <paramref name="birth"/> to <paramref name="when"/> (<paramref name="when"/> is not before <paramref name="birth"/>).</summary>
    private static int CompletedYears(CivilDate birth, CivilDate when)
    {
        var years = when.Year - birth.Year;
        return (when.Month, when.Day).CompareTo((birth.Month, birth.Day)) < 0 ? years - 1 : years;
    }
}
/// <summary>
/// The changeable semantic attributes of one person as dated histories (R55.11, design D15): height, weight, eye colour, hair
/// colour and shoe size. Birth is a single value (age is derived and needs no history), and hairstyle is not a history here
/// (R55.11 excludes it, with garments and residence, from this rule). A query for an earlier date uses the objective value valid
/// then, never the current one (R11.8). <see cref="AsOf"/> supplies objective world state only and is not a shortcut around the
/// knowledge model (R11.12).
/// </summary>
public sealed class SemanticAttributeHistories
{
    private readonly Known<CivilDate> _birth;
    private readonly Known<string> _hairstyle;
    public SemanticAttributeHistories(Known<CivilDate> birth, Known<string> hairstyle)
    {
        ArgumentNullException.ThrowIfNull(birth);
        ArgumentNullException.ThrowIfNull(hairstyle);
        _birth = birth;
        _hairstyle = hairstyle;
    }
    public History<int> HeightCm { get; } = new();
    public History<int> WeightKg { get; } = new();
    public History<string> EyeColour { get; } = new();
    public History<string> HairColour { get; } = new();
    public History<decimal> ShoeSize { get; } = new();
    /// <summary>The attributes valid at <paramref name="when"/>. A date with no covering entry gives <c>Unknown</c> for that attribute.</summary>
    public SemanticAttributes AsOf(TimeKnown when) =>
        new(_birth, HeightCm.AsOf(when), WeightKg.AsOf(when), EyeColour.AsOf(when), HairColour.AsOf(when), _hairstyle, ShoeSize.AsOf(when));
    /// <summary>The current state: <c>AsOf(now)</c>. Never the latest stored entry (R11.11).</summary>
    public SemanticAttributes Current(WorldInstant now) => AsOf(TimeKnown.Exact(now));
}
