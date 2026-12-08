using ClassFlow.Utilities;

namespace ClassFlow.Tests;

public class ProgressColorTests
{
    [Theory]
    [InlineData(0, "rgb(255,45,45)")]    // #ff2d2d red
    [InlineData(50, "rgb(255,230,0)")]   // #ffe600 yellow
    [InlineData(100, "rgb(76,209,55)")]  // #4cd137 green
    public void ForPercent_HitsTheGradientStops(int percent, string expected)
        => Assert.Equal(expected, ProgressColor.ForPercent(percent));

    [Theory]
    [InlineData(101)]
    [InlineData(150)]
    [InlineData(1000)]
    public void ForPercent_StaysGreenOver100(int percent)
        => Assert.Equal("rgb(76,209,55)", ProgressColor.ForPercent(percent));

    [Fact]
    public void ForPercent_StaysRedBelowZero()
        => Assert.Equal("rgb(255,45,45)", ProgressColor.ForPercent(-20));

    [Fact]
    public void ForPercent_InterpolatesBetweenStops()
        => Assert.Equal("rgb(255,137,22)", ProgressColor.ForPercent(25));
}
