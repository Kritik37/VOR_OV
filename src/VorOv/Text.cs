using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace VorOv;

/// <summary>Общие операции с текстом и числами из ячеек.</summary>
public static partial class Text
{
    private static readonly NumberFormatInfo Russian = new() { NumberDecimalSeparator = "," };

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    public static string Clean(string? value) =>
        value is null ? "" : Spaces().Replace(value.Replace('\u200B', ' '), " ").Trim();

    [return: NotNullIfNotNull(nameof(value))]
    public static string? Number(double? value) => value?.ToString("0.###", Russian);

    /// <summary>Читает число с точкой или запятой и пробелами между разрядами.</summary>
    public static bool TryNumber(string value, out decimal number)
    {
        var compact = Spaces().Replace(value, "").Replace(',', '.');
        if (!decimal.TryParse(compact, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
        {
            return false;
        }

        number = Math.Round(number, 9);
        return true;
    }

    /// <summary>Приводит известные обозначения единиц к одному виду, остальные оставляет как есть.</summary>
    public static string Unit(string value)
    {
        var key = value.ToLowerInvariant().Replace(" ", "").Replace(".", "");
        return key switch
        {
            "м" or "пм" or "мп" or "погм" => "м",
            "м2" or "м²" or "квм" or "мкв" => "м²",
            "м3" or "м³" or "кубм" or "мкуб" => "м³",
            "шт" or "штука" or "штук" => "шт.",
            "компл" or "комплект" or "кмп" or "к-т" => "компл.",
            "кг" => "кг",
            "т" or "тн" => "т",
            "л" => "л",
            _ => value,
        };
    }
}
