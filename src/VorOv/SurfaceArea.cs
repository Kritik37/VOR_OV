namespace VorOv;

/// <summary>
/// Площадь листового металла для воздуховодов и фасонных частей по формулам общедоступного
/// калькулятора площади воздуховодов. Размеры в миллиметрах, результат в квадратных метрах.
/// Припуски, входящие в формулы, вынесены в константы.
/// </summary>
public static class SurfaceArea
{
    /// <summary>Радиус шейки прямоугольного отвода, принятый в формуле калькулятора.</summary>
    public const double ElbowNeckRadius = 125;

    private const double ElbowCollar = 100;
    private const double RoundElbowSeam = 15;
    private const double Flange = 50;
    private const double OffsetCollar = 100;
    private const double RoundTapSeam = 0.02;
    private const double RectTapSeam = 0.04;
    private const double CollarMargin = 100;
    private const double RoundToRectFactor = 2.8;

    /// <summary>Углы круглых отводов, для которых в калькуляторе задана формула.</summary>
    public static readonly IReadOnlyList<double> RoundElbowAngles = [15, 30, 45, 60, 90];

    public static double Straight(Section section, double length) =>
        SquareMetres(section.PerimeterMm * length);

    /// <summary>Сегментный круглый отвод: два стакана и, при углах 60° и 90°, два звена между ними.</summary>
    public static double RoundElbow(double diameter, double angleDeg)
    {
        if (!RoundElbowAngles.Contains(angleDeg))
        {
            throw new ArgumentOutOfRangeException(nameof(angleDeg));
        }

        var links = angleDeg >= 60 ? 2 : 0;
        var arc = Math.PI * angleDeg / 180 * diameter;
        var inner = arc / 2 / (links + 2) + RoundElbowSeam;
        var outer = arc / (2 * links + 2);
        var length = (inner + outer / 2) * 2 + links * (inner + outer);
        return SquareMetres(Math.PI * diameter * (length + ElbowCollar));
    }

    /// <summary>Прямоугольный отвод: две боковые стенки, шейка, затылок и припуск на концах.</summary>
    /// <param name="a">Размер сечения в плоскости поворота.</param>
    /// <param name="b">Размер сечения поперёк плоскости поворота.</param>
    public static double RectElbow(double a, double b, double angleDeg, double neckRadius = ElbowNeckRadius)
    {
        var angle = angleDeg * Math.PI / 180;
        var outerRadius = neckRadius + a;
        var sides = angle * (outerRadius * outerRadius - neckRadius * neckRadius);
        var neckAndBack = angle * b * (neckRadius + outerRadius);
        return SquareMetres(sides + neckAndBack + 2 * (a + b) * ElbowCollar);
    }

    public static double Transition(Section from, Section to, double length) => (from, to) switch
    {
        (Round a, Round b) => SquareMetres(
            Math.PI * (a.Diameter + b.Diameter) / 2 * Hypotenuse(length, (a.Diameter - b.Diameter) / 2)
            + (a.PerimeterMm + b.PerimeterMm) * Flange),
        (Rect a, Rect b) => SquareMetres(
            (a.A + b.A) * Hypotenuse(length, (a.B - b.B) / 2)
            + (a.B + b.B) * Hypotenuse(length, (a.A - b.A) / 2)
            + (a.PerimeterMm + b.PerimeterMm) * Flange),
        (Round a, Rect b) => RoundToRect(a, b, length),
        (Rect a, Round b) => RoundToRect(b, a, length),
        _ => throw new ArgumentException("Неизвестный вид сечения."),
    };

    /// <summary>Прямая врезка.</summary>
    public static double Tap(Section section, double length) => section switch
    {
        Round r => SquareMetres(Math.PI * (r.Diameter + RoundTapSeam) * length),
        Rect r => SquareMetres(2 * (r.A + r.B + RectTapSeam) * length),
        _ => throw new ArgumentException("Неизвестный вид сечения."),
    };

    /// <summary>Врезка с воротником в круглый воздуховод.</summary>
    public static double TapWithCollar(Section section, Round main, double length)
    {
        var collar = section switch
        {
            Round r => main.PerimeterMm / 4 * (r.Diameter + CollarMargin),
            Rect r => main.PerimeterMm / 3 * (r.A + CollarMargin),
            _ => throw new ArgumentException("Неизвестный вид сечения."),
        };
        return SquareMetres(section.PerimeterMm * length + collar);
    }

    /// <summary>Тройник. Отверстие под ответвление вычитается только из прямоугольного ствола.</summary>
    public static double Tee(Section stem, double stemLength, Section branch, double branchLength) =>
        Straight(stem, stemLength) + Straight(branch, branchLength) - (stem is Rect ? Face(branch) : 0);

    /// <summary>Заглушка: дно и отбортовка.</summary>
    public static double Cap(Section section) => Face(section) + Straight(section, Flange);

    /// <summary>Утка. У прямоугольного сечения смещение идёт вдоль второго размера.</summary>
    public static double Offset(Section section, double length, double shift) => section switch
    {
        Round r => SquareMetres(r.PerimeterMm * Hypotenuse(length, shift)),
        Rect r => SquareMetres(2 * (r.A * Hypotenuse(length, shift) + r.B * length + (r.A + r.B) * OffsetCollar)),
        _ => throw new ArgumentException("Неизвестный вид сечения."),
    };

    private static double RoundToRect(Round round, Rect rect, double length) =>
        SquareMetres(((rect.A + rect.B) * RoundToRectFactor + round.PerimeterMm) / 2 * length);

    private static double Face(Section section) => section switch
    {
        Round r => SquareMetres(Math.PI * r.Diameter * r.Diameter / 4),
        Rect r => SquareMetres(r.A * r.B),
        _ => throw new ArgumentException("Неизвестный вид сечения."),
    };

    private static double Hypotenuse(double a, double b) => Math.Sqrt(a * a + b * b);

    private static double SquareMetres(double squareMillimetres) => squareMillimetres / 1e6;
}
