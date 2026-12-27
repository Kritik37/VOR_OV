using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;

namespace VorOv.Tests;

public sealed class WorkbookTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("vor-ov-").FullName;

    private static string Example(string file) => Path.Combine(AppContext.BaseDirectory, "examples", file);

    private static BillOfWorks CreateBill(Settings settings) =>
        BillOfWorks.Create(SpecificationReader.Read(Example("specification.xlsx")), settings);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Every_row_is_accounted_once()
    {
        var bill = CreateBill(Settings.Load(Example("settings.json")));

        Assert.Equal(16, bill.Rows.Count);
        Assert.Equal(bill.Rows.Count, bill.Lines.Sum(l => l.Sources.Count) + bill.Questions.Count);
        Assert.Equal("Для этой фасонной части нет формулы площади.", Assert.Single(bill.Questions).Question);
    }

    [Fact]
    public void Same_works_of_different_systems_are_summed()
    {
        var line = CreateBill(new Settings()).Lines.Single(l => l.Work.Name.EndsWith("δ=0,7 мм, 500×300") && l.Work.Section == WorkRules.Ducts);

        Assert.Equal(27.2m, line.Volume);
        Assert.Equal(["Система П1", "Система В1"], line.Sources.Select(s => s.Source.System));
    }

    [Fact]
    public void Without_settings_rows_with_unknown_sizes_are_questions() =>
        Assert.Equal(4, CreateBill(new Settings()).Questions.Count);

    [Fact]
    public void Output_is_valid_workbook()
    {
        var settings = Settings.Load(Example("settings.json"));
        var path = Path.Combine(_folder, "vor.xlsx");
        BillWriter.Write(path, CreateBill(settings), settings);

        using var document = SpreadsheetDocument.Open(path, false);
        Assert.Empty(new OpenXmlValidator().Validate(document));
        Assert.Equal(["ВОР", "Расчёт", "Вопросы", "Параметры"],
            document.WorkbookPart!.Workbook!.Descendants<Sheet>().Select(s => s.Name!.Value));
    }

    [Fact]
    public void Sheet_without_header_is_read_in_standard_column_order()
    {
        var path = Path.Combine(_folder, "form1.xlsx");
        CreateWorkbook(path, ["Система П1"], ["1", "Воздуховод 500х300", "", "", "", "м", "2"]);

        var row = Assert.Single(SpecificationReader.Read(path));

        Assert.Equal(("Система П1", "Воздуховод 500х300", "м", "2"), (row.System, row.Name, row.Unit, row.Quantity));
        Assert.Equal(2, row.Row);
    }

    [Fact]
    public void Workbook_without_specification_is_rejected()
    {
        var path = Path.Combine(_folder, "other.xlsx");
        CreateWorkbook(path, ["Просто текст"], ["и ещё", "один"]);

        Assert.Throws<InvalidDataException>(() => SpecificationReader.Read(path));
    }

    private static void CreateWorkbook(string path, params string[][] rows)
    {
        using var document = SpreadsheetDocument.Create(path, DocumentFormat.OpenXml.SpreadsheetDocumentType.Workbook);
        var workbook = document.AddWorkbookPart();
        var part = workbook.AddNewPart<WorksheetPart>();
        part.Worksheet = new Worksheet(new SheetData(rows.Select(row => new Row(row.Select(text =>
            new Cell(new CellValue(text)) { DataType = CellValues.String })))));
        workbook.Workbook = new Workbook(new Sheets(
            new Sheet { Id = workbook.GetIdOfPart(part), SheetId = 1, Name = "Лист1" }));
    }

    [Fact]
    public void Existing_file_is_not_overwritten()
    {
        var path = Path.Combine(_folder, "vor.xlsx");
        File.WriteAllText(path, "данные");

        Assert.Throws<IOException>(() => BillWriter.Write(path, CreateBill(new Settings()), new Settings()));
        Assert.Equal("данные", File.ReadAllText(path));
    }

    [Theory]
    [InlineData("""{ "tapLength": 100 }""")]
    [InlineData("""{ "tapLengthMm": 0 }""")]
    [InlineData("""{ "perimeterBandsMm": [2000, 1000] }""")]
    [InlineData("""{ "perimeterBandsMm": null }""")]
    public void Bad_settings_are_rejected(string json) => Assert.Throws<InvalidDataException>(() => Settings.Parse(json));
}
