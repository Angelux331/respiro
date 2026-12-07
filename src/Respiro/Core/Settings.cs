using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Respiro.Block;

namespace Respiro.Core;

public enum ReminderKind { Eyes, Stretch, Water, Posture }
public enum BreakStyle { Card, FullScreen }
public enum ThemeChoice { System, Light, Dark }
public enum LangChoice { System, Es, En }
/// <summary>Where the light colour comes from: Boreal green, the Windows accent, or one the user picks.</summary>
public enum AccentChoice { Boreal, System, Custom }

public sealed class ReminderSettings
{
    public bool Enabled { get; set; } = true;
    public int IntervalMin { get; set; }
    /// <summary>0 = a nudge with a Done button instead of a timed break.</summary>
    public int DurationSec { get; set; }
    public BreakStyle Style { get; set; } = BreakStyle.Card;
}

public sealed class FocusSettings
{
    public int FocusMin { get; set; } = 25;
    public int ShortBreakMin { get; set; } = 5;
    public int LongBreakMin { get; set; } = 15;
    public int BlocksUntilLong { get; set; } = 4;
}

public sealed class Settings
{
    public ReminderSettings Eyes { get; set; } = new() { IntervalMin = 20, DurationSec = 20, Style = BreakStyle.Card };
    public ReminderSettings Stretch { get; set; } = new() { IntervalMin = 50, DurationSec = 120, Style = BreakStyle.FullScreen };
    public ReminderSettings Water { get; set; } = new() { IntervalMin = 60, DurationSec = 0 };
    public ReminderSettings Posture { get; set; } = new() { IntervalMin = 30, DurationSec = 0, Enabled = false };
    public FocusSettings Focus { get; set; } = new();

    public ThemeChoice Theme { get; set; } = ThemeChoice.System;
    public LangChoice Language { get; set; } = LangChoice.System;
    public AccentChoice Accent { get; set; } = AccentChoice.Boreal;
    /// <summary>#RRGGBB used when Accent is Custom.</summary>
    public string CustomAccent { get; set; } = "#38C8FF";
    public bool IdleResets { get; set; } = true;
    public int IdleMinutes { get; set; } = 5;
    public bool RespectFullScreen { get; set; } = true;
    public bool QuietHoursEnabled { get; set; } = false;
    public int QuietFromMin { get; set; } = 22 * 60;
    public int QuietToMin { get; set; } = 7 * 60;
    public bool Sound { get; set; } = true;
    public bool Strict { get; set; } = false;
    public bool FirstRunDone { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    /// <summary>Closing the window keeps Respiro in the tray (false: closing quits).</summary>
    public bool CloseToTray { get; set; } = true;

    /// <summary>Website blocking (merged from Umbral).</summary>
    public BlockSettings Block { get; set; } = new();

    public ReminderSettings For(ReminderKind k) => k switch
    {
        ReminderKind.Eyes => Eyes,
        ReminderKind.Stretch => Stretch,
        ReminderKind.Water => Water,
        _ => Posture,
    };

    // ---------- persistence ----------

    public static string DataDir { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Respiro");

    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private static string FilePath => Path.Combine(DataDir, "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json);
                if (s != null) { s.Sanitize(); return s; }
            }
        }
        catch { /* corrupt file: start from defaults, the next save replaces it */ }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, FilePath, true);
        }
        catch { }
    }

    private void Sanitize()
    {
        foreach (var r in new[] { Eyes, Stretch, Water, Posture })
        {
            r.IntervalMin = Math.Clamp(r.IntervalMin, 5, 240);
            r.DurationSec = Math.Clamp(r.DurationSec, 0, 900);
        }
        Focus.FocusMin = Math.Clamp(Focus.FocusMin, 5, 120);
        Focus.ShortBreakMin = Math.Clamp(Focus.ShortBreakMin, 1, 30);
        Focus.LongBreakMin = Math.Clamp(Focus.LongBreakMin, 5, 60);
        Focus.BlocksUntilLong = Math.Clamp(Focus.BlocksUntilLong, 2, 8);
        IdleMinutes = Math.Clamp(IdleMinutes, 2, 30);
        QuietFromMin = ((QuietFromMin % 1440) + 1440) % 1440;
        QuietToMin = ((QuietToMin % 1440) + 1440) % 1440;
    }
}
