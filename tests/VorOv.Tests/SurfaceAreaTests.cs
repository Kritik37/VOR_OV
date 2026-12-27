namespace VorOv.Tests;

public class SurfaceAreaTests
{
    /// <summary>Площадь одного изделия, количество и ответ калькулятора, округлённый до сотых.</summary>
    public static readonly TheoryData<double, double, double> Calculator = new()
    {
        { SurfaceArea.Straight(new Round(200), 2500), 1, 1.57 },
        { SurfaceArea.Straight(new Round(500), 10000), 2, 31.42 },
        { SurfaceArea.Straight(new Rect(300, 400), 5000), 1, 7 },
        { SurfaceArea.Straight(new Rect(500, 1000), 1500), 3, 13.5 },
        { SurfaceArea.RoundElbow(160, 90), 1, 0.21 },
        { SurfaceArea.RoundElbow(250, 45), 1, 0.26 },
        { SurfaceArea.RoundElbow(315, 30), 2, 0.58 },
        { SurfaceArea.RoundElbow(500, 60), 1, 1.07 },
        { SurfaceArea.RoundElbow(200, 15), 1, 0.11 },
        { SurfaceArea.RectElbow(300, 400, 90), 1, 0.74 },
        { SurfaceArea.RectElbow(500, 1000, 45), 2, 2.37 },
        { SurfaceArea.RectElbow(600, 700, 30), 1, 0.84 },
        { SurfaceArea.RectElbow(300, 350, 15), 1, 0.22 },
        { SurfaceArea.Transition(new Round(315), new Round(200), 300), 1, 0.33 },
        { SurfaceArea.Transition(new Round(500), new Round(250), 500), 2, 1.45 },
        { SurfaceArea.Transition(new Round(250), new Rect(300, 200), 300), 1, 0.33 },
        { SurfaceArea.Transition(new Round(500), new Rect(600, 400), 400), 1, 0.87 },
        { SurfaceArea.Transition(new Rect(500, 400), new Rect(300, 250), 300), 1, 0.6 },
        { SurfaceArea.Transition(new Rect(1000, 500), new Rect(600, 400), 400), 2, 2.59 },
        { SurfaceArea.Tap(new Round(200), 100), 1, 0.06 },
        { SurfaceArea.Tap(new Round(315), 150), 2, 0.3 },
        { SurfaceArea.Tap(new Rect(300, 200), 100), 1, 0.1 },
        { SurfaceArea.Tap(new Rect(500, 400), 100), 3, 0.54 },
        { SurfaceArea.TapWithCollar(new Round(160), new Round(315), 100), 1, 0.11 },
        { SurfaceArea.TapWithCollar(new Round(250), new Round(500), 150), 2, 0.51 },
        { SurfaceArea.TapWithCollar(new Rect(300, 200), new Round(400), 100), 1, 0.27 },
        { SurfaceArea.TapWithCollar(new Rect(500, 300), new Round(630), 120), 1, 0.59 },
        { SurfaceArea.Tee(new Round(315), 415, new Round(200), 100), 1, 0.47 },
        { SurfaceArea.Tee(new Round(500), 600, new Round(500), 100), 2, 2.2 },
        { SurfaceArea.Tee(new Round(400), 500, new Rect(300, 200), 100), 1, 0.73 },
        { SurfaceArea.Tee(new Rect(600, 400), 500, new Rect(400, 300), 100), 1, 1.02 },
        { SurfaceArea.Tee(new Rect(400, 300), 500, new Rect(400, 300), 100), 2, 1.44 },
        { SurfaceArea.Tee(new Rect(600, 400), 500, new Round(315), 100), 1, 1.02 },
        { SurfaceArea.Cap(new Round(160)), 1, 0.05 },
        { SurfaceArea.Cap(new Round(315)), 2, 0.25 },
        { SurfaceArea.Cap(new Round(500)), 1, 0.27 },
        { SurfaceArea.Cap(new Rect(400, 300)), 1, 0.19 },
        { SurfaceArea.Cap(new Rect(700, 1200)), 2, 2.06 },
        { SurfaceArea.Offset(new Round(250), 300, 150), 1, 0.26 },
        { SurfaceArea.Offset(new Round(400), 500, 200), 1, 0.68 },
        { SurfaceArea.Offset(new Rect(500, 300), 400, 200), 1, 0.85 },
        { SurfaceArea.Offset(new Rect(600, 400), 300, 300), 2, 1.9 },
    };

    [Theory]
    [MemberData(nameof(Calculator))]
    public void Matches_calculator(double area, double quantity, double expected) =>
        Assert.Equal(expected, Math.Round(area * quantity, 2, MidpointRounding.AwayFromZero));

    [Fact]
    public void Transition_does_not_depend_on_direction() =>
        Assert.Equal(
            SurfaceArea.Transition(new Round(250), new Rect(300, 200), 300),
            SurfaceArea.Transition(new Rect(300, 200), new Round(250), 300));

    [Fact]
    public void Round_elbow_rejects_angle_without_formula() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SurfaceArea.RoundElbow(200, 75));
}
