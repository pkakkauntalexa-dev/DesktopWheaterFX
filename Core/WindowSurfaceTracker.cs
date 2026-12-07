
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Diagnostics;

namespace DesktopWeatherFX.Core;

public readonly record struct WindowSurfaceInfo(long Handle, Rect Bounds);

public static class WindowSurfaceTracker
{
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(
        IntPtr hWnd, StringBuilder className, int maxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(
        IntPtr hWnd, out uint processId);

    private static readonly HashSet<string> IgnoredClasses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Progman",
            "WorkerW",
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "SHELLDLL_DefView"
        };

    public static IReadOnlyList<WindowSurfaceInfo> Capture(
        IntPtr ownHandle,
        Size overlaySize,
        double dpiScaleX,
        double dpiScaleY)
    {
        var found = new List<WindowSurfaceInfo>();

        var virtualScreen =
            System.Windows.Forms.SystemInformation.VirtualScreen;

        uint ownPid = (uint)Process.GetCurrentProcess().Id;

        var clip = new Rect(
            0,
            0,
            overlaySize.Width,
            overlaySize.Height);

        EnumWindowsProc callback = (hWnd, _) =>
        {
            try
            {
                if (hWnd == ownHandle)
                    return true;

                if (!IsWindowVisible(hWnd) || IsIconic(hWnd))
                    return true;

                GetWindowThreadProcessId(hWnd, out uint processId);

                if (processId == ownPid)
                    return true;

                var className = new StringBuilder(128);

                GetClassName(
                    hWnd,
                    className,
                    className.Capacity);

                if (IgnoredClasses.Contains(className.ToString()))
                    return true;

                if (!GetWindowRect(hWnd, out var native))
                    return true;

                double width = native.Right - native.Left;
                double height = native.Bottom - native.Top;

                if (width < 140 || height < 80)
                    return true;

                // Не принимаем поверхность почти всего экрана
                // за обычное окно.
                if (width >= virtualScreen.Width * 0.90 &&
                    height >= virtualScreen.Height * 0.85)
                    return true;

                // Игнорируем широкие окна, начинающиеся прямо
                // от верхней границы рабочего стола.
                // Это предотвращает ложное оседание снега сверху.
                bool touchesScreenTop =
                    native.Top <= virtualScreen.Top + 4;

                if (touchesScreenTop &&
                    width >= virtualScreen.Width * 0.35)
                    return true;

                var bounds = new Rect(
                    (native.Left - virtualScreen.Left) /
                        Math.Max(0.5, dpiScaleX),

                    (native.Top - virtualScreen.Top) /
                        Math.Max(0.5, dpiScaleY),

                    width / Math.Max(0.5, dpiScaleX),
                    height / Math.Max(0.5, dpiScaleY));

                Rect intersection = bounds;
                intersection.Intersect(clip);

                if (intersection.IsEmpty ||
                    intersection.Width < 100)
                    return true;

                found.Add(
                    new WindowSurfaceInfo(
                        hWnd.ToInt64(),
                        bounds));
            }
            catch
            {
                // Пропускаем окна, которые Windows не разрешила прочитать.
            }

            return true;
        };

        EnumWindows(callback, IntPtr.Zero);

        return found;
    }
}
