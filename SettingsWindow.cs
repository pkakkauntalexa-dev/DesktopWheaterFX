using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DesktopWeatherFX.Core;
using DesktopWeatherFX.Models;

namespace DesktopWeatherFX;

public sealed class SettingsWindow : Window
{
    private readonly WeatherEngine engine;
    private readonly AppSettings settings;
    private readonly Action changed;
    private readonly StackPanel root = new() { Margin = new Thickness(16) };

    public SettingsWindow(WeatherEngine engine, AppSettings settings, Action changed)
    {
        this.engine=engine; this.settings=settings; this.changed=changed;
        Title="Desktop Weather FX — настройки";
        Width=680; Height=820; MinWidth=620; MinHeight=600;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=new SolidColorBrush(Color.FromRgb(23,28,38));
        Foreground=Brushes.White;
        Topmost=true;
        Build();
    }

    private void Build()
    {
        root.Children.Clear();
        var scroll = new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto, Content=root };
        Content=scroll;
        root.Children.Add(new TextBlock { Text="DESKTOP WEATHER FX", FontSize=22, FontWeight=FontWeights.Bold, Margin=new Thickness(0,0,0,6) });
        root.Children.Add(new TextBlock { Text="Погодные эффекты рабочего стола · F8 — переключение кликов", Foreground=Brushes.LightGray, Margin=new Thickness(0,0,0,14) });

        var presets = new ComboBox { Width=220, Margin=new Thickness(0,0,8,0) };
        var presetMap = new Dictionary<string,string> {
            ["Зима"]="winter",["Метель"]="blizzard",["Весна"]="spring",["Лето"]="summer",
            ["Осень"]="autumn",["Дождь"]="rain",["Гроза"]="storm",["Смешать всё"]="mix"
        };
        foreach(var label in presetMap.Keys) presets.Items.Add(label);
        presets.SelectedItem=presetMap.FirstOrDefault(x=>x.Value==settings.LastPreset).Key ?? "Зима";
        var applyPreset = Button("Применить пресет", () => {
            if(presets.SelectedItem is string name) engine.ApplyPreset(presetMap[name]);
            Refresh(); changed();
        });
        var presetRow = new StackPanel { Orientation=Orientation.Horizontal };
        presetRow.Children.Add(presets); presetRow.Children.Add(applyPreset);
        root.Children.Add(presetRow);

        root.Children.Add(MakeSlider("Общая сила ветра", -5, 5, settings.Wind, v => settings.Wind=v));
        root.Children.Add(MakeSlider("Ограничение FPS", 20, 120, settings.Fps, v => settings.Fps=(int)v));
        var auto = new CheckBox { Content="Автоматически менять погоду каждые 10 минут", IsChecked=settings.AutoWeather, Margin=new Thickness(0,8,0,14), Foreground=Brushes.White };
        auto.Checked += (_,_) => { settings.AutoWeather=true; changed(); };
        auto.Unchecked += (_,_) => { settings.AutoWeather=false; changed(); };
        root.Children.Add(auto);

        foreach(var group in EffectCatalog.All.GroupBy(x=>x.Group))
        {
            var panel = new StackPanel { Margin=new Thickness(8,4,8,8) };
            foreach(var def in group)
            {
                var setting=settings.Effects[def.Id];
                var row=new Grid { Margin=new Thickness(0,3,0,3) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(250) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(48) });
                var check=new CheckBox { Content=def.Name, IsChecked=setting.Enabled, VerticalAlignment=VerticalAlignment.Center, Foreground=Brushes.White };
                check.Checked += (_,_) => { setting.Enabled=true; changed(); };
                check.Unchecked += (_,_) => { setting.Enabled=false; changed(); };
                var slider=new Slider { Minimum=0, Maximum=100, Value=setting.Intensity, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(8,0,8,0), IsEnabled=setting.Enabled };
                var value=new TextBlock { Text=setting.Intensity.ToString(), VerticalAlignment=VerticalAlignment.Center, Foreground=Brushes.LightGray };
                slider.ValueChanged += (_,e) => { setting.Intensity=(int)e.NewValue; value.Text=setting.Intensity.ToString(); changed(); };
                check.Checked += (_,_) => slider.IsEnabled=true;
                check.Unchecked += (_,_) => slider.IsEnabled=false;
                Grid.SetColumn(check,0); Grid.SetColumn(slider,1); Grid.SetColumn(value,2);
                row.Children.Add(check); row.Children.Add(slider); row.Children.Add(value);
                panel.Children.Add(row);
            }
            var box=new GroupBox { Header=group.Key, Content=panel, Foreground=Brushes.White, BorderBrush=new SolidColorBrush(Color.FromRgb(75,88,110)), Margin=new Thickness(0,7,0,3) };
            root.Children.Add(box);
        }

        var footer = new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,12,0,4) };
        footer.Children.Add(Button("Сохранить настройки", changed));
        footer.Children.Add(Button("Закрыть", Close));
        root.Children.Add(footer);
        root.Children.Add(new TextBlock {
            Text="Подсказка: F8 включает режим взаимодействия. В нём правый клик создаёт снежок, левый — снеговика. Поверх эксклюзивного полноэкранного режима и защищённых античитом игр оверлей не гарантируется.",
            TextWrapping=TextWrapping.Wrap, Foreground=Brushes.LightGray, Margin=new Thickness(0,10,0,10)
        });
    }

    private UIElement MakeSlider(string label,double min,double max,double current,Action<double> set)
    {
        var panel=new StackPanel { Margin=new Thickness(0,10,0,5) };
        var line=new DockPanel();
        var name=new TextBlock { Text=label, Foreground=Brushes.White };
        var val=new TextBlock { Text=current.ToString("0"), Foreground=Brushes.LightGray, HorizontalAlignment=HorizontalAlignment.Right };
        DockPanel.SetDock(val,Dock.Right); line.Children.Add(val); line.Children.Add(name);
        var slider=new Slider { Minimum=min, Maximum=max, Value=current, Margin=new Thickness(0,2,0,0) };
        slider.ValueChanged += (_,e) => { set(e.NewValue); val.Text=e.NewValue.ToString("0"); changed(); };
        panel.Children.Add(line); panel.Children.Add(slider);
        return panel;
    }

    private System.Windows.Controls.Button Button(string caption,Action action)
    {
        var b=new System.Windows.Controls.Button { Content=caption, Padding=new Thickness(12,7,12,7), Margin=new Thickness(4), Background=new SolidColorBrush(Color.FromRgb(55,75,105)), Foreground=Brushes.White, BorderThickness=new Thickness(0) };
        b.Click += (_,_) => action();
        return b;
    }

    public void Refresh()
    {
        // Rebuild the panel to reflect a newly selected preset.
        var wasVisible=IsVisible;
        Build();
        if(wasVisible) Activate();
    }
}
