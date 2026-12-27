using System.Globalization;
using System.Text.RegularExpressions;

namespace VorOv;

/// <summary>Поперечное сечение воздуховода, размеры в миллиметрах.</summary>
public abstract record Section
{
    public abstract double PerimeterMm { get; }
    public abstract string Label { get; }
}

public sealed record Round(double Diameter) : Section
{
    public override double PerimeterMm => Math.PI * Diameter;
    public override string Label => $"⌀{Text.Number(Diameter)}";
}

public sealed record Rect(double A, double B) : Section
{
    public override double PerimeterMm => 2 * (A + B);
    public override string Label => $"{Text.Number(A)}×{Text.Number(B)}";
}

/// <summary>Размеры, прочитанные из наименования. Отсутствующие значения равны null.</summary>
public sealed partial record Dimensions(
    IReadOnlyList<Section> Sections,
    double? ThicknessMm,
    double? LengthMm,
    double? AngleDeg,
    double? RadiusMm,
    double? ShiftMm,
    bool HasThreeSideSize)
{
    private const string N = @"\d+(?:[.,]\d+)?";

    [GeneratedRegex(@"(?<=\d)\s*[xXхХ×*]\s*(?=\d)")]
    private static partial Regex Multiplier();

    [GeneratedRegex(@"(?:[Øø∅⌀]|\bдиаметр\p{L}*|\bдиам\.?|\b[dD]\s*=?)\s*(?=\d)", RegexOptions.IgnoreCase)]
    private static partial Regex DiameterSign();

    [GeneratedRegex($@"⌀(?<d>{N})(?:\s*[-–—/]\s*(?<d2>{N})(?![x\d.,]|\s*(?:°|град)))?|(?<a>{N})x(?<b>{N})(?<c>x{N})?")]
    private static partial Regex SectionPattern();

    [GeneratedRegex($@"(?:δ\s*=?|\bтолщин\p{{L}}*(?:\s+\p{{L}}+)?\s*=?|\b[sS]\s*=)\s*(?<v>{N})")]
    private static partial Regex Thickness();

    [GeneratedRegex($@"(?:\b[lL]\s*=|\bдлин\p{{L}}*\s*=?)\s*(?<v>{N})\s*(?<u>мм|м)?(?!\p{{L}})")]
    private static partial Regex Length();

    [GeneratedRegex($@"(?<v>{N})\s*(?:°|град)")]
    private static partial Regex Angle();

    [GeneratedRegex($@"\b[rR]\s*=?\s*(?<v>{N})")]
    private static partial Regex Radius();

    [GeneratedRegex($@"\bсмещени\p{{L}}*\s*=?\s*(?<v>{N})", RegexOptions.IgnoreCase)]
    private static partial Regex Shift();

    public static Dimensions Parse(string name)
    {
        var text = DiameterSign().Replace(Multiplier().Replace(name, "x"), "⌀");
        var sections = new List<Section>();
        var threeSides = false;

        foreach (Match m in SectionPattern().Matches(text))
        {
            if (m.Groups["d"].Success)
            {
                sections.Add(new Round(Value(m.Groups["d"])));
                if (m.Groups["d2"].Success)
                {
                    sections.Add(new Round(Value(m.Groups["d2"])));
                }
            }
            else
            {
                threeSides |= m.Groups["c"].Success;
                sections.Add(new Rect(Value(m.Groups["a"]), Value(m.Groups["b"])));
            }
        }

        var length = Length().Match(text);
        double? lengthMm = length.Success
            ? Value(length.Groups["v"]) * (length.Groups["u"].Value == "м" ? 1000 : 1)
            : null;

        return new Dimensions(
            sections,
            First(Thickness(), text),
            lengthMm,
            First(Angle(), text),
            First(Radius(), text),
            First(Shift(), text),
            threeSides);
    }

    private static double? First(Regex pattern, string text)
    {
        var m = pattern.Match(text);
        return m.Success ? Value(m.Groups["v"]) : null;
    }

    private static double Value(Group g) => double.Parse(g.Value.Replace(',', '.'), CultureInfo.InvariantCulture);
}
