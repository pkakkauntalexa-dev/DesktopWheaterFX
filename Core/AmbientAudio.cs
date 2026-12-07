using System.Runtime.InteropServices;

namespace DesktopWeatherFX.Core;

public sealed class AmbientAudio : IDisposable
{
    private const uint SND_ASYNC = 0x0001;
    private const uint SND_LOOP = 0x0008;
    private const uint SND_MEMORY = 0x0004;
    private const uint SND_PURGE = 0x0040;

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", SetLastError = true)]
    private static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);

    private IntPtr currentBuffer;
    private string currentMode = "";
    private bool disposed;

    public void Update(bool enabled, bool rain, bool wind, bool underwater, double volume)
    {
        if (disposed) return;
        string mode = !enabled ? "" :
            underwater && rain ? "underwater" :
            rain ? "rain" :
            wind ? "wind" : "";

        if (mode == currentMode) return;
        StopCurrent();
        currentMode = mode;
        if (mode.Length == 0) return;

        byte[] wav = BuildLoop(mode, Math.Clamp(volume, 0, 1));
        currentBuffer = Marshal.AllocHGlobal(wav.Length);
        Marshal.Copy(wav, 0, currentBuffer, wav.Length);
        PlaySound(currentBuffer, IntPtr.Zero, SND_ASYNC | SND_LOOP | SND_MEMORY);
    }

    private static byte[] BuildLoop(string mode, double volume)
    {
        const int sampleRate = 22050;
        const int seconds = 3;
        int sampleCount = sampleRate * seconds;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + sampleCount * 2);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16); writer.Write((short)1); writer.Write((short)1);
        writer.Write(sampleRate); writer.Write(sampleRate * 2); writer.Write((short)2); writer.Write((short)16);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write(sampleCount * 2);

        var random = new Random(1977);
        double low = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            double noise = random.NextDouble() * 2 - 1;
            double sample;
            if (mode == "underwater")
            {
                low += (noise - low) * 0.018;
                sample = low * 0.30;
            }
            else if (mode == "wind")
            {
                low += (noise - low) * 0.035;
                sample = low * 0.30 + noise * 0.025;
            }
            else
            {
                low += (noise - low) * 0.16;
                double drops = random.NextDouble() > 0.996 ? (random.NextDouble() * 2 - 1) * 0.45 : 0;
                sample = low * 0.18 + noise * 0.12 + drops;
            }

            double fade = Math.Min(1, Math.Min((double)i / 400, (sampleCount - i) / 400.0));
            short value = (short)(Math.Clamp(sample * volume * fade, -0.95, 0.95) * short.MaxValue);
            writer.Write(value);
        }
        writer.Flush();
        return stream.ToArray();
    }

    private void StopCurrent()
    {
        if (currentBuffer != IntPtr.Zero)
        {
            PlaySound(IntPtr.Zero, IntPtr.Zero, SND_PURGE);
            Marshal.FreeHGlobal(currentBuffer);
            currentBuffer = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        StopCurrent();
    }
}
