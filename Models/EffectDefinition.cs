namespace DesktopWeatherFX.Models;

public sealed record EffectDefinition(string Id, string Name, string Group, ParticleKind Kind);

public enum ParticleKind
{
    Snow, Rain, Leaf, Petal, Mist, Glow, Dust, Drop, Wind, Frost, Insect, Heat, Snowball
}

public sealed class EffectSetting
{
    public bool Enabled { get; set; }
    public int Intensity { get; set; } = 65;
}

public sealed class AppSettings
{
    public Dictionary<string, EffectSetting> Effects { get; set; } = new();
    public double Wind { get; set; } = 0.35;
    public int Fps { get; set; } = 60;
    public bool AutoWeather { get; set; }
    public bool AudioEnabled { get; set; } = true;
    public double AudioVolume { get; set; } = 0.35;
    public string LastPreset { get; set; } = "winter";
}
