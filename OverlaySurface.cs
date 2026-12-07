using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using DesktopWeatherFX.Core;

namespace DesktopWeatherFX;

public sealed class OverlaySurface : FrameworkElement
{
    public WeatherEngine? Engine { get; set; }
    public bool ForceInteraction { get; set; }

    public OverlaySurface()
    {
        Focusable = true;
        MouseDown += HandleMouseDown;
        MouseMove += HandleMouseMove;
        MouseUp += HandleMouseUp;
    }

    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
    {
        var point = hitTestParameters.HitPoint;
        if (Engine?.IsInteractivePoint(point, RenderSize, ForceInteraction) == true)
            return new PointHitTestResult(this, point);
        return null;
    }

    private void HandleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (Engine is null) return;
        Point point = e.GetPosition(this);
        bool ctrl = Keyboard.IsKeyDown(Key.LeftCtrl) || Keyboard.IsKeyDown(Key.RightCtrl);

        if (Engine.IsControlPoint(point, RenderSize) || ctrl)
        {
            Engine.PointerClick(point, RenderSize, e.ChangedButton == MouseButton.Right, ctrl);
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        if (e.ChangedButton == MouseButton.Left && Engine.BeginSnowDrag(point, RenderSize))
        {
            CaptureMouse();
            e.Handled = true;
            return;
        }

        Engine.PointerClick(point, RenderSize, e.ChangedButton == MouseButton.Right, ctrl);
        InvalidateVisual();
        e.Handled = true;
    }

    private void HandleMouseMove(object sender, MouseEventArgs e)
    {
        if (Engine is null) return;
        Point point = e.GetPosition(this);
        if (IsMouseCaptured) Engine.MoveSnowDrag(point, RenderSize);
        else Engine.PointerMove(point, RenderSize);
        InvalidateVisual();
    }

    private void HandleMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (Engine is null || e.ChangedButton != MouseButton.Left) return;
        if (IsMouseCaptured)
        {
            Engine.EndSnowDrag();
            ReleaseMouseCapture();
            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        Engine?.Draw(dc, RenderSize);
        if (ForceInteraction)
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(2, 0, 0, 0)), null, new Rect(RenderSize));
    }
}
