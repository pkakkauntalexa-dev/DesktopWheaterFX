using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DesktopWeatherFX.Core;
using DesktopWeatherFX.Models;

namespace DesktopWeatherFX;

public sealed class SettingsWindow : Window
{
    private readonly WeatherEngine engine;
    private readonly AppSettings settings;
    private readonly Action changed;
    private readonly StackPanel root = new() { Margin = new Thickness(22) };
    private readonly StackPanel effectsHost = new() { Orientation = Orientation.Vertical };
    private TextBox? searchBox;

    private static readonly Brush Page = Brush("#101827");
    private static readonly Brush Card = Brush("#19263A");
    private static readonly Brush Card2 = Brush("#202F47");
    private static readonly Brush Accent = Brush("#53B7E8");
    private static readonly Brush TextMain = Brush("#F1F6FC");
    private static readonly Brush TextMuted = Brush("#9FB2C8");

    public SettingsWindow(WeatherEngine engine, AppSettings settings, Action changed)
    {
        this.engine = engine;
        this.settings = settings;
        this.changed = changed;

        Title = "Desktop Weather FX";
        Width = 820;
        Height = 900;
        MinWidth = 690;
        MinHeight = 650;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Page;
        Foreground = TextMain;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 13;
        Topmost = true;
        Build();
    }

    private static SolidColorBrush Brush(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private void Build()
    {
        root.Children.Clear();
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = root
        };
        Content = scroll;

        var hero = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(22),
            Margin = new Thickness(0, 0, 0, 16),
            Background = new LinearGradientBrush(Color.FromRgb(29, 82, 119), Color.FromRgb(26, 43, 69), 25)
        };
        var heroStack = new StackPanel();
        heroStack.Children.Add(new TextBlock
        {
            Text = "DESKTOP WEATHER FX",
            FontSize = 24, FontWeight = FontWeights.Bold, Foreground = Brushes.White
        });
        heroStack.Children.Add(new TextBlock
        {
            Text = "Погода оживает прямо на рабочем столе",
            FontSize = 14, Foreground = Brush("#D7E9F8"), Margin = new Thickness(0, 5, 0, 0)
        });
        heroStack.Children.Add(new TextBlock
        {
            Text = "F8 — временно включить полный режим взаимодействия · Клики по частицам и слоям работают выборочно",
            FontSize = 11, Foreground = Brush("#B9D3E8"), Margin = new Thickness(0, 12, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });
        hero.Child = heroStack;
        root.Children.Add(hero);

        root.Children.Add(SectionTitle("Быстрые пресеты"));
        var presetsCard = new Border { Background = Card, CornerRadius = new CornerRadius(14), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 14) };
        var presetWrap = new WrapPanel();
        AddPreset(presetWrap, "❄ Зима", "winter");
        AddPreset(presetWrap, "🌨 Метель", "blizzard");
        AddPreset(presetWrap, "🌸 Весна", "spring");
        AddPreset(presetWrap, "☀ Лето", "summer");
        AddPreset(presetWrap, "🍂 Осень", "autumn");
        AddPreset(presetWrap, "🌧 Дождь", "rain");
        AddPreset(presetWrap, "⛈ Гроза", "storm");
        AddPreset(presetWrap, "✨ Всё вместе", "mix");
        presetsCard.Child = presetWrap;
        root.Children.Add(presetsCard);

