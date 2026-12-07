using System.Windows;
using System.Windows.Media;
using DesktopWeatherFX.Models;

namespace DesktopWeatherFX.Core;

public sealed class WeatherEngine
{
    private sealed class Particle
    {
        public string Id = "";
        public ParticleKind Kind;
        public double X, Y, VX, VY, Size, Rotation, Spin, Life, Phase;
    }

    private readonly Random random = new();
    private readonly List<Particle> particles = new();
    private readonly Dictionary<string, double> emission = new();
    private readonly double[] snow = new double[160];
    private readonly double[] leaves = new double[160];
    private readonly double[] puddles = new double[160];
    private readonly List<Point> snowmen = new();
    private double lightningTimer;
    private double lightningFlash;
    private double fogPhase;

    public AppSettings Settings { get; }
    public WeatherEngine(AppSettings settings) => Settings = settings;

    public void Update(double dt, Size size)
    {
        if (size.Width < 1 || size.Height < 1) return;
        fogPhase += dt;
        lightningTimer -= dt;
        if (IsOn("lightning") || IsOn("thunderstorm"))
        {
            if (lightningTimer <= 0)
            {
                lightningTimer = 2 + random.NextDouble() * 8;
                lightningFlash = 0.08 + random.NextDouble() * 0.12;
            }
        }
        lightningFlash = Math.Max(0, lightningFlash - dt);

        foreach (var def in EffectCatalog.All)
        {
            if (!Settings.Effects.TryGetValue(def.Id, out var setting) || !setting.Enabled) continue;
            if (def.Kind == ParticleKind.Frost || def.Kind == ParticleKind.Heat || def.Id == "snowmen" || def.Id == "snowdrifts" || def.Id == "leaf_piles" || def.Id == "puddles")
                continue;

            double rate = Math.Max(0, setting.Intensity) / 100.0 * Rate(def);
            emission.TryGetValue(def.Id, out double carry);
            carry += rate * dt;
            int count = (int)carry;
            emission[def.Id] = carry - count;
            for (int i = 0; i < count && particles.Count < 2400; i++)
                Spawn(def, size);
        }

        double wind = Settings.Wind;
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            p.Life -= dt;
            p.Phase += dt * (1 + p.Spin);
            switch (p.Kind)
            {
                case ParticleKind.Snow:
                    p.VX += wind * 7 * dt;
                    p.VY += (28 + p.Size * 5) * dt;
                    break;
                case ParticleKind.Rain:
                    p.VX = (wind * 16) - 28;
                    p.VY = 500 + p.Size * 35;
                    break;
                case ParticleKind.Leaf:
                    p.VX += (wind * 11 + Math.Sin(p.Phase * 2) * 18) * dt;
                    p.VY += 22 * dt;
                    p.Rotation += p.Spin * dt * 100;
                    break;
                case ParticleKind.Petal:
                    p.VX += (wind * 8 + Math.Sin(p.Phase) * 9) * dt;
                    p.VY += 16 * dt;
                    p.Rotation += p.Spin * dt * 55;
                    break;
                case ParticleKind.Mist:
                    p.VX += (wind * 8 + Math.Sin(p.Phase) * 3) * dt;
                    p.VY *= 0.995;
                    break;
                case ParticleKind.Glow:
                case ParticleKind.Dust:
                case ParticleKind.Insect:
                    p.VX += (wind * 2 + Math.Sin(p.Phase * 1.5) * 8) * dt;
                    p.VY += Math.Cos(p.Phase) * 4 * dt;
                    break;
                case ParticleKind.Drop:
                    p.VY += 65 * dt;
                    break;
                case ParticleKind.Wind:
                    p.VX = 120 + wind * 80;
                    p.VY += Math.Sin(p.Phase * 2) * 3 * dt;
                    break;
                case ParticleKind.Snowball:
                    p.VY += 260 * dt;
                    break;
            }
            p.X += p.VX * dt;
            p.Y += p.VY * dt;

            if (p.Y >= size.Height - 2)
            {
                int col = Math.Clamp((int)(p.X / size.Width * snow.Length), 0, snow.Length - 1);
                if (p.Kind == ParticleKind.Snow && (IsOn("snow_accumulation") || IsOn("snowdrifts") || IsOn("snow") || IsOn("heavy_snow") || IsOn("blizzard")))
                    snow[col] = Math.Min(70, snow[col] + 0.35 + p.Size * 0.07);
                if (p.Kind == ParticleKind.Leaf && IsOn("leaf_piles"))
                    leaves[col] = Math.Min(36, leaves[col] + 1.2);
                if (p.Kind == ParticleKind.Rain && IsOn("puddles"))
                    puddles[col] = Math.Min(16, puddles[col] + 0.35);
                particles.RemoveAt(i);
                continue;
            }
            if (p.X < -80 || p.X > size.Width + 80 || p.Y < -100 || p.Life <= 0)
                particles.RemoveAt(i);
        }

