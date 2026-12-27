using System.Text.Json;
using System.Text.Json.Serialization;

namespace VorOv;

/// <summary>
/// Размеры, которых обычно нет в спецификации. Значений по умолчанию нет: пока параметр не задан,
/// позиции, которым он нужен, попадают на лист «Вопросы».
/// </summary>
public sealed class Settings
{
    public double? TransitionLengthMm { get; init; }
    public double? TapLengthMm { get; init; }
    public double? TeeBranchLengthMm { get; init; }

    /// <summary>Прямой участок ствола тройника с каждой стороны ответвления.</summary>
    public double? TeeEndLengthMm { get; init; }

    /// <summary>Верхние границы групп по периметру. Пустой список: отдельная позиция на каждое сечение.</summary>
    public IReadOnlyList<double> PerimeterBandsMm { get; init; } = [];

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static Settings Load(string path) => Parse(File.ReadAllText(path));

    public static Settings Parse(string json)
    {
        Settings settings;
        try
        {
            settings = JsonSerializer.Deserialize<Settings>(json, Json) ?? new Settings();
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"Ошибка в файле настроек: {e.Message}", e);
        }

        settings.Validate();
        return settings;
    }

    /// <summary>Параметры для вывода в отчёт. У незаданных параметров значение null.</summary>
    public IEnumerable<(string Name, string? Value)> Describe()
    {
        yield return ("Длина перехода, мм", Text.Number(TransitionLengthMm));
        yield return ("Длина врезки, мм", Text.Number(TapLengthMm));
        yield return ("Длина ответвления тройника, мм", Text.Number(TeeBranchLengthMm));
        yield return ("Прямой участок ствола тройника с каждой стороны ответвления, мм", Text.Number(TeeEndLengthMm));
        yield return ("Границы групп по периметру, мм",
            PerimeterBandsMm.Count == 0 ? null : string.Join("; ", PerimeterBandsMm.Select(b => Text.Number(b))));
    }

    private void Validate()
    {
        RequirePositive(TransitionLengthMm, "transitionLengthMm");
        RequirePositive(TapLengthMm, "tapLengthMm");
        RequirePositive(TeeBranchLengthMm, "teeBranchLengthMm");
        RequirePositive(TeeEndLengthMm, "teeEndLengthMm");

        if (PerimeterBandsMm is null)
        {
            throw new InvalidDataException("Настройка perimeterBandsMm: нужен список чисел.");
        }

        for (var i = 0; i < PerimeterBandsMm.Count; i++)
        {
            RequirePositive(PerimeterBandsMm[i], "perimeterBandsMm");
            if (i > 0 && PerimeterBandsMm[i] <= PerimeterBandsMm[i - 1])
            {
                throw new InvalidDataException("Настройка perimeterBandsMm: границы должны идти по возрастанию.");
            }
        }
    }

    private static void RequirePositive(double? value, string name)
    {
        if (value is <= 0)
        {
            throw new InvalidDataException($"Настройка {name}: значение должно быть больше нуля.");
        }
    }
}
