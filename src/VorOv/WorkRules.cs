using System.Text.RegularExpressions;

namespace VorOv;

public enum ElementKind
{
    Duct,
    Elbow,
    Transition,
    Tap,
    Tee,
    Cap,
    Offset,

    /// <summary>Фасонная часть, площадь которой программа не считает.</summary>
    UnsupportedFitting,

    /// <summary>Позиция, которая переходит в ведомость с единицей и количеством из спецификации.</summary>
    Item,
}

/// <param name="Work">Начало наименования работы.</param>
public sealed record WorkRule(ElementKind Kind, string Section, string Work, Regex Pattern);

/// <summary>
/// Определение вида работы по наименованию. Выбирается правило, слово которого стоит в наименовании раньше:
/// «Решётка для клапана» относится к решёткам. При равенстве действует порядок в таблице.
/// </summary>
public static class WorkRules
{
    public const string Ducts = "Воздуховоды";
    public const string Fittings = "Фасонные части воздуховодов";
    public const string Equipment = "Оборудование";
    public const string Products = "Изделия и арматура";
    public const string Insulation = "Изоляция и огнезащита";
    public const string Materials = "Материалы";
    public const string Commissioning = "Пусконаладочные работы";

    public static readonly IReadOnlyList<string> SectionOrder =
        [Ducts, Fittings, Equipment, Products, Insulation, Materials, Commissioning];

    private static readonly WorkRule[] Rules =
    [
        Item(Ducts, "Монтаж гибкого воздуховода",
            @"\b(?:гибк|гофр)\p{L}*\s+(?:\p{L}+\s+)?воздуховод|\bвоздуховод\p{L}*\s+(?:\p{L}+\s+)?(?:гибк|гофр)"),
        Rule(ElementKind.Duct, Ducts, "Монтаж воздуховодов", @"\bвоздуховод"),

        Rule(ElementKind.Elbow, Fittings, "Монтаж фасонных частей", @"\bотвод"),
        Rule(ElementKind.Transition, Fittings, "Монтаж фасонных частей", @"\bпереход"),
        Rule(ElementKind.Tee, Fittings, "Монтаж фасонных частей", @"\bтройник"),
        Rule(ElementKind.Tap, Fittings, "Монтаж фасонных частей", @"\bврезк"),
        Rule(ElementKind.Cap, Fittings, "Монтаж фасонных частей", @"\bзаглушк"),
        Rule(ElementKind.Offset, Fittings, "Монтаж фасонных частей", @"\bутк[аи]\b"),
        Rule(ElementKind.UnsupportedFitting, Fittings, "Монтаж фасонных частей", @"\bкрестовин"),
        Item(Fittings, "Монтаж соединительных деталей", @"\bсоединени|\bниппел|\bфлан[ец]"),

        Item(Equipment, "Монтаж вентилятора", @"\bвентилятор|\bагрегат\p{L}*\s+вентиляторн"),
        Item(Equipment, "Монтаж вентиляционной установки",
            @"\b(?:приточн|вытяжн|вентиляционн)\p{L}*(?:-вытяжн\p{L}*)?\s+(?:установк|агрегат)|\bустановк\p{L}*\s+(?:приточн|вытяжн|вентиляционн)|\bкондиционер"),
        Item(Equipment, "Монтаж воздухонагревателя", @"\b(?:воздухо)?нагревател|\bкалорифер"),
        Item(Equipment, "Монтаж воздухоохладителя", @"\b(?:воздухо)?охладител"),
        Item(Equipment, "Монтаж фильтра", @"\bфильтр"),
        Item(Equipment, "Монтаж воздушной завесы", @"\bзавес"),

        Item(Products, "Монтаж клапана", @"\bклапан|\bдроссель-клапан"),
        Item(Products, "Монтаж заслонки", @"\bзаслонк"),
        Item(Products, "Монтаж решётки", @"\bреш[её]тк"),
        Item(Products, "Монтаж воздухораспределителя", @"\bдиффузор|\bплафон|\bанемостат|\bвоздухораспределител|\bсопл"),
        Item(Products, "Монтаж шумоглушителя", @"\b(?:шумо)?глушител"),
        Item(Products, "Монтаж гибкой вставки", @"\b(?:вибро)?вставк"),
        Item(Products, "Монтаж зонта", @"\bзонт(?:ы|а|ов)?\b"),
        Item(Products, "Монтаж дефлектора", @"\bдефлектор"),
        Item(Products, "Монтаж узла прохода", @"\bуз(?:ел|лы?)\s+прохода"),
        Item(Products, "Монтаж монтажного стакана", @"\bстакан"),
        Item(Products, "Монтаж сетки", @"\bсетк"),
        Item(Products, "Монтаж регулятора", @"\bрегулятор"),
        Item(Products, "Монтаж камеры статического давления", @"\bкамер\p{L}*\s+статическ"),
        Item(Products, "Монтаж люка", @"\bлюк"),
        Item(Products, "Монтаж привода", @"\b(?:электро)?привод"),

        Item(Insulation, "Устройство изоляции", @"\b\p{L}*изоляц|\bцилиндр|\bмат(?:ы|ов)?\b|\bбазальтов"),
        Item(Insulation, "Устройство огнезащиты", @"\bогнезащит"),

        Item(Materials, "Материал", @"\bкле[йя]|\bклеящ|\bгерметик|\bмастик|\bлент[аы]|\bскотч|\bкрепеж|\bкрепёж|\bкреплени|\bхомут|\bшпильк|\bанкер|\bтраверс|\bболт|\bгайк|\bшайб|\bпрофил"),

        Item(Commissioning, "Пусконаладочные работы", @"\bпусконалад|\bналадк|\bпнр\b"),
    ];

    public static WorkRule? Find(string name)
    {
        WorkRule? best = null;
        var bestIndex = int.MaxValue;
        foreach (var rule in Rules)
        {
            var match = rule.Pattern.Match(name);
            if (match.Success && match.Index < bestIndex)
            {
                best = rule;
                bestIndex = match.Index;
            }
        }

        return best;
    }

    private static WorkRule Item(string section, string work, string pattern) =>
        Rule(ElementKind.Item, section, work, pattern);

    private static WorkRule Rule(ElementKind kind, string section, string work, string pattern) =>
        new(kind, section, work, new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
}
