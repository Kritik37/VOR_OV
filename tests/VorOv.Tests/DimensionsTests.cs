namespace VorOv.Tests;

public class DimensionsTests
{
    [Theory]
    [InlineData("Воздуховод 500х300 δ=0,7", "500×300")]
    [InlineData("Воздуховод 500 × 300", "500×300")]
    [InlineData("Воздуховод ⌀250", "⌀250")]
    [InlineData("Воздуховод d=250", "⌀250")]
    [InlineData("Воздуховод диаметром 250 мм", "⌀250")]
    [InlineData("Переход 500х300-400х200", "500×300", "400×200")]
    [InlineData("Переход ⌀315-200", "⌀315", "⌀200")]
    [InlineData("Переход ⌀315-⌀200", "⌀315", "⌀200")]
    [InlineData("Переход ⌀315-200х300", "⌀315", "200×300")]
    [InlineData("Переход 200х300-⌀315", "200×300", "⌀315")]
    [InlineData("Отвод ⌀250-90°", "⌀250")]
    public void Reads_sections(string name, params string[] expected) =>
        Assert.Equal(expected, Dimensions.Parse(name).Sections.Select(s => s.Label));

    [Fact]
    public void Reads_other_sizes()
    {
        var size = Dimensions.Parse("Отвод 45° 500х300 R=150 δ=0,7 L=1,2 м смещение 80");

        Assert.Equal(45, size.AngleDeg);
        Assert.Equal(150, size.RadiusMm);
        Assert.Equal(0.7, size.ThicknessMm);
        Assert.Equal(1200, size.LengthMm);
        Assert.Equal(80, size.ShiftMm);
    }

    [Theory]
    [InlineData("Воздуховод толщиной 0,8 мм", 0.8)]
    [InlineData("Воздуховод толщина стенки 0.8", 0.8)]
    [InlineData("Воздуховод s=1", 1.0)]
    [InlineData("Воздуховод 500х300", null)]
    public void Reads_thickness(string name, double? expected) =>
        Assert.Equal(expected, Dimensions.Parse(name).ThicknessMm);

    [Fact]
    public void Marks_three_side_size() => Assert.True(Dimensions.Parse("Короб 500х300х200").HasThreeSideSize);
}
