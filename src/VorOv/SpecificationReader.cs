using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace VorOv;

/// <summary>Строка спецификации с адресом в исходной книге.</summary>
public sealed record SpecificationRow(
    string Sheet,
    int Row,
    string System,
    string Name,
    string Mark,
    string Manufacturer,
    string Unit,
    string Quantity)
{
    /// <summary>В строке заполнено только наименование: это заголовок раздела.</summary>
    public bool IsHeading => Name != "" && Mark == "" && Unit == "" && Quantity == "";
}

/// <summary>
/// Читает спецификацию оборудования, изделий и материалов из xlsx. Колонки определяются по строке
/// заголовков, а без неё берутся в порядке формы 1 ГОСТ 21.110. Листы без спецификации пропускаются.
/// </summary>
public static class SpecificationReader
{
    private enum Column { Position, Name, Mark, Code, Manufacturer, Unit, Quantity, Mass, Note }

    // Масса стоит раньше единицы измерения: заголовок «Масса единицы» относится к массе.
    private static readonly (Column Column, string[] Words)[] Headers =
    [
        (Column.Mass, ["масса"]),
        (Column.Name, ["наименование"]),
        (Column.Quantity, ["количество", "кол-во", "кол."]),
        (Column.Unit, ["единица", "ед."]),
        (Column.Mark, ["тип", "марка"]),
        (Column.Code, ["код", "артикул"]),
        (Column.Manufacturer, ["завод", "изготовитель", "поставщик", "производитель"]),
        (Column.Note, ["примечан"]),
        (Column.Position, ["поз", "№"]),
    ];

    /// <summary>Порядок граф формы 1 ГОСТ 21.110.</summary>
    private static readonly Dictionary<Column, int> StandardColumns = new()
    {
        [Column.Position] = 1,
        [Column.Name] = 2,
        [Column.Mark] = 3,
        [Column.Code] = 4,
        [Column.Manufacturer] = 5,
        [Column.Unit] = 6,
        [Column.Quantity] = 7,
        [Column.Mass] = 8,
        [Column.Note] = 9,
    };

    public static List<SpecificationRow> Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var document = SpreadsheetDocument.Open(stream, false);
        var workbook = document.WorkbookPart ?? throw new InvalidDataException("В файле нет книги Excel.");
        var strings = workbook.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>()
            .Select(PlainText).ToArray() ?? [];

        var rows = new List<SpecificationRow>();
        var found = false;
        foreach (var sheet in workbook.Workbook?.Sheets?.Elements<Sheet>() ?? [])
        {
            if (sheet.Id?.Value is { } id && workbook.GetPartById(id) is WorksheetPart part)
            {
                found |= ReadSheet(part, sheet.Name?.Value ?? "", strings, rows);
            }
        }

        return found
            ? rows
            : throw new InvalidDataException(
                "Спецификация не найдена. Нужны колонки «Наименование», «Единица измерения» и «Количество» или порядок граф по ГОСТ 21.110.");
    }

    private static bool ReadSheet(WorksheetPart part, string sheet, string[] strings, List<SpecificationRow> rows)
    {
        var sheetRows = ReadRows(part, strings);
        var columns = sheetRows.Any(r => FindColumns(r.Cells) is not null) ? null
            : sheetRows.Any(r => IsStandardRow(r.Cells)) ? StandardColumns
            : [];
        if (columns is { Count: 0 })
        {
            return false;
        }

        var system = "";
        foreach (var (number, cells) in sheetRows)
        {
            if (FindColumns(cells) is { } header)
            {
                columns = header;
                continue;
            }

            // До строки заголовков идут название документа и другие надписи.
            if (columns is null || IsColumnNumbers(cells))
            {
                continue;
            }

            string Get(Column column) =>
                columns.TryGetValue(column, out var c) && cells.TryGetValue(c, out var value) ? value : "";

            if (cells.Count == 1 && (Get(Column.Position) != "" || IsSystemName(Get(Column.Name))))
            {
                system = cells.Values.Single();
                continue;
            }

            rows.Add(new SpecificationRow(sheet, number, system, Get(Column.Name), Get(Column.Mark),
                Get(Column.Manufacturer), Text.Unit(Get(Column.Unit)), Get(Column.Quantity)));
        }

        return true;
    }

    private static List<(int Number, Dictionary<int, string> Cells)> ReadRows(WorksheetPart part, string[] strings)
    {
        var rows = new List<(int, Dictionary<int, string>)>();
        var number = 0;
        foreach (var row in part.Worksheet?.Descendants<Row>() ?? [])
        {
            number = row.RowIndex is { } index ? (int)index.Value : number + 1;
            var cells = ReadCells(row, strings);
            if (cells.Count > 0)
            {
                rows.Add((number, cells));
            }
        }

        return rows;
    }

    /// <summary>Наименование, единица и числовое количество стоят в графах формы 1.</summary>
    private static bool IsStandardRow(Dictionary<int, string> cells) =>
        cells.ContainsKey(StandardColumns[Column.Name])
        && cells.TryGetValue(StandardColumns[Column.Unit], out var unit) && !Text.TryNumber(unit, out _)
        && cells.TryGetValue(StandardColumns[Column.Quantity], out var quantity) && Text.TryNumber(quantity, out _);

    private static Dictionary<Column, int>? FindColumns(Dictionary<int, string> cells)
    {
        var columns = new Dictionary<Column, int>();
        foreach (var (index, text) in cells.OrderBy(c => c.Key))
        {
            var header = Headers.FirstOrDefault(h =>
                h.Words.Any(w => text.Contains(w, StringComparison.OrdinalIgnoreCase)));
            if (header.Words is not null)
            {
                columns.TryAdd(header.Column, index);
            }
        }

        return columns.ContainsKey(Column.Name) && columns.ContainsKey(Column.Unit) && columns.ContainsKey(Column.Quantity)
            ? columns
            : null;
    }

    /// <summary>Строка с номерами граф под заголовком: 1, 2, 3…</summary>
    private static bool IsColumnNumbers(Dictionary<int, string> cells) =>
        cells.Count > 2 && cells.OrderBy(c => c.Key).Select((c, i) => c.Value == (i + 1).ToString()).All(same => same);

    private static bool IsSystemName(string text) => text.StartsWith("система", StringComparison.OrdinalIgnoreCase);

    private static Dictionary<int, string> ReadCells(Row row, string[] strings)
    {
        var cells = new Dictionary<int, string>();
        var column = 0;
        foreach (var cell in row.Elements<Cell>())
        {
            column = cell.CellReference?.Value is { } reference ? ColumnIndex(reference) : column + 1;
            var text = Text.Clean(CellText(cell, strings));
            if (text != "")
            {
                cells[column] = text;
            }
        }

        return cells;
    }

    private static string CellText(Cell cell, string[] strings)
    {
        if (cell.InlineString is { } inline)
        {
            return PlainText(inline);
        }

        var value = cell.CellValue?.Text ?? "";
        return cell.DataType?.Value == CellValues.SharedString && int.TryParse(value, out var index)
            ? strings[index]
            : value;
    }

    /// <summary>Текст ячейки без фонетических подсказок.</summary>
    private static string PlainText(RstType item) =>
        item.Text?.Text ?? string.Concat(item.Elements<Run>().Select(r => r.Text?.Text));

    private static int ColumnIndex(string reference) =>
        reference.TakeWhile(char.IsAsciiLetter).Aggregate(0, (index, c) => index * 26 + char.ToUpperInvariant(c) - 'A' + 1);
}
