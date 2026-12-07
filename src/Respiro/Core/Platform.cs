using System;
using System.IO;
using System.Media;
using Microsoft.Win32;

namespace Respiro.Core;

/// <summary>
/// Start with Windows through the Task Scheduler (at sign-in, with highest privileges), because the
/// Run key can't start an app that needs administrator rights without a UAC prompt. Website blocking
/// needs those rights to write the hosts file.
/// </summary>
public static class Autostart
{
    private const string TaskName = "Respiro";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>Creates or deletes the task. Returns false if it couldn't be created.</summary>
    public static bool Set(bool on)
    {
        RemoveLegacyRunKey();
#if PREVIEW
        _preview = on; return true;
#else
        string exe = Environment.ProcessPath ?? "";
        string args = on
            ? $"/Create /F /TN \"{TaskName}\" /SC ONLOGON /RL HIGHEST /DELAY 0000:10 /TR \"\\\"{exe}\\\" --tray\""
            : $"/Delete /F /TN \"{TaskName}\"";
        return Run(args) == 0 || !on;
#endif
    }

#if PREVIEW
    private static bool _preview;
    public static bool IsRegistered() => _preview;
#else
    public static bool IsRegistered() => Run($"/Query /TN \"{TaskName}\"") == 0;
#endif

    /// <summary>True when Umbral (the standalone blocker) is set to start with Windows too.</summary>
    public static bool UmbralAutostarts()
    {
#if PREVIEW
        return false;
#else
        return Run("/Query /TN \"Umbral\"") == 0;
#endif
    }

    /// <summary>Versions before the merge used the Run key; an elevated app started from there would prompt UAC.</summary>
    public static bool HadLegacyRunKey()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(TaskName) is string;
        }
        catch { return false; }
    }

    private static void RemoveLegacyRunKey()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey, true);
            k?.DeleteValue(TaskName, false);
        }
        catch { }
    }

    private static int Run(string args)
    {
        try
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("schtasks.exe", args)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            p.WaitForExit(8000);
            return p.ExitCode;
        }
        catch { return -1; }
    }
}
/// <summary>A soft two-note chime synthesised in memory (no audio files shipped).</summary>
public static class Chime
{
    private static byte[]? _wav;

    public static void Play()
    {
        try
        {
            _wav ??= Build();
            var p = new SoundPlayer(new MemoryStream(_wav));
            p.Play();
        }
        catch { }
    }

    private static byte[] Build()
    {
        const int rate = 44100;
        double[] notes = { 659.25, 987.77 }; // E5, B5
        double noteLen = 0.55, gap = 0.16;
        int total = (int)(rate * (gap + noteLen + noteLen));
        var samples = new short[total];
        for (int n = 0; n < notes.Length; n++)
        {
            int start = (int)(rate * n * gap);
            int len = (int)(rate * noteLen * (n == 1 ? 1.6 : 1));
            for (int i = 0; i < len && start + i < total; i++)
            {
                double t = (double)i / rate;
                double env = Math.Min(1, t / 0.012) * Math.Exp(-t * 5.2);
                double v = Math.Sin(2 * Math.PI * notes[n] * t) * 0.7 + Math.Sin(4 * Math.PI * notes[n] * t) * 0.12;
                int s = samples[start + i] + (int)(v * env * 0.16 * short.MaxValue);
                samples[start + i] = (short)Math.Clamp(s, short.MinValue, short.MaxValue);
            }
        }
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        int dataLen = samples.Length * 2;
        w.Write("RIFF"u8.ToArray()); w.Write(36 + dataLen); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(dataLen);
        foreach (var s in samples) w.Write(s);
        w.Flush();
        return ms.ToArray();
    }
}

public static class SystemTheme
{
    public static bool AppsUseDark()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    /// <summary>The Windows accent colour (Settings → Personalization → Colors), or null if there is none.</summary>
    public static System.Windows.Media.Color? AccentColor()
    {
        try
        {
            // DWM keeps it as 0xAABBGGRR.
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            if (k?.GetValue("AccentColor") is int abgr)
            {
                uint v = unchecked((uint)abgr);
                return System.Windows.Media.Color.FromRgb((byte)(v & 0xFF), (byte)((v >> 8) & 0xFF), (byte)((v >> 16) & 0xFF));
            }
            if (k?.GetValue("ColorizationColor") is int argb)
            {
                uint v = unchecked((uint)argb);
                return System.Windows.Media.Color.FromRgb((byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
            }
        }
        catch { }
        return null;
    }
}
