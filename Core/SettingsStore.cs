using System.Text.Json;
using DesktopWeatherFX.Models;

namespace DesktopWeatherFX.Core;

public static class SettingsStore
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopWeatherFX");
    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var value = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (value is not null) return Normalize(value);
            }
        }
        catch { }
        var fresh = new AppSettings();
        foreach (var def in EffectCatalog.All)
            fresh.Effects[def.Id] = new EffectSetting { Enabled = def.Id == "snow", Intensity = 65 };
        return fresh;
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private static AppSettings Normalize(AppSettings value)
    {
        value.Effects ??= new();
        foreach (var def in EffectCatalog.All)
            if (!value.Effects.ContainsKey(def.Id))
                value.Effects[def.Id] = new EffectSetting();
        value.Fps = Math.Clamp(value.Fps, 20, 120);
        value.Wind = Math.Clamp(value.Wind, -5, 5);
        return value;
    }
}
