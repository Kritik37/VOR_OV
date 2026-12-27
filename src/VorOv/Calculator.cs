namespace VorOv;

/// <summary>Позиция ведомости, к которой отнесена строка спецификации.</summary>
public sealed record WorkKey(string Section, string Name, string Unit);

/// <summary>
/// Результат обработки строки: либо позиция ведомости с объёмом, либо вопрос, либо заголовок раздела.
/// </summary>
/// <param name="Basis">Как получен объём.</param>
public sealed record CalculatedRow(
    SpecificationRow Source,
    WorkKey? Work = null,
    decimal Volume = 0,
    string Basis = "",
    string? Question = null);

public sealed class Calculator(Settings settings)
{
    /// <summary>Недостающие или противоречивые данные. Текст попадает на лист «Вопросы».</summary>
    private sealed class QuestionException(string message) : Exception(message);

    public CalculatedRow Calculate(SpecificationRow row)
    {
        if (row.IsHeading)
        {
            return new CalculatedRow(row, Basis: "Заголовок раздела");
        }

        try
        {
            return CalculateWork(row);
        }
        catch (QuestionException e)
        {
            return new CalculatedRow(row, Question: e.Message);
        }
    }

    private CalculatedRow CalculateWork(SpecificationRow row)
    {
        if (row.Name == "")
        {
            throw new QuestionException("Нет наименования.");
        }

        if (row.Unit == "")
        {
            throw new QuestionException("Нет единицы измерения.");
        }

        if (!Text.TryNumber(row.Quantity, out var quantity) || quantity <= 0)
        {
            throw new QuestionException(row.Quantity == "" ? "Нет количества." : $"Неверное количество: «{row.Quantity}».");
        }

        var rule = WorkRules.Find(row.Name) ?? throw new QuestionException("Вид работы не определён по наименованию.");
        if (rule.Kind == ElementKind.Item)
        {
            return new CalculatedRow(row, new WorkKey(rule.Section, ItemName(rule, row), row.Unit), quantity,
                "Количество из спецификации");
        }

        var size = Dimensions.Parse(row.Name);
        if (size.HasThreeSideSize)
        {
            throw new QuestionException("Указаны три размера подряд, сечение неоднозначно.");
        }

        var (area, basis) = Area(rule.Kind, row, size, quantity);
        return new CalculatedRow(row, new WorkKey(rule.Section, MetalWorkName(rule, row, size), "м²"), area, basis);
    }

    private (decimal Area, string Basis) Area(ElementKind kind, SpecificationRow row, Dimensions size, decimal quantity)
    {
        if (size.Sections.Count == 0)
        {
            throw new QuestionException("Не указано сечение.");
        }

        if (row.Unit == "м²")
        {
            return (quantity, "Площадь из спецификации");
        }

        if (kind == ElementKind.Duct && row.Unit == "м")
        {
            return Multiply(SurfaceArea.Straight(Single(size), 1000), "м²/м", quantity);
        }

        if (row.Unit != "шт.")
        {
            throw new QuestionException($"Площадь нельзя посчитать для единицы «{row.Unit}».");
        }

        return Multiply(PieceArea(kind, row, size), "м²/шт.", quantity);
    }

    private double PieceArea(ElementKind kind, SpecificationRow row, Dimensions size)
    {
        switch (kind)
        {
            case ElementKind.Duct:
                return SurfaceArea.Straight(Single(size), Need(size.LengthMm, null, "длина воздуховода"));

            case ElementKind.Elbow:
                return Elbow(Single(size), size);

            case ElementKind.Transition:
            {
                var (from, to) = Pair(size, "Для перехода нужны два сечения.");
                return SurfaceArea.Transition(from, to, Need(size.LengthMm, settings.TransitionLengthMm, "длина перехода"));
            }

            case ElementKind.Tap when row.Name.Contains("воротник", StringComparison.OrdinalIgnoreCase):
            {
                const string message = "Для врезки с воротником нужны сечение врезки и диаметр воздуховода.";
                var (tap, main) = Pair(size, message);
                return SurfaceArea.TapWithCollar(tap, main as Round ?? throw new QuestionException(message),
                    Need(size.LengthMm, settings.TapLengthMm, "длина врезки"));
            }

            case ElementKind.Tap:
                return SurfaceArea.Tap(Single(size), Need(size.LengthMm, settings.TapLengthMm, "длина врезки"));

            case ElementKind.Tee:
            {
                var (stem, branch) = StemAndBranch(size);
                var end = Need(null, settings.TeeEndLengthMm, "прямой участок ствола тройника");
                var alongStem = branch is Rect rect ? rect.A : ((Round)branch).Diameter;
                return SurfaceArea.Tee(stem, size.LengthMm ?? alongStem + 2 * end, branch,
                    Need(null, settings.TeeBranchLengthMm, "длина ответвления тройника"));
            }

            case ElementKind.Cap:
                return SurfaceArea.Cap(Single(size));

            case ElementKind.Offset:
                return SurfaceArea.Offset(Single(size), Need(size.LengthMm, null, "длина утки"),
                    Need(size.ShiftMm, null, "смещение утки"));

            default:
                throw new QuestionException("Для этой фасонной части нет формулы площади.");
        }
    }