        for (int i = 0; i < snow.Length; i++)
        {
            snow[i] = Math.Max(0, snow[i] - dt * (IsOn("snow") ? 0.002 : 0.012));
            leaves[i] = Math.Max(0, leaves[i] - dt * 0.003);
            puddles[i] = Math.Max(0, puddles[i] - dt * 0.025);
        }
        if (!IsOn("snowmen")) snowmen.Clear();
    }

    private double Rate(EffectDefinition d) => d.Kind switch
    {
        ParticleKind.Rain => d.Id == "downpour" || d.Id == "thunderstorm" ? 95 : 42,
        ParticleKind.Snow => d.Id == "heavy_snow" || d.Id == "blizzard" ? 42 : 23,
        ParticleKind.Leaf => 11,
        ParticleKind.Petal => 13,
        ParticleKind.Mist => 3,
        ParticleKind.Glow => 5,
        ParticleKind.Wind => 7,
        ParticleKind.Drop => 7,
        ParticleKind.Insect => 3,
        _ => 10
    };

    private void Spawn(EffectDefinition def, Size size)
    {
        var p = new Particle {
            Id = def.Id, Kind = def.Kind, X = random.NextDouble() * size.Width,
            Y = def.Kind == ParticleKind.Mist ? random.NextDouble() * size.Height : -random.NextDouble() * 50,
            Size = 1.5 + random.NextDouble() * (def.Kind == ParticleKind.Rain ? 2.5 : 5),
            Rotation = random.NextDouble() * 360, Spin = random.NextDouble() * 2 - 1,
            Life = 8 + random.NextDouble() * 10, Phase = random.NextDouble() * 10
        };
        p.VX = (random.NextDouble() - 0.5) * 18;
        p.VY = p.Kind switch {
            ParticleKind.Rain => 500,
            ParticleKind.Snow => 18 + random.NextDouble() * 35,
            ParticleKind.Leaf => 18,
            ParticleKind.Petal => 12,
            ParticleKind.Wind => 120,
            ParticleKind.Mist => 0,
            _ => 0
        };
        if (def.Id == "blizzard" || def.Id == "gust_snow") p.VX -= 80;
        if (def.Id == "drizzle" || def.Id == "spring_drizzle") p.VY = 280;
        particles.Add(p);
    }

    public void Clear()
    {
        particles.Clear();
        snowmen.Clear();
        Array.Clear(snow);
        Array.Clear(leaves);
        Array.Clear(puddles);
        emission.Clear();
        lightningFlash = 0;
    }

    public void AddInteractiveSnowball(Point point)
    {
        particles.Add(new Particle { Kind = ParticleKind.Snowball, Id = "snowballs", X = point.X, Y = point.Y,
            VX = (random.NextDouble() - 0.5) * 200, VY = -150, Size = 15, Life = 5 });
    }

    public void AddSnowman(Point point)
    {
        if (snowmen.Count < 8) snowmen.Add(point);
    }

    public void ApplyPreset(string preset)
    {
        foreach (var item in Settings.Effects.Values) item.Enabled = false;
        void Enable(params string[] ids) { foreach (var id in ids) Settings.Effects[id].Enabled = true; }
        switch (preset)
        {
            case "winter": Enable("snow","snow_accumulation","snowdrifts","snowmen"); Settings.Wind = 0.35; break;
            case "blizzard": Enable("heavy_snow","blizzard","gust_snow","snow_accumulation","snowdrifts","wind"); Settings.Wind = 2.8; break;
            case "spring": Enable("sakura","petals","pollen_spring","dandelion","spring_breeze"); Settings.Wind = 0.5; break;
            case "summer": Enable("sun_dust","cottonwood","pollen_summer","fireflies","insects","heat_shimmer","summer_breeze"); Settings.Wind = 0.2; break;
            case "autumn": Enable("leaves","colorful_leaves","gust_wind","leaf_piles","autumn_fog"); Settings.Wind = 0.8; break;
            case "rain": Enable("rain","water_drops","streaming_drops","puddles"); Settings.Wind = 0.25; break;
            case "storm": Enable("downpour","thunderstorm","lightning","wind","puddles","fog"); Settings.Wind = 2.1; break;
            case "mix": foreach (var item in Settings.Effects.Values) item.Enabled = true; break;
        }
        Settings.LastPreset = preset;
    }

    public void Draw(DrawingContext dc, Size size)
    {
        if (lightningFlash > 0)
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)(lightningFlash * 1000), 220, 230, 255)), null, new Rect(new Point(0,0), size));

        if (IsOn("fog") || IsOn("autumn_fog"))
        {
            byte a = (byte)(IsOn("fog") ? 22 : 15);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(a, 210, 220, 230)), null, new Rect(0, size.Height * 0.25, size.Width, size.Height * 0.75));
        }
        if (IsOn("heat_shimmer"))
        {
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(25,255,240,190)), 2);
            for (int i=0;i<12;i++) {
                double y = size.Height * (0.5 + i*0.035);
                dc.DrawLine(pen, new Point(0,y + Math.Sin(fogPhase*2+i)*3), new Point(size.Width,y + Math.Sin(fogPhase*2+i+1)*3));
            }
        }
        if (IsOn("frost") || IsOn("ice_patterns") || IsOn("condensation"))
        {
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(55,205,235,255)), 2);
            for (int i=0;i<18;i++) {
                double x = i * size.Width / 18;
                dc.DrawLine(pen, new Point(x,0), new Point(x + Math.Sin(i)*24, 35 + (i%4)*12));
                dc.DrawLine(pen, new Point(x,size.Height), new Point(x + Math.Cos(i)*22, size.Height - 32 - (i%4)*10));
            }
        }

        DrawAccumulation(dc, size);
        foreach (var p in particles)
        {
            switch (p.Kind)
            {
                case ParticleKind.Snow:
                    dc.DrawEllipse(Brushes.White, null, new Point(p.X,p.Y), p.Size*0.55, p.Size*0.55);
                    break;
                case ParticleKind.Rain:
                    dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(150,160,205,255)), 1.4),
                        new Point(p.X,p.Y), new Point(p.X - 3,p.Y + 14));
                    break;
                case ParticleKind.Leaf:
                    var leafColor = p.Id == "colorful_leaves" ? LeafBrush(p.Phase) : new SolidColorBrush(Color.FromArgb(225,210,115,35));
                    dc.PushTransform(new RotateTransform(p.Rotation,p.X,p.Y));
                    dc.DrawEllipse(leafColor, null, new Point(p.X,p.Y), p.Size*1.25,p.Size*0.65);
                    dc.Pop();
                    break;
                case ParticleKind.Petal:
                    dc.PushTransform(new RotateTransform(p.Rotation,p.X,p.Y));
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(215,255,170,205)), null, new Point(p.X,p.Y), p.Size,p.Size*0.55);
                    dc.Pop();
                    break;
                case ParticleKind.Mist:
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(12,225,232,240)), null, new Point(p.X,p.Y), 65, 24);
                    break;
                case ParticleKind.Glow:
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(180,210,255,100)), null, new Point(p.X,p.Y), 4,4);
                    break;
                case ParticleKind.Dust:
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(145,255,235,170)), null, new Point(p.X,p.Y), p.Size*0.4,p.Size*0.4);
                    break;
                case ParticleKind.Drop:
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(130,160,210,245)), null, new Point(p.X,p.Y), p.Size*0.65,p.Size);
                    break;
                case ParticleKind.Wind:
                    dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(35,230,240,255)), 2),
                        new Point(p.X,p.Y), new Point(p.X+34,p.Y-2));
                    break;
                case ParticleKind.Insect:
                    dc.DrawEllipse(Brushes.Gold, null, new Point(p.X,p.Y), 2,2);
                    break;
                case ParticleKind.Snowball:
                    dc.DrawEllipse(Brushes.WhiteSmoke, new Pen(Brushes.LightGray,1), new Point(p.X,p.Y), p.Size,p.Size);
                    break;
            }
        }

        if (IsOn("snowmen"))
        {
            IEnumerable<Point> positions = snowmen.Count == 0
                ? new[] { new Point(size.Width*0.82, size.Height-4) }
                : snowmen;
            foreach (var pos in positions)
            {
                dc.DrawEllipse(Brushes.WhiteSmoke, null, new Point(pos.X,pos.Y-13), 13,13);
                dc.DrawEllipse(Brushes.WhiteSmoke, null, new Point(pos.X,pos.Y-36), 9,9);
                dc.DrawEllipse(Brushes.WhiteSmoke, null, new Point(pos.X,pos.Y-53), 6,6);
                dc.DrawEllipse(Brushes.Black, null, new Point(pos.X-2,pos.Y-55), 1,1);
                dc.DrawEllipse(Brushes.Black, null, new Point(pos.X+2,pos.Y-55), 1,1);
            }
        }
    }

    private void DrawAccumulation(DrawingContext dc, Size size)
    {
        double cell = size.Width / snow.Length;
        for (int i=0;i<snow.Length;i++)
        {
            if (snow[i] > 0.2)
                dc.DrawRectangle(Brushes.WhiteSmoke, null, new Rect(i*cell,size.Height-snow[i],cell+1,snow[i]));
            if (leaves[i] > 0.2)
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(220,185,90,25)), null, new Rect(i*cell,size.Height-leaves[i],cell+1,leaves[i]));
            if (puddles[i] > 0.2)
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(55,100,165,225)), null, new Point(i*cell+cell/2,size.Height-1),cell*1.5,puddles[i]);
        }
    }

    private bool IsOn(string id) => Settings.Effects.TryGetValue(id, out var s) && s.Enabled;
    private static Brush LeafBrush(double p) => new SolidColorBrush(p % 3 < 1 ? Color.FromRgb(210,75,30) : p % 3 < 2 ? Color.FromRgb(232,155,35) : Color.FromRgb(180,120,25));
}
