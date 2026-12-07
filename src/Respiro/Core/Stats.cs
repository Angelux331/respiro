using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Respiro.Core;

public sealed class DayStats
{
    public string Date { get; set; } = "";
    public double ActiveSeconds { get; set; }
    public double FocusSeconds { get; set; }
    public int BreaksTaken { get; set; }
    public int BreaksSkipped { get; set; }
    public int Water { get; set; }
    public int FocusBlocks { get; set; }
}

/// <summary>Daily history, kept for 60 days in stats.json next to the settings.</summary>
public sealed class StatsStore
{
    public List<DayStats> Days { get; set; } = new();

    private static string FilePath => Path.Combine(Settings.DataDir, "stats.json");

    public static string Key(DateTime d) => d.ToString("yyyy-MM-dd");

    public DayStats Today => For(DateTime.Now);

    public DayStats For(DateTime d)
    {
        string k = Key(d);
        var day = Days.FirstOrDefault(x => x.Date == k);
        if (day == null)
        {
            day = new DayStats { Date = k };
            Days.Add(day);
            Days.Sort((a, b) => string.CompareOrdinal(a.Date, b.Date));
            if (Days.Count > 60) Days.RemoveRange(0, Days.Count - 60);
        }
        return day;
    }

    /// <summary>The last 7 days ending today, oldest first, without creating empty records.</summary>
    public IReadOnlyList<(DateTime Date, DayStats? Stats)> LastWeek()
    {
        var list = new List<(DateTime, DayStats?)>();
        for (int i = 6; i >= 0; i--)
        {
            var d = DateTime.Today.AddDays(-i);
            list.Add((d, Days.FirstOrDefault(x => x.Date == Key(d))));
        }
        return list;
    }

    public static StatsStore Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<StatsStore>(File.ReadAllText(FilePath), Settings.Json) ?? new StatsStore();
        }
        catch { }
        return new StatsStore();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Settings.DataDir);
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Settings.Json));
            File.Move(tmp, FilePath, true);
        }
        catch { }
    }
}
