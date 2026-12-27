namespace VorOv.Tests;

public class CalculatorTests
{
    private static readonly Settings Full = new()
    {
        TransitionLengthMm = 300,
        TapLengthMm = 100,
        TeeBranchLengthMm = 100,
        TeeEndLengthMm = 50,
    };

    private static CalculatedRow Calculate(string name, string unit = "шт.", string quantity = "1", Settings? settings = null) =>
        new Calculator(settings ?? new Settings()).Calculate(new SpecificationRow("Лист1", 1, "", name, "", "", unit, quantity));

    [Theory]
    [InlineData("Отвод 500х300", "угол отвода")]
    [InlineData("Переход 500х300-400х200", "длина перехода")]
    [InlineData("Врезка ⌀200", "длина врезки")]
    [InlineData("Тройник ⌀315/⌀200", "прямой участок ствола тройника")]
    [InlineData("Утка ⌀200 L=300", "смещение утки")]
    [InlineData("Воздуховод ⌀200", "длина воздуховода")]
    public void Missing_size_becomes_question(string name, string expected)
    {
        var row = Calculate(name);

        Assert.Null(row.Work);
        Assert.Contains(expected, row.Question);
    }

    [Theory]
    [InlineData("Отвод 90°")]
    [InlineData("Отвод ⌀200 75°")]
    [InlineData("Отвод ⌀200 90° R=300")]
    [InlineData("Переход 500х300")]
    [InlineData("Отвод 90° 500х300-400х300")]
    [InlineData("Тройник 500х300/400х300/200х200")]
    [InlineData("Тройник 500х300/400х300/400х300")]
    [InlineData("Врезка с воротником ⌀200")]
    [InlineData("Крестовина 500х300")]
    [InlineData("Воздуховод 500х300х200")]
    [InlineData("Неизвестное изделие")]
    [InlineData("")]
    public void Unclear_row_becomes_question(string name) => Assert.NotNull(Calculate(name, settings: Full).Question);

    [Theory]
    [InlineData("м", "")]
    [InlineData("м", "0")]
    [InlineData("м", "-2")]
    [InlineData("м", "по проекту")]
    [InlineData("", "5")]
    [InlineData("кг", "5")]
    public void Bad_unit_or_quantity_becomes_question(string unit, string quantity) =>
        Assert.NotNull(Calculate("Воздуховод 500х300", unit, quantity).Question);

    [Theory]
    [InlineData("Воздуховод 500х300", "м", "12,5", 20)]
    [InlineData("Воздуховод 500х300 L=1000", "шт.", "2", 3.2)]
    [InlineData("Воздуховод 500х300", "м²", "7,5", 7.5)]
    public void Duct_area(string name, string unit, string quantity, double expected) =>
        Assert.Equal(expected, (double)Calculate(name, unit, quantity).Volume, 9);

    [Fact]
    public void Size_in_name_takes_precedence_over_settings() =>
        Assert.Equal(
            SurfaceArea.Transition(new Rect(500, 300), new Rect(400, 200), 500),
            (double)Calculate("Переход 500х300-400х200 L=500", settings: Full).Volume, 9);

    [Fact]
    public void Tee_stem_length_is_branch_plus_two_ends() =>
        Assert.Equal(
            SurfaceArea.Tee(new Rect(600, 400), 400, new Rect(300, 200), 100),
            (double)Calculate("Тройник 600х400/300х200", settings: Full).Volume, 9);

    [Theory]
    [InlineData("Отвод 90° ⌀200-⌀200", "Отвод 90° ⌀200")]
    [InlineData("Врезка 350х200-350х200", "Врезка 350х200")]
    [InlineData("Тройник 600х400-600х400-300х200", "Тройник 600х400/300х200")]
    [InlineData("Тройник 300х150-⌀200-⌀200", "Тройник ⌀200/300х150")]
    [InlineData("Тройник ⌀160-⌀160-⌀160", "Тройник ⌀160/⌀160")]
    public void Sections_of_all_ends_mean_the_same_fitting(string full, string brief)
    {
        var expected = Calculate(brief, settings: Full);

        Assert.True(expected.Volume > 0);
        Assert.Equal(expected.Volume, Calculate(full, settings: Full).Volume);
    }

    [Fact]
    public void Rect_elbow_uses_radius_from_name() =>
        Assert.Equal(
            SurfaceArea.RectElbow(500, 300, 90, 150),
            (double)Calculate("Отвод 90° 500х300 R=150").Volume, 9);

    [Fact]
    public void Missing_thickness_and_material_are_stated_in_work_name() =>
        Assert.Equal("Монтаж воздуховодов (материал не указан), толщина не указана, 500×300",
            Calculate("Воздуховод 500х300", "м").Work!.Name);

    [Theory]
    [InlineData("Воздуховод 250х250", "периметр до 1000 мм")]
    [InlineData("Воздуховод 260х250", "периметр до 2000 мм")]
    [InlineData("Воздуховод 600х500", "периметр свыше 2000 мм")]
    public void Perimeter_bands(string name, string expected) =>
        Assert.EndsWith(expected, Calculate(name, "м", settings: new Settings { PerimeterBandsMm = [1000, 2000] }).Work!.Name);

    [Theory]
    [InlineData("Решётка для клапана", "Монтаж решётки")]
    [InlineData("Клапан с электроприводом", "Монтаж клапана")]
    [InlineData("Изоляция воздуховодов", "Устройство изоляции")]
    [InlineData("Клапан горизонтальный", "Монтаж клапана")]
    [InlineData("Гибкий воздуховод ⌀125", "Монтаж гибкого воздуховода")]
    [InlineData("Установка приточно-вытяжная", "Монтаж вентиляционной установки")]
    [InlineData("Воздухонагреватель водяной", "Монтаж воздухонагревателя")]
    public void First_word_decides_work(string name, string expected) => Assert.Equal(expected, WorkRules.Find(name)?.Work);
}
