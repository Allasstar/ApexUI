namespace ApexUI.Tests;

public class TooltipTests
{
    [Fact]
    public void Text_can_be_updated_and_empty_text_suppresses_overlay()
    {
        var button = new Button("Action");
        var tooltip = new Tooltip(button, "Initial") { ShowDelay = 0f };
        var (host, platform) = TestPlatform.Show(tooltip, 200, 100);
        platform.Render().Dispose();

        tooltip.Text = "Updated";
        Assert.Equal("Updated", tooltip.Text);

        platform.Move(10, 10);
        platform.Render().Dispose();
        Assert.Equal(1, host.OpenOverlayCount);

        tooltip.Text = "";
        Assert.Equal(0, host.OpenOverlayCount);

        platform.Move(150, 80);
        platform.Move(10, 10);
        Assert.Equal(0, host.OpenOverlayCount);
    }
}