        root.Children.Add(SectionTitle("Атмосфера и производительность"));
        var globalCard = new Border { Background = Card, CornerRadius = new CornerRadius(14), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 14) };
        var globalStack = new StackPanel();
        globalStack.Children.Add(MakeSlider("Сила ветра", -5, 5, settings.Wind, v => settings.Wind = v, "штиль", "сильный ветер"));
        globalStack.Children.Add(MakeSlider("Ограничение кадров", 20, 120, settings.Fps, v => settings.Fps = (int)v, "20 FPS", "120 FPS"));

        var audioLine = new DockPanel { Margin = new Thickness(0, 10, 0, 2) };
        var audioCheck = new CheckBox
        {
            Content = "Звуки погоды",
            IsChecked = settings.AudioEnabled,
            Foreground = TextMain,
            FontWeight = FontWeights.SemiBold
        };
        audioCheck.Checked += (_, _) => { settings.AudioEnabled = true; changed(); };
        audioCheck.Unchecked += (_, _) => { settings.AudioEnabled = false; changed(); };
        DockPanel.SetDock(audioCheck, Dock.Left);
        audioLine.Children.Add(audioCheck);
        globalStack.Children.Add(audioLine);
        globalStack.Children.Add(MakeSlider("Громкость", 0, 1, settings.AudioVolume, v => settings.AudioVolume = v, "0%", "100%", true));

        var auto = new CheckBox
        {
            Content = "Автоматически менять погоду каждые 10 минут",
            IsChecked = settings.AutoWeather,
            Foreground = TextMain,
            Margin = new Thickness(0, 12, 0, 0)
        };
        auto.Checked += (_, _) => { settings.AutoWeather = true; changed(); };
        auto.Unchecked += (_, _) => { settings.AutoWeather = false; changed(); };
        globalStack.Children.Add(auto);
        globalCard.Child = globalStack;
        root.Children.Add(globalCard);

        root.Children.Add(SectionTitle("Каталог эффектов · 41 режим"));
        searchBox = new TextBox
        {
            Text = "",
            Height = 38,
            Padding = new Thickness(12, 8, 12, 8),
            Background = Card2,
            Foreground = TextMain,
            BorderBrush = Brush("#344A67"),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 10),
            ToolTip = "Поиск эффекта"
        };
        searchBox.TextChanged += (_, _) => BuildEffectGroups(searchBox.Text);
        root.Children.Add(searchBox);
        effectsHost.Children.Clear();
        root.Children.Add(effectsHost);
        BuildEffectGroups("");

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 8) };
        footer.Children.Add(MakeButton("Сохранить настройки", changed, true));
        footer.Children.Add(MakeButton("Закрыть", Close, false));
        root.Children.Add(footer);

        root.Children.Add(new TextBlock
        {
            Text = "Управление: зажми левую кнопку на снежинке или снежном слое, чтобы переместить снег. Правый клик бросает снежок. Ctrl + левый клик создаёт снеговика. В лужах курсор создаёт рябь; кнопка «Кран · слив» постепенно убирает воду, а «Сброс снега» удаляет снег. Сильное затопление визуально окрашивает и покрывает экран водяной рябью; это визуальная имитация, а не изменение пикселей других окон.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = TextMuted,
            FontSize = 11,
            Margin = new Thickness(2, 4, 2, 14)
        });
    }

    private void AddPreset(Panel panel, string label, string preset)
    {
        var button = MakeButton(label, () =>
        {
            engine.ApplyPreset(preset);
            changed();
            Refresh();
        }, settings.LastPreset == preset);
        button.Margin = new Thickness(4);
        panel.Children.Add(button);
    }

    private void BuildEffectGroups(string query)
    {
        effectsHost.Children.Clear();
        var groups = EffectCatalog.All
            .Where(x => string.IsNullOrWhiteSpace(query) ||
                        x.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        x.Group.Contains(query, StringComparison.OrdinalIgnoreCase))
            .GroupBy(x => x.Group);

        foreach (var group in groups)
        {
            var rows = new StackPanel();
            foreach (var effect in group)
            {
                var setting = settings.Effects[effect.Id];
                var grid = new Grid { Margin = new Thickness(4, 5, 4, 5) };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(245) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });

                var check = new CheckBox
                {
                    Content = effect.Name,
                    IsChecked = setting.Enabled,
                    Foreground = TextMain,
                    VerticalAlignment = VerticalAlignment.Center
                };
                check.Checked += (_, _) => { setting.Enabled = true; changed(); };
                check.Unchecked += (_, _) => { setting.Enabled = false; changed(); };

                var slider = new Slider
                {
                    Minimum = 0, Maximum = 100, Value = setting.Intensity,
                    IsEnabled = setting.Enabled, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 8, 0)
                };
                var value = new TextBlock
                {
                    Text = setting.Intensity.ToString(),
                    Foreground = TextMuted,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Right
                };
                slider.ValueChanged += (_, e) =>
                {
                    setting.Intensity = (int)e.NewValue;
                    value.Text = setting.Intensity.ToString();
                    changed();
                };
                check.Checked += (_, _) => slider.IsEnabled = true;
                check.Unchecked += (_, _) => slider.IsEnabled = false;

                Grid.SetColumn(check, 0);
                Grid.SetColumn(slider, 1);
                Grid.SetColumn(value, 2);
                grid.Children.Add(check);
                grid.Children.Add(slider);
                grid.Children.Add(value);
                rows.Children.Add(grid);
            }

            var expander = new Expander
            {
                Header = $"{group.Key}  ·  {group.Count()} эффектов",
                IsExpanded = true,
                Foreground = TextMain,
                Background = Card,
                BorderBrush = Brush("#2B405D"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 9),
                Content = rows
            };
            effectsHost.Children.Add(expander);
        }
    }

    private UIElement SectionTitle(string text) => new TextBlock
    {
        Text = text.ToUpperInvariant(),
        Foreground = Brush("#A9C1D9"),
        FontSize = 11,
        FontWeight = FontWeights.Bold,
        Margin = new Thickness(3, 2, 2, 8)
    };

    private UIElement MakeSlider(string label, double min, double max, double current,
        Action<double> set, string leftLabel, string rightLabel, bool percent = false)
    {
        var host = new StackPanel { Margin = new Thickness(0, 6, 0, 9) };
        var top = new DockPanel();
        var value = new TextBlock
        {
            Text = percent ? $"{current * 100:0}%" : current.ToString("0"),
            Foreground = Accent,
            FontWeight = FontWeights.SemiBold
        };
        DockPanel.SetDock(value, Dock.Right);
        top.Children.Add(value);
        top.Children.Add(new TextBlock { Text = label, Foreground = TextMain });
        var slider = new Slider { Minimum = min, Maximum = max, Value = current, Margin = new Thickness(0, 5, 0, 0) };
        slider.ValueChanged += (_, e) =>
        {
            set(e.NewValue);
            value.Text = percent ? $"{e.NewValue * 100:0}%" : e.NewValue.ToString("0");
            changed();
        };
        var hints = new DockPanel();
        var right = new TextBlock { Text = rightLabel, Foreground = TextMuted, FontSize = 10 };
        DockPanel.SetDock(right, Dock.Right);
        hints.Children.Add(right);
        hints.Children.Add(new TextBlock { Text = leftLabel, Foreground = TextMuted, FontSize = 10 });
        host.Children.Add(top);
        host.Children.Add(slider);
        host.Children.Add(hints);
        return host;
    }

    private Button MakeButton(string text, Action action, bool primary)
    {
        var button = new Button
        {
            Content = text,
            Padding = new Thickness(13, 8, 13, 8),
            Margin = new Thickness(4),
            Background = primary ? Accent : Card2,
            Foreground = primary ? Brush("#081522") : TextMain,
            BorderBrush = primary ? Accent : Brush("#354B68"),
            BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand,
            FontWeight = FontWeights.SemiBold
        };
        button.Click += (_, _) => action();
        return button;
    }

    public void Refresh()
    {
        Build();
        if (IsVisible) Activate();
    }
}
