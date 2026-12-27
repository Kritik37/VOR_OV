using DocumentFormat.OpenXml.Packaging;
using VorOv;

const string usage = """
    Использование: vor-ov <спецификация.xlsx> <ведомость.xlsx> [настройки.json]

    Файл ведомости создаётся заново. Существующий файл не перезаписывается.
    """;

if (args.Length is < 2 or > 3)
{
    Console.Error.WriteLine(usage);
    return 1;
}

try
{
    var settings = args.Length == 3 ? Settings.Load(args[2]) : new Settings();
    var bill = BillOfWorks.Create(SpecificationReader.Read(args[0]), settings);
    BillWriter.Write(args[1], bill, settings);

    Console.WriteLine($"Строк спецификации: {bill.Rows.Count}");
    Console.WriteLine($"Позиций в ведомости: {bill.Lines.Count}");
    Console.WriteLine($"Вопросов: {bill.Questions.Count}");
    return 0;
}
catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
                              or OpenXmlPackageException or FileFormatException)
{
    Console.Error.WriteLine($"Ошибка: {e.Message}");
    return 1;
}
