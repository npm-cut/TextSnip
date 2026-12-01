using TextSnip.Core;

namespace TextSnip.Core.Tests;

public class PixelRectTests
{
    [Theory]
    [InlineData(10, 20, 110, 70)]   // dragged down and to the right
    [InlineData(110, 70, 10, 20)]   // dragged up and to the left
    [InlineData(110, 20, 10, 70)]   // dragged down and to the left
    [InlineData(10, 70, 110, 20)]   // dragged up and to the right
    public void FromPoints_gives_the_same_rectangle_for_any_drag_direction(int x1, int y1, int x2, int y2)
    {
        var rect = PixelRect.FromPoints(x1, y1, x2, y2);

        Assert.Equal(new PixelRect(10, 20, 100, 50), rect);
    }

    [Fact]
    public void Scale_converts_between_coordinate_systems()
    {
        var rect = new PixelRect(10, 20, 100, 50).Scale(1.5, 2);

        Assert.Equal(new PixelRect(15, 40, 150, 100), rect);
    }

    [Fact]
    public void ClampTo_cuts_a_selection_that_leaves_the_area()
    {
        var rect = new PixelRect(-10, 90, 50, 50).ClampTo(100, 120);

        Assert.Equal(new PixelRect(0, 90, 40, 30), rect);
    }

    [Fact]
    public void ClampTo_returns_an_empty_rectangle_when_fully_outside()
    {
        var rect = new PixelRect(200, 200, 50, 50).ClampTo(100, 100);

        Assert.Equal(0, rect.Width);
        Assert.Equal(0, rect.Height);
    }

    [Theory]
    [InlineData(3, 40, true)]
    [InlineData(40, 3, true)]
    [InlineData(8, 8, false)]
    [InlineData(100, 50, false)]
    public void IsTooSmall_detects_accidental_clicks(int width, int height, bool expected)
    {
        Assert.Equal(expected, new PixelRect(0, 0, width, height).IsTooSmall(8));
    }
}
