using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using DesktopWeatherFX.Core;
using DesktopWeatherFX.Models;
using Forms = System.Windows.Forms;

namespace DesktopWeatherFX;

public partial class MainWindow : Window
{
    private const int WM_HOTKEY = 0x0312;
    private const int HOTKEY_ID = 0x4A21;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_F8 = 0x77;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly AppSettings settings;
    private readonly WeatherEngine engine;
    private readonly AmbientAudio audio = new();
    private readonly DispatcherTimer frameTimer = new();
    private readonly DispatcherTimer surfaceTimer = new() { Interval = TimeSpan.FromMilliseconds(850) };
    private readonly DispatcherTimer autoTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    private Forms.NotifyIcon? tray;
    private SettingsWindow? settingsWindow;
    private HwndSource? source;
    private IntPtr hwnd;
    private bool forceInteraction;
    private DateTime lastAuto = DateTime.Now;

    public MainWindow()
    {
        InitializeComponent();
        settings = SettingsStore.Load();
        engine = new WeatherEngine(settings);
        Surface.Engine = engine;

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;

        frameTimer.Interval = TimeSpan.FromSeconds(1.0 / Math.Clamp(settings.Fps, 20, 120));
        frameTimer.Tick += (_, _) =>
        {
            engine.Update(frameTimer.Interval.TotalSeconds, new Size(ActualWidth, ActualHeight));
            audio.Update(settings.AudioEnabled, engine.IsRaining, engine.IsWindy,
                engine.IsUnderwater, settings.AudioVolume);
            Surface.InvalidateVisual();
        };

        surfaceTimer.Tick += (_, _) => RefreshWindowSurfaces();
        autoTimer.Tick += (_, _) => AutoWeatherTick();

        Loaded += (_, _) =>
        {
            CreateTray();
            RefreshWindowSurfaces();
            frameTimer.Start();
            surfaceTimer.Start();
            autoTimer.Start();
        };
        Closed += (_, _) => Cleanup();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        hwnd = new WindowInteropHelper(this).Handle;
        source = HwndSource.FromHwnd(hwnd);
        source?.AddHook(WndProc);
        RegisterHotKey(hwnd, HOTKEY_ID, MOD_NOREPEAT, VK_F8);
    }

    private IntPtr WndProc(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            forceInteraction = !forceInteraction;
            Surface.ForceInteraction = forceInteraction;
            Surface.InvalidateVisual();
            tray?.ShowBalloonTip(1200, "Desktop Weather FX",
                forceInteraction
                    ? "Режим взаимодействия включён. F8 — обычное выборочное взаимодействие."
                    : "Обычный режим: клики по эффектам и слоям, остальные проходят к окнам.",
                Forms.ToolTipIcon.Info);
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void RefreshWindowSurfaces()
    {
        try
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var surfaces = WindowSurfaceTracker.Capture(hwnd, new Size(ActualWidth, ActualHeight),
                dpi.DpiScaleX, dpi.DpiScaleY);
            engine.SyncWindowSurfaces(surfaces);
        }
        catch { }
    }

    private void CreateTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть настройки", null, (_, _) => OpenSettings());
        menu.Items.Add("Режим взаимодействия (F8)", null, (_, _) =>
        {
            forceInteraction = !forceInteraction;
            Surface.ForceInteraction = forceInteraction;
            Surface.InvalidateVisual();
        });
        menu.Items.Add("Пауза / продолжить", null, (_, _) =>
        {
            if (frameTimer.IsEnabled) frameTimer.Stop(); else frameTimer.Start();
        });
        menu.Items.Add("Переключить слив воды", null, (_, _) => { engine.ToggleWaterDrain(); Surface.InvalidateVisual(); });
        menu.Items.Add("Переключить уборку снега", null, (_, _) => { engine.ToggleSnowClearing(); Surface.InvalidateVisual(); });
        menu.Items.Add("Очистить экран", null, (_, _) =>
        {
            engine.Clear();
            foreach (var item in settings.Effects.Values) item.Enabled = false;
            SettingsStore.Save(settings);
            Surface.InvalidateVisual();
        });
        menu.Items.Add("Выход", null, (_, _) => Close());

        tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "Desktop Weather FX",
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.DoubleClick += (_, _) => OpenSettings();
    }

    private void OpenSettings()
    {
        if (settingsWindow is null || !settingsWindow.IsVisible)
        {
            settingsWindow = new SettingsWindow(engine, settings, () =>
            {
                frameTimer.Interval = TimeSpan.FromSeconds(1.0 / Math.Clamp(settings.Fps, 20, 120));
                SettingsStore.Save(settings);
                Surface.InvalidateVisual();
            });
            settingsWindow.Closed += (_, _) => settingsWindow = null;
            settingsWindow.Show();
        }
        else settingsWindow.Activate();
    }

    private void AutoWeatherTick()
    {
        if (!settings.AutoWeather || DateTime.Now - lastAuto < TimeSpan.FromMinutes(10)) return;
        string[] presets = { "winter", "spring", "summer", "autumn", "rain", "storm" };
        engine.ApplyPreset(presets[Random.Shared.Next(presets.Length)]);
        lastAuto = DateTime.Now;
        SettingsStore.Save(settings);
        Surface.InvalidateVisual();
        settingsWindow?.Refresh();
    }

    private void Cleanup()
    {
        frameTimer.Stop();
        surfaceTimer.Stop();
        autoTimer.Stop();
        if (hwnd != IntPtr.Zero) UnregisterHotKey(hwnd, HOTKEY_ID);
        source?.RemoveHook(WndProc);
        audio.Dispose();
        if (tray is not null)
        {
            tray.Visible = false;
            tray.Dispose();
        }
        SettingsStore.Save(settings);
    }
}