    private static double Elbow(Section section, Dimensions size)
    {
        var angle = Need(size.AngleDeg, null, "угол отвода");
        if (section is Rect rect)
        {
            return SurfaceArea.RectElbow(rect.A, rect.B, angle, size.RadiusMm ?? SurfaceArea.ElbowNeckRadius);
        }

        if (size.RadiusMm is not null)
        {
            throw new QuestionException("Формула круглого отвода не учитывает указанный радиус.");
        }

        return SurfaceArea.RoundElbowAngles.Contains(angle)
            ? SurfaceArea.RoundElbow(((Round)section).Diameter, angle)
            : throw new QuestionException($"Для круглого отвода с углом {Text.Number(angle)}° нет формулы площади.");
    }

    private static (decimal, string) Multiply(double unitArea, string unit, decimal quantity) =>
        ((decimal)unitArea * quantity, $"{Text.Number(unitArea)} {unit} × {Text.Number((double)quantity)}");

    private static double Need(double? fromName, double? fromSettings, string what) =>
        (fromName ?? fromSettings) is { } value
            ? value > 0 ? value : throw new QuestionException($"Неверное значение: {what}.")
            : throw new QuestionException($"Не задано: {what}.");

    /// <summary>Единственное сечение. Одинаковые сечения обоих торцов считаются одним.</summary>
    private static Section Single(Dimensions size) =>
        size.Sections.Distinct().Count() == 1
            ? size.Sections[0]
            : throw new QuestionException("Указаны разные сечения, нужно одно.");

    private static (Section, Section) Pair(Dimensions size, string message) =>
        size.Sections.Count == 2 ? (size.Sections[0], size.Sections[1]) : throw new QuestionException(message);

    /// <summary>
    /// Ствол и ответвление тройника. Если указаны сечения трёх торцов, ствол образуют два одинаковых,
    /// а ответвление другой формы или не больше ствола.
    /// </summary>
    private static (Section Stem, Section Branch) StemAndBranch(Dimensions size)
    {
        const string message = "Для тройника нужны сечения ствола и ответвления.";
        if (size.Sections.Count != 3)
        {
            return Pair(size, message);
        }

        var stem = size.Sections.GroupBy(s => s).FirstOrDefault(g => g.Count() > 1)?.Key
            ?? throw new QuestionException("Ствол тройника переменного сечения, для него нет формулы площади.");
        var branch = size.Sections.FirstOrDefault(s => s != stem) ?? stem;
        return branch.GetType() != stem.GetType() || branch.PerimeterMm <= stem.PerimeterMm
            ? (stem, branch)
            : throw new QuestionException("Ответвление тройника больше ствола, проверьте сечения.");
    }

    private static string ItemName(WorkRule rule, SpecificationRow row)
    {
        var name = $"{rule.Work}: {row.Name}";
        foreach (var part in new[] { row.Mark, row.Manufacturer })
        {
            if (part != "" && !name.Contains(part, StringComparison.OrdinalIgnoreCase))
            {
                name += $", {part}";
            }
        }

        return name;
    }

    private string MetalWorkName(WorkRule rule, SpecificationRow row, Dimensions size)
    {
        var thickness = size.ThicknessMm is { } t ? $"δ={Text.Number(t)} мм" : "толщина не указана";
        return $"{rule.Work} {Material(row.Name)}, {thickness}, {SizeGroup(size)}";
    }

    private static string Material(string name)
    {
        bool Has(string word) => name.Contains(word, StringComparison.OrdinalIgnoreCase);
        return Has("нерж") ? "из нержавеющей стали"
            : Has("оцинк") || Has("оц.") ? "из оцинкованной стали"
            : "(материал не указан)";
    }

    /// <summary>Группа по наибольшему периметру или, если границы не заданы, само сечение.</summary>
    private string SizeGroup(Dimensions size)
    {
        if (settings.PerimeterBandsMm.Count == 0)
        {
            return string.Join(" / ", size.Sections.Select(s => s.Label).Distinct());
        }

        var perimeter = size.Sections.Max(s => s.PerimeterMm);
        foreach (var limit in settings.PerimeterBandsMm)
        {
            if (perimeter <= limit)
            {
                return $"периметр до {Text.Number(limit)} мм";
            }
        }

        return $"периметр свыше {Text.Number(settings.PerimeterBandsMm[^1])} мм";
    }
}
