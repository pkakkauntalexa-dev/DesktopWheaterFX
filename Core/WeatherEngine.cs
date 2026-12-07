using System.Globalization;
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

    private sealed class SnowSurface
    {
        public long Handle;
        public Rect Bounds;
        public readonly double[] Depth = new double[128];
    }

    private sealed class Ripple
    {
        public Point Center;
        public double Age;
        public double Strength;
    }

    private readonly Random random = new();
    private readonly List<Particle> particles = new();
    private readonly Dictionary<string, double> emission = new();
    private readonly double[] snow = new double[192];
    private readonly double[] leaves = new double[192];
    private readonly double[] puddles = new double[192];
    private readonly Dictionary<long, SnowSurface> windowSnow = new();
    private readonly List<Point> snowmen = new();
    private readonly List<Ripple> ripples = new();

    private double lightningTimer;
    private double lightningFlash;
    private double fogPhase;
    private double rippleCooldown;
    private Point lastPointer;
    private Particle? draggedParticle;
    private double[]? draggedSourceArray;
    private int draggedSourceIndex = -1;
    private double carriedSnow;
    private bool drainingWater;
    private bool clearingSnow;

    public AppSettings Settings { get; }
    public bool IsUnderwater { get; private set; }
    public bool HasWater => puddles.Any(x => x > 0.1);
    public bool HasSnow => snow.Any(x => x > 0.1) || windowSnow.Values.Any(s => s.Depth.Any(x => x > 0.1));
    public bool IsRaining => IsOn("rain") || IsOn("downpour") || IsOn("thunderstorm") ||
        IsOn("drizzle") || IsOn("spring_drizzle");
    public bool IsWindy => IsOn("wind") || IsOn("gust_wind") || IsOn("spring_breeze") ||
        IsOn("summer_breeze") || IsOn("gust_snow");

    private static readonly RadialGradientBrush SnowBrush = CreateSnowBrush();
    private static readonly Brush SnowLayerBrush = CreateFrozenBrush(Color.FromArgb(245, 248, 252, 255));
    private static readonly Brush WaterFillBrush = CreateFrozenBrush(Color.FromArgb(92, 42, 151, 218));
    private static readonly Brush WaterDeepBrush = CreateFrozenBrush(Color.FromArgb(120, 25, 102, 181));

    public WeatherEngine(AppSettings settings) => Settings = settings;

    private static RadialGradientBrush CreateSnowBrush()
    {
        var brush = new RadialGradientBrush();
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(255,255,255,255), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(220,235,246,255), 0.62));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,225,240,255), 1));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public void SyncWindowSurfaces(IReadOnlyList<WindowSurfaceInfo> found)
    {
        var current = new HashSet<long>();
        foreach (var item in found)
        {
            current.Add(item.Handle);
            if (windowSnow.TryGetValue(item.Handle, out var surface))
                surface.Bounds = item.Bounds;
            else
                windowSnow[item.Handle] = new SnowSurface { Handle = item.Handle, Bounds = item.Bounds };
        }

        foreach (long key in windowSnow.Keys.Where(k => !current.Contains(k)).ToArray())
            windowSnow.Remove(key);
    }

    public void Update(double dt, Size size)
    {
        if (size.Width < 1 || size.Height < 1) return;
        dt = Math.Clamp(dt, 0, 0.08);
        fogPhase += dt;
        rippleCooldown = Math.Max(0, rippleCooldown - dt);
        lightningTimer -= dt;

        if (IsOn("lightning") || IsOn("thunderstorm"))
        {
            if (lightningTimer <= 0)
            {
                lightningTimer = 2 + random.NextDouble() * 8;
                lightningFlash = 0.09 + random.NextDouble() * 0.14;
            }
        }
        lightningFlash = Math.Max(0, lightningFlash - dt);

        foreach (var def in EffectCatalog.All)
        {
            if (!Settings.Effects.TryGetValue(def.Id, out var setting) || !setting.Enabled) continue;
            if (def.Kind is ParticleKind.Frost or ParticleKind.Heat ||
                def.Id is "snowmen" or "snowdrifts" or "leaf_piles" or "puddles")
                continue;

            double rate = Math.Max(0, setting.Intensity) / 100.0 * Rate(def);
            emission.TryGetValue(def.Id, out double carry);
            carry += rate * dt;
            int count = (int)carry;
            emission[def.Id] = carry - count;
            for (int i = 0; i < count && particles.Count < 3000; i++)
                Spawn(def, size);
        }

        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            if (ReferenceEquals(p, draggedParticle)) continue;
            p.Life -= dt;
            p.Phase += dt * (1 + p.Spin);
            double oldY = p.Y;

            switch (p.Kind)
            {
                case ParticleKind.Snow:
                    p.VX += Settings.Wind * 8 * dt + Math.Sin(p.Phase) * 1.5 * dt;
                    p.VY += (24 + p.Size * 5.5) * dt;
                    break;
                case ParticleKind.Rain:
                    p.VX = Settings.Wind * 22 - 26;
                    p.VY = 490 + p.Size * 42;
                    break;
                case ParticleKind.Leaf:
                    p.VX += (Settings.Wind * 14 + Math.Sin(p.Phase * 2) * 20) * dt;
                    p.VY += 19 * dt;
                    p.Rotation += p.Spin * dt * 100;
                    break;
                case ParticleKind.Petal:
                    p.VX += (Settings.Wind * 8 + Math.Sin(p.Phase) * 12) * dt;
                    p.VY += 15 * dt;
                    p.Rotation += p.Spin * dt * 65;
                    break;
                case ParticleKind.Mist:
                    p.VX += (Settings.Wind * 8 + Math.Sin(p.Phase) * 3) * dt;
                    p.VY *= 0.996;
                    break;
                case ParticleKind.Glow:
                case ParticleKind.Dust:
                case ParticleKind.Insect:
                    p.VX += (Settings.Wind * 2 + Math.Sin(p.Phase * 1.5) * 8) * dt;
                    p.VY += Math.Cos(p.Phase) * 4 * dt;
                    break;
                case ParticleKind.Drop:
                    p.VY += 65 * dt;
                    break;
                case ParticleKind.Wind:
                    p.VX = 120 + Settings.Wind * 80;
                    p.VY += Math.Sin(p.Phase * 2) * 3 * dt;
                    break;
                case ParticleKind.Snowball:
                    p.VY += 260 * dt;
                    p.VX *= 0.999;
                    break;
            }

            p.X += p.VX * dt;
            p.Y += p.VY * dt;

            if (p.Kind == ParticleKind.Snow && (IsOn("snow_accumulation") || IsOn("snowdrifts") || IsOn("snow")))
            {
                if (DepositOnWindow(p, oldY)) { particles.RemoveAt(i); continue; }
            }

            if (p.Y >= size.Height - 1)
            {
                int col = Column(p.X, size.Width, snow.Length);
                if (p.Kind == ParticleKind.Snow && (IsOn("snow_accumulation") || IsOn("snowdrifts") || IsOn("snow")))
                    AddSnowToColumn(col, 2.4 + p.Size * 0.65);
                if (p.Kind == ParticleKind.Leaf && IsOn("leaf_piles"))
                    leaves[col] += 1.5 + p.Size * 0.15;
                if (p.Kind == ParticleKind.Rain && IsOn("puddles"))
                    AddWaterToColumn(col, 9 + p.Size * 2.5);
                if (p.Kind == ParticleKind.Snowball)
                    BreakSnowball(p);
                particles.RemoveAt(i);
                continue;
            }

            if (p.X < -100 || p.X > size.Width + 100 || p.Y < -120 || p.Life <= 0)
                particles.RemoveAt(i);
        }

        if (drainingWater)
        {
            double amount = 22 * dt;
            for (int i = 0; i < puddles.Length; i++) puddles[i] = Math.Max(0, puddles[i] - amount);
        }
        if (clearingSnow)
        {
            double amount = 16 * dt;
            for (int i = 0; i < snow.Length; i++) snow[i] = Math.Max(0, snow[i] - amount);
            foreach (var surface in windowSnow.Values)
                for (int i = 0; i < surface.Depth.Length; i++)
                    surface.Depth[i] = Math.Max(0, surface.Depth[i] - amount);
        }

        for (int i = 0; i < leaves.Length; i++)
            leaves[i] = Math.Max(0, leaves[i] - dt * 0.003);

        double averageWater = puddles.Average();
        IsUnderwater = averageWater >= size.Height * 0.62;
        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            ripples[i].Age += dt;
            if (ripples[i].Age > 2.2) ripples.RemoveAt(i);
        }
    }

    private double Rate(EffectDefinition d) => d.Kind switch
    {
        ParticleKind.Rain => d.Id is "downpour" or "thunderstorm" ? 95 : 48,
        ParticleKind.Snow => d.Id is "heavy_snow" or "blizzard" ? 46 : 25,
        ParticleKind.Leaf => 12,
        ParticleKind.Petal => 15,
        ParticleKind.Mist => 3,
        ParticleKind.Glow => 5,
        ParticleKind.Wind => 6,
        ParticleKind.Drop => 7,
        ParticleKind.Insect => 3,
        _ => 10
    };

    private void Spawn(EffectDefinition def, Size size)
    {
        var p = new Particle
        {
            Id = def.Id, Kind = def.Kind,
            X = random.NextDouble() * size.Width,
            Y = def.Kind == ParticleKind.Mist ? random.NextDouble() * size.Height : -random.NextDouble() * 50,
            Size = def.Kind == ParticleKind.Snow
                ? 2.4 + Math.Pow(random.NextDouble(), 1.6) * 7.5
                : 1.5 + random.NextDouble() * (def.Kind == ParticleKind.Rain ? 2.5 : 5),
            Rotation = random.NextDouble() * 360,
            Spin = random.NextDouble() * 2 - 1,
            Life = 8 + random.NextDouble() * 10,
            Phase = random.NextDouble() * 10
        };

        p.VX = (random.NextDouble() - 0.5) * 18;
        p.VY = p.Kind switch
        {
            ParticleKind.Rain => 500,
            ParticleKind.Snow => 18 + random.NextDouble() * 38,
            ParticleKind.Leaf => 18,
            ParticleKind.Petal => 12,
            ParticleKind.Wind => 120,
            ParticleKind.Mist => 0,
            _ => 0
        };
        if (def.Id is "blizzard" or "gust_snow") p.VX -= 95;
        if (def.Id is "drizzle" or "spring_drizzle") p.VY = 280;
        particles.Add(p);
    }

    private bool DepositOnWindow(Particle p, double oldY)
    {
        foreach (var surface in windowSnow.Values)
        {
            Rect r = surface.Bounds;
            if (p.X < r.Left || p.X > r.Right) continue;
            if (oldY <= r.Top + 2 && p.Y >= r.Top && p.Y <= r.Top + 18)
            {
                int col = Column(p.X - r.Left, r.Width, surface.Depth.Length);
                surface.Depth[col] += 2.1 + p.Size * 0.55;
                return true;
            }
        }
        return false;
    }

    private void BreakSnowball(Particle p)
    {
        for (int n = 0; n < 9; n++)
        {
            var flake = new Particle
            {
                Id = "snow", Kind = ParticleKind.Snow, X = p.X, Y = p.Y - 2,
                VX = (random.NextDouble() - 0.5) * 130, VY = -40 - random.NextDouble() * 100,
                Size = 2 + random.NextDouble() * 4, Life = 2.5, Spin = random.NextDouble()
            };
            particles.Add(flake);
        }
    }

    private static int Column(double x, double width, int count)
        => Math.Clamp((int)(x / Math.Max(1, width) * count), 0, count - 1);

    private void AddSnowToColumn(int col, double amount)
    {
        snow[col] += amount;
        if (col > 0) snow[col - 1] += amount * 0.12;
        if (col < snow.Length - 1) snow[col + 1] += amount * 0.12;
    }

    private void AddWaterToColumn(int col, double amount)
    {
        puddles[col] += amount;
        if (col > 0) puddles[col - 1] += amount * 0.16;
        if (col < puddles.Length - 1) puddles[col + 1] += amount * 0.16;
    }

    public void Clear()
    {
        particles.Clear();
        snowmen.Clear();
        Array.Clear(snow);
        Array.Clear(leaves);
        Array.Clear(puddles);
        foreach (var surface in windowSnow.Values) Array.Clear(surface.Depth);
        emission.Clear();
        ripples.Clear();
        lightningFlash = 0;
        drainingWater = false;
        clearingSnow = false;
    }

    public void ToggleWaterDrain() => drainingWater = !drainingWater;
    public void ToggleSnowClearing() => clearingSnow = !clearingSnow;
    public bool IsWaterDraining => drainingWater;
    public bool IsSnowClearing => clearingSnow;

    public void AddInteractiveSnowball(Point point)
    {
        particles.Add(new Particle
        {
            Kind = ParticleKind.Snowball, Id = "snowballs", X = point.X, Y = point.Y,
            VX = (random.NextDouble() - 0.5) * 240, VY = -170, Size = 15, Life = 5
        });
    }

    public void AddSnowman(Point point) => snowmen.Add(point);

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

    public bool IsInteractivePoint(Point p, Size size, bool force)
    {
        if (force || GetFaucetRect(size).Contains(p) || GetSnowButtonRect(size).Contains(p)) return true;
        if (IsWaterAt(p, size) || IsSnowAt(p, size)) return true;

        foreach (var particle in particles)
        {
            double radius = Math.Max(10, particle.Size + 8);
            if (Math.Pow(p.X - particle.X, 2) + Math.Pow(p.Y - particle.Y, 2) <= radius * radius)
                return true;
        }
        return false;
    }

    public void PointerMove(Point p, Size size)
    {
        double distance = Math.Sqrt(Math.Pow(p.X - lastPointer.X, 2) + Math.Pow(p.Y - lastPointer.Y, 2));
        if (distance > 2 && IsWaterAt(p, size) && rippleCooldown <= 0)
        {
            AddRipple(p, Math.Clamp(distance / 22, 0.35, 2.5));
            rippleCooldown = 0.075;
        }
        lastPointer = p;
    }

    public void PointerClick(Point p, Size size, bool rightButton, bool ctrl)
    {
        if (GetFaucetRect(size).Contains(p)) { ToggleWaterDrain(); return; }
        if (GetSnowButtonRect(size).Contains(p)) { ToggleSnowClearing(); return; }
        if (rightButton)
        {
            if (IsOn("snowballs") || IsOn("snow") || IsOn("snow_accumulation")) AddInteractiveSnowball(p);
            if (IsWaterAt(p, size)) AddRipple(p, 2.2);
            return;
        }
        if (ctrl && IsOn("snowmen")) { AddSnowman(p); return; }
        if (IsWaterAt(p, size)) AddRipple(p, 1.8);
    }

    public bool BeginSnowDrag(Point p, Size size)
    {
        Particle? nearest = null;
        double best = 28 * 28;
        foreach (var particle in particles)
        {
            if (particle.Kind != ParticleKind.Snow) continue;
            double d = Math.Pow(p.X - particle.X, 2) + Math.Pow(p.Y - particle.Y, 2);
            if (d < best) { best = d; nearest = particle; }
        }
        if (nearest is not null)
        {
            particles.Remove(nearest);
            draggedParticle = nearest;
            draggedParticle.VX = draggedParticle.VY = 0;
            return true;
        }

        if (TryGetSnowCell(p, size, out var values, out int index) && values[index] > 1)
        {
            draggedSourceArray = values;
            draggedSourceIndex = index;
            carriedSnow = 0;
            return true;
        }
        return false;
    }

    public void MoveSnowDrag(Point p, Size size)
    {
        if (draggedParticle is not null)
        {
            draggedParticle.X = p.X;
            draggedParticle.Y = p.Y;
            return;
        }
        if (draggedSourceArray is null || draggedSourceIndex < 0) return;

        double amount = Math.Min(draggedSourceArray[draggedSourceIndex], 0.9);
        if (amount <= 0.02) return;
        draggedSourceArray[draggedSourceIndex] -= amount;
        carriedSnow += amount;

        if (TryGetSnowTarget(p, size, out var target, out int targetIndex) &&
            (!ReferenceEquals(target, draggedSourceArray) || targetIndex != draggedSourceIndex))
        {
            target[targetIndex] += carriedSnow;
            carriedSnow = 0;
        }
    }

    public void EndSnowDrag()
    {
        if (draggedParticle is not null)
        {
            draggedParticle.VX = (random.NextDouble() - 0.5) * 30;
            draggedParticle.VY = 10 + random.NextDouble() * 15;
            particles.Add(draggedParticle);
            draggedParticle = null;
        }
        if (carriedSnow > 0.1)
        {
            for (int i = 0; i < Math.Min(8, (int)(carriedSnow * 3) + 1); i++)
                particles.Add(new Particle
                {
                    Kind = ParticleKind.Snow, Id = "snow", X = lastPointer.X + (random.NextDouble() - .5) * 20,
                    Y = lastPointer.Y + (random.NextDouble() - .5) * 16,
                    VX = (random.NextDouble() - .5) * 45, VY = 20 + random.NextDouble() * 30,
                    Size = 2 + random.NextDouble() * 4, Life = 4
                });
        }
        draggedSourceArray = null;
        draggedSourceIndex = -1;
        carriedSnow = 0;
    }

    private bool TryGetSnowCell(Point p, Size size, out double[] values, out int index)
    {
        int bottomIndex = Column(p.X, size.Width, snow.Length);
        if (p.Y >= size.Height - snow[bottomIndex] - 10 && snow[bottomIndex] > 0)
        {
            values = snow; index = bottomIndex; return true;
        }

        foreach (var surface in windowSnow.Values)
        {
            var r = surface.Bounds;
            if (p.X < r.Left || p.X > r.Right) continue;
            int col = Column(p.X - r.Left, r.Width, surface.Depth.Length);
            if (p.Y <= r.Top && p.Y >= r.Top - surface.Depth[col] - 10 && surface.Depth[col] > 0)
            {
                values = surface.Depth; index = col; return true;
            }
        }
        values = Array.Empty<double>(); index = -1; return false;
    }

    private bool TryGetSnowTarget(Point p, Size size, out double[] values, out int index)
    {
        int bottomIndex = Column(p.X, size.Width, snow.Length);
        if (p.Y >= size.Height - 45)
        {
            values = snow; index = bottomIndex; return true;
        }

        foreach (var surface in windowSnow.Values)
        {
            var r = surface.Bounds;
            if (p.X < r.Left || p.X > r.Right) continue;
            if (Math.Abs(p.Y - r.Top) < 35)
            {
                values = surface.Depth;
                index = Column(p.X - r.Left, r.Width, surface.Depth.Length);
                return true;
            }
        }

        values = Array.Empty<double>(); index = -1; return false;
    }

    public bool IsWaterAt(Point p, Size size)
    {
        int col = Column(p.X, size.Width, puddles.Length);
        return puddles[col] > 0 && p.Y >= size.Height - puddles[col];
    }

    public bool IsSnowAt(Point p, Size size) => TryGetSnowCell(p, size, out _, out _);

    public static Rect GetFaucetRect(Size size) => new(size.Width - 166, size.Height - 70, 150, 48);
    public static Rect GetSnowButtonRect(Size size) => new(size.Width - 326, size.Height - 70, 150, 48);

    private void AddRipple(Point point, double strength)
    {
        ripples.Add(new Ripple { Center = point, Strength = strength });
        if (ripples.Count > 100) ripples.RemoveAt(0);
    }

    public void Draw(DrawingContext dc, Size size)
    {
        if (lightningFlash > 0)
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(lightningFlash * 1000, 0, 120), 220, 230, 255)),
                null, new Rect(new Point(0, 0), size));

        DrawBackgroundEffects(dc, size);
        DrawParticles(dc);
        DrawSnowLayers(dc, size);
        DrawSnowmen(dc);
        DrawWater(dc, size);
        DrawRipples(dc);
        DrawDrainControls(dc, size);
    }

    private void DrawBackgroundEffects(DrawingContext dc, Size size)
    {
        if (IsOn("fog") || IsOn("autumn_fog"))
        {
            byte alpha = (byte)(IsOn("fog") ? 23 : 16);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(alpha, 210, 220, 232)), null,
                new Rect(0, size.Height * 0.25, size.Width, size.Height * 0.75));
        }

        if (IsOn("heat_shimmer"))
        {
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(28, 255, 240, 190)), 2);
            for (int i = 0; i < 14; i++)
            {
                double y = size.Height * (0.48 + i * 0.034);
                dc.DrawLine(pen, new Point(0, y + Math.Sin(fogPhase * 2 + i) * 3),
                    new Point(size.Width, y + Math.Sin(fogPhase * 2 + i + 1) * 3));
            }
        }

        if (IsOn("frost") || IsOn("ice_patterns") || IsOn("condensation"))
        {
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(58, 205, 235, 255)), 2);
            for (int i = 0; i < 22; i++)
            {
                double x = i * size.Width / 22;
                dc.DrawLine(pen, new Point(x, 0), new Point(x + Math.Sin(i) * 26, 35 + (i % 4) * 12));
                dc.DrawLine(pen, new Point(x, size.Height), new Point(x + Math.Cos(i) * 23, size.Height - 34 - (i % 4) * 10));
            }
        }
    }

    private void DrawParticles(DrawingContext dc)
    {
        foreach (var p in particles)
        {
            switch (p.Kind)
            {
                case ParticleKind.Snow:
                    double glow = Math.Max(1.1, p.Size * 0.55);
                    dc.DrawEllipse(SnowBrush, null, new Point(p.X, p.Y), glow, glow);
                    if (p.Size >= 5)
                    {
                        var flakePen = new Pen(new SolidColorBrush(Color.FromArgb(180, 255, 255, 255)), 0.8);
                        dc.DrawLine(flakePen, new Point(p.X - p.Size * .55, p.Y), new Point(p.X + p.Size * .55, p.Y));
                        dc.DrawLine(flakePen, new Point(p.X, p.Y - p.Size * .55), new Point(p.X, p.Y + p.Size * .55));
                        dc.DrawLine(flakePen, new Point(p.X - p.Size * .38, p.Y - p.Size * .38), new Point(p.X + p.Size * .38, p.Y + p.Size * .38));
                    }
                    break;

                case ParticleKind.Rain:
                    dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(155, 170, 215, 255)), 1.35),
                        new Point(p.X, p.Y), new Point(p.X - 3, p.Y + 15));
                    break;

                case ParticleKind.Leaf:
                    dc.PushTransform(new RotateTransform(p.Rotation, p.X, p.Y));
                    dc.DrawEllipse(LeafBrush(p), null, new Point(p.X, p.Y), p.Size * 1.3, p.Size * .65);
                    dc.Pop();
                    break;

                case ParticleKind.Petal:
                    dc.PushTransform(new RotateTransform(p.Rotation, p.X, p.Y));
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(220, 255, 175, 210)), null,
                        new Point(p.X, p.Y), p.Size, p.Size * .56);
                    dc.Pop();
                    break;

                case ParticleKind.Mist:
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(13, 228, 235, 242)), null,
                        new Point(p.X, p.Y), 70, 28);
                    break;

                case ParticleKind.Glow:
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(200, 215, 255, 120)), null,
                        new Point(p.X, p.Y), 4.5, 4.5);
                    break;

                case ParticleKind.Dust:
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(155, 255, 239, 184)), null,
                        new Point(p.X, p.Y), p.Size * .42, p.Size * .42);
                    break;

                case ParticleKind.Drop:
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(160, 166, 218, 250)), null,
                        new Point(p.X, p.Y), p.Size * .68, p.Size * 1.2);
                    break;

                case ParticleKind.Wind:
                    dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(45, 226, 242, 255)), 2),
                        new Point(p.X, p.Y), new Point(p.X + 40, p.Y - 2));
                    break;

                case ParticleKind.Insect:
                    dc.DrawEllipse(Brushes.Gold, null, new Point(p.X, p.Y), 2.2, 2.2);
                    break;

                case ParticleKind.Snowball:
                    dc.DrawEllipse(SnowBrush, new Pen(Brushes.LightGray, 1),
                        new Point(p.X, p.Y), p.Size, p.Size);
                    break;
            }
        }

        if (draggedParticle is not null)
            dc.DrawEllipse(SnowBrush, null, new Point(draggedParticle.X, draggedParticle.Y),
                draggedParticle.Size * .9, draggedParticle.Size * .9);
    }

    private void DrawSnowLayers(DrawingContext dc, Size size)
    {
        double cell = size.Width / snow.Length;
        for (int i = 0; i < snow.Length; i++)
        {
            double depth = snow[i];
            if (depth <= 0.05) continue;
            double top = Math.Max(0, size.Height - depth);
            dc.DrawRectangle(SnowLayerBrush, null, new Rect(i * cell, top, cell + 1, size.Height - top));
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(230, 255, 255, 255)), 1.2),
                new Point(i * cell, top), new Point((i + 1) * cell, top + Math.Sin(i * .7 + fogPhase) * 1.7));
        }

        foreach (var surface in windowSnow.Values)
        {
            double w = surface.Bounds.Width / surface.Depth.Length;
            for (int i = 0; i < surface.Depth.Length; i++)
            {
                double depth = surface.Depth[i];
                if (depth <= 0.05) continue;
                double top = Math.Max(0, surface.Bounds.Top - depth);
                dc.DrawRectangle(SnowLayerBrush, null,
                    new Rect(surface.Bounds.Left + i * w, top, w + 1, Math.Max(0, surface.Bounds.Top - top)));
            }
        }
    }

    private void DrawSnowmen(DrawingContext dc)
    {
        if (!IsOn("snowmen")) return;
        foreach (var point in snowmen)
        {
            dc.DrawEllipse(Brushes.WhiteSmoke, new Pen(Brushes.LightSteelBlue, 1),
                new Point(point.X, point.Y - 8), 17, 17);
            dc.DrawEllipse(Brushes.WhiteSmoke, new Pen(Brushes.LightSteelBlue, 1),
                new Point(point.X, point.Y - 31), 12, 12);
            dc.DrawEllipse(Brushes.WhiteSmoke, new Pen(Brushes.LightSteelBlue, 1),
                new Point(point.X, point.Y - 49), 8, 8);
            dc.DrawEllipse(Brushes.Black, null, new Point(point.X - 2.5, point.Y - 51), 1.1, 1.1);
            dc.DrawEllipse(Brushes.Black, null, new Point(point.X + 2.5, point.Y - 51), 1.1, 1.1);
            dc.DrawEllipse(Brushes.Orange, null, new Point(point.X, point.Y - 47), 3.2, 1.2);
        }
    }

    public bool IsControlPoint(Point p, Size size)
        => GetFaucetRect(size).Contains(p) || GetSnowButtonRect(size).Contains(p);

    private void DrawWater(DrawingContext dc, Size size)
    {
        bool anyWater = false;
        double average = puddles.Average();
        double cell = size.Width / puddles.Length;
        var surfacePen = new Pen(new SolidColorBrush(Color.FromArgb(175, 170, 232, 255)), 2.1);

        for (int i = 0; i < puddles.Length; i++)
        {
            double depth = puddles[i];
            if (depth <= 0.05) continue;
            anyWater = true;
            double top = Math.Max(0, size.Height - depth);
            Brush fill = depth > size.Height * .45 ? WaterDeepBrush : WaterFillBrush;
            dc.DrawRectangle(fill, null, new Rect(i * cell, top, cell + 1, size.Height - top));
            double waveY = size.Height - depth + Math.Sin(fogPhase * 2.2 + i * .16) * 2.2;
            dc.DrawLine(surfacePen, new Point(i * cell, waveY), new Point((i + 1) * cell, waveY));
        }

        if (!anyWater) return;

        double coverage = average / size.Height;
        if (coverage > .30)
        {
            byte alpha = (byte)Math.Clamp((coverage - .30) * 72, 0, 82);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(alpha, 30, 130, 215)), null,
                new Rect(0, 0, size.Width, size.Height));
        }

        if (coverage > .48)
        {
            var refractionPen = new Pen(new SolidColorBrush(Color.FromArgb(36, 195, 239, 255)), 1.2);
            for (int i = 0; i < 48; i++)
            {
                double y = (i / 48.0) * size.Height;
                double shift = Math.Sin(fogPhase * 1.8 + i * .52) * (4 + coverage * 13);
                dc.DrawLine(refractionPen, new Point(shift, y), new Point(size.Width + shift, y + 1.5));
            }
        }
    }

    private void DrawRipples(DrawingContext dc)
    {
        foreach (var ripple in ripples)
        {
            double radius = 12 + ripple.Age * (80 + ripple.Strength * 35);
            byte alpha = (byte)Math.Clamp(180 * (1 - ripple.Age / 2.2), 0, 180);
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, 205, 245, 255)), 1.6);
            dc.DrawEllipse(null, pen, ripple.Center, radius, radius * .32);
            dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)(alpha / 2), 205, 245, 255)), 1),
                ripple.Center, radius * .68, radius * .23);
        }
    }

    private void DrawDrainControls(DrawingContext dc, Size size)
    {
        if (IsOn("puddles") || HasWater || drainingWater)
            DrawButton(dc, GetFaucetRect(size), drainingWater ? "ЗАКРЫТЬ КРАН" : "КРАН · СЛИВ", drainingWater);
        if (IsOn("snow_accumulation") || HasSnow || clearingSnow)
            DrawButton(dc, GetSnowButtonRect(size), clearingSnow ? "СТОП УБОРКА" : "СБРОС СНЕГА", clearingSnow);
    }

    private static void DrawButton(DrawingContext dc, Rect rect, string text, bool active)
    {
        var background = new LinearGradientBrush(
            active ? Color.FromRgb(31, 105, 151) : Color.FromRgb(27, 51, 78),
            active ? Color.FromRgb(24, 71, 111) : Color.FromRgb(16, 31, 51),
            90);
        dc.DrawRoundedRectangle(background, new Pen(new SolidColorBrush(Color.FromArgb(180, 105, 194, 239)), 1),
            rect, 10, 10);
        var formatted = new FormattedText(text, CultureInfo.GetCultureInfo("ru-RU"),
            FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), 12,
            Brushes.White, 1.0);
        dc.DrawText(formatted, new Point(rect.Left + (rect.Width - formatted.Width) / 2,
            rect.Top + (rect.Height - formatted.Height) / 2));
    }

    private static Brush LeafBrush(Particle p)
    {
        if (p.Id != "colorful_leaves") return new SolidColorBrush(Color.FromArgb(225, 210, 115, 35));
        return p.Phase % 3 < 1 ? Brushes.OrangeRed : p.Phase % 3 < 2 ? Brushes.Goldenrod : Brushes.SaddleBrown;
    }

    private bool IsSnowOn => IsOn("snow") || IsOn("heavy_snow") || IsOn("blizzard") ||
        IsOn("snow_accumulation") || IsOn("snowdrifts");
    private bool IsOn(string id) => Settings.Effects.TryGetValue(id, out var s) && s.Enabled;
}
