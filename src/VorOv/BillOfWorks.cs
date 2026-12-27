namespace VorOv;

/// <summary>Позиция ведомости объёмов работ.</summary>
public sealed record BillLine(WorkKey Work, decimal Volume, IReadOnlyList<CalculatedRow> Sources);

/// <summary>Ведомость: сводные позиции и построчный расчёт, из которого они получены.</summary>
public sealed class BillOfWorks
{
    public IReadOnlyList<CalculatedRow> Rows { get; }
    public IReadOnlyList<BillLine> Lines { get; }
    public IReadOnlyList<CalculatedRow> Questions { get; }

    private BillOfWorks(IReadOnlyList<CalculatedRow> rows)
    {
        Rows = rows;
        Questions = rows.Where(r => r.Question is not null).ToList();
        Lines = rows.Where(r => r.Work is not null)
            .GroupBy(r => r.Work!)
            .Select(g => new BillLine(g.Key, g.Sum(r => r.Volume), g.ToList()))
            .OrderBy(l => SectionIndex(l.Work.Section))
            .ThenBy(l => l.Work.Name, StringComparer.Ordinal)
            .ToList();
    }

    public static BillOfWorks Create(IEnumerable<SpecificationRow> specification, Settings settings)
    {
        var calculator = new Calculator(settings);
        return new BillOfWorks(specification.Select(calculator.Calculate).ToList());
    }

    private static int SectionIndex(string section) => WorkRules.SectionOrder.TakeWhile(s => s != section).Count();
}
