using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using DesktopWeatherFX.Core;

namespace DesktopWeatherFX;

public sealed class OverlaySurface : FrameworkElement
{
    public WeatherEngine? Engine { get; set; }
    public OverlaySurface()
    {
        Focusable = true;
        MouseDown += HandleMouseDown;
    }

    private void HandleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (Engine is null) return;
        Point p = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Right) Engine.AddInteractiveSnowball(p);
        else if (e.ChangedButton == MouseButton.Left) Engine.AddSnowman(p);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        Engine?.Draw(dc, RenderSize);
    }
}
