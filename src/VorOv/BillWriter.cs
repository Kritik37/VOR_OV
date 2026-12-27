using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VorOv;

/// <summary>Записывает ведомость, построчный расчёт, вопросы и параметры в новую книгу xlsx.</summary>
public static class BillWriter
{
    private enum Style : uint { Text, Header, Section, Number }

    private sealed record Value(string? Text, decimal? Number = null, Style Style = Style.Text)
    {
        public static implicit operator Value(string? text) => new(text);
        public static implicit operator Value(decimal number) => new(null, number, Style.Number);
    }

    public static void Write(string path, BillOfWorks bill, Settings settings)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite);
        using var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook);
        var workbook = document.AddWorkbookPart();
        workbook.Workbook = new Workbook(new Sheets());
        workbook.AddNewPart<WorkbookStylesPart>().Stylesheet = CreateStyles();

        AddSheet(workbook, "ВОР", [6, 90, 10, 14, 50],
            ["№", "Наименование работ", "Ед. изм.", "Количество", "Строки спецификации"], BillRows(bill));
        AddSheet(workbook, "Расчёт", [18, 9, 24, 60, 24, 10, 12, 80, 10, 14, 34],
            ["Лист", "Строка", "Система", "Наименование", "Тип, марка", "Ед. изм.", "Количество",
             "Работа", "Ед. изм. работы", "Объём", "Основание"],
            bill.Rows.Select(CalculationRow));
        AddSheet(workbook, "Вопросы", [18, 9, 24, 60, 10, 12, 70],
            ["Лист", "Строка", "Система", "Наименование", "Ед. изм.", "Количество", "Вопрос"],
            bill.Questions.Select(QuestionRow));
        AddSheet(workbook, "Параметры", [70, 30], ["Параметр", "Значение"],
            settings.Describe().Select(p => new Value[] { p.Name, p.Value ?? "не задано" }));
    }

    private static IEnumerable<Value[]> BillRows(BillOfWorks bill)
    {
        var number = 0;
        foreach (var section in bill.Lines.GroupBy(l => l.Work.Section))
        {
            yield return [new Value("", Style: Style.Section), new Value(section.Key, Style: Style.Section)];
            foreach (var line in section)
            {
                yield return [(++number).ToString(CultureInfo.InvariantCulture), line.Work.Name, line.Work.Unit,
                    Round(line.Volume), Sources(line)];
            }
        }
    }

    private static Value[] CalculationRow(CalculatedRow row) =>
    [
        row.Source.Sheet, RowNumber(row), row.Source.System, row.Source.Name, row.Source.Mark, row.Source.Unit,
        Quantity(row), row.Work?.Name ?? (row.Question is null ? "" : "См. лист «Вопросы»"), row.Work?.Unit,
        row.Work is null ? "" : Round(row.Volume), row.Basis,
    ];

    private static Value[] QuestionRow(CalculatedRow row) =>
    [
        row.Source.Sheet, RowNumber(row), row.Source.System, row.Source.Name, row.Source.Unit, Quantity(row), row.Question,
    ];

    private static Value RowNumber(CalculatedRow row) => row.Source.Row.ToString(CultureInfo.InvariantCulture);

    private static Value Quantity(CalculatedRow row) =>
        Text.TryNumber(row.Source.Quantity, out var quantity) ? quantity : row.Source.Quantity;

    private static string Sources(BillLine line)
    {
        var sheets = line.Sources.GroupBy(r => r.Source.Sheet)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(r => r.Source.Row))}");
        return string.Join("; ", sheets);
    }

    private static decimal Round(decimal value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);

    private static void AddSheet(
        WorkbookPart workbook, string name, double[] widths, string[] headers, IEnumerable<Value[]> rows)
    {
        var part = workbook.AddNewPart<WorksheetPart>();
        var data = new SheetData(CreateRow(headers.Select(h => new Value(h, Style: Style.Header))));
        data.Append(rows.Select(CreateRow));

        var view = new SheetView(new Pane
        {
            VerticalSplit = 1,
            TopLeftCell = "A2",
            ActivePane = PaneValues.BottomLeft,
            State = PaneStateValues.Frozen,
        })
        { WorkbookViewId = 0 };
        var columns = widths.Select((width, i) => new Column
        {
            Min = (uint)i + 1,
            Max = (uint)i + 1,
            Width = width,
            CustomWidth = true,
        });
        part.Worksheet = new Worksheet(new SheetViews(view), new Columns(columns), data);

        var sheets = workbook.Workbook!.Sheets!;
        sheets.Append(new Sheet
        {
            Id = workbook.GetIdOfPart(part),
            SheetId = (uint)sheets.ChildElements.Count + 1,
            Name = name,
        });
    }

    private static Row CreateRow(IEnumerable<Value> values) => new(values.Select(CreateCell));

    private static Cell CreateCell(Value value)
    {
        var cell = new Cell { StyleIndex = (uint)value.Style };
        if (value.Number is { } number)
        {
            cell.CellValue = new CellValue(number);
        }
        else if (!string.IsNullOrEmpty(value.Text))
        {
            cell.DataType = CellValues.InlineString;
            cell.InlineString = new InlineString(new DocumentFormat.OpenXml.Spreadsheet.Text(value.Text) { Space = SpaceProcessingModeValues.Preserve });
        }

        return cell;
    }

    /// <summary>Порядок форматов совпадает с перечислением Style.</summary>
    private static Stylesheet CreateStyles() => new(
        new NumberingFormats(new NumberingFormat { NumberFormatId = 164, FormatCode = "#,##0.###" }),
        new Fonts(new Font(), new Font(new Bold())),
        new Fills(
            new Fill(new PatternFill { PatternType = PatternValues.None }),
            new Fill(new PatternFill { PatternType = PatternValues.Gray125 })),
        new Borders(new Border()),
        new CellStyleFormats(new CellFormat()),
        new CellFormats(
            Format(font: 0, numberFormat: 0),
            Format(font: 1, numberFormat: 0),
            Format(font: 1, numberFormat: 0),
            Format(font: 0, numberFormat: 164)));

    private static CellFormat Format(uint font, uint numberFormat) => new()
    {
        FontId = font,
        ApplyFont = true,
        NumberFormatId = numberFormat,
        ApplyNumberFormat = true,
        ApplyAlignment = true,
        Alignment = new Alignment { Vertical = VerticalAlignmentValues.Top, WrapText = true },
    };
}
