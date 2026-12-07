using System;
using System.Collections.Generic;
using System.Linq;

namespace Respiro.Core;

public enum BreakKind { Eyes, Stretch, Focus, LongFocus }
public enum FocusPhase { Idle, Focus, Paused, Break }
public enum EngineStatus { Running, Paused, Quiet, FullScreen, Away }

public sealed class BreakRequest
{
    public BreakKind Kind { get; init; }
    public int DurationSec { get; init; }
    public BreakStyle Style { get; init; }
    public IReadOnlyList<ReminderKind> Covers { get; init; } = Array.Empty<ReminderKind>();
    public bool AllowSkip { get; init; } = true;
}

/// <summary>
/// The reminder clock. Counts active seconds per reminder (only while the user is at the
/// screen), decides when a break is due and whether now is a good moment to show it.
/// Runs on the UI thread from a one-second timer; it holds no windows itself.
/// </summary>
public sealed class Engine
{
    public static readonly ReminderKind[] Kinds = { ReminderKind.Eyes, ReminderKind.Stretch, ReminderKind.Water, ReminderKind.Posture };

    public Settings S { get; }
    public StatsStore Stats { get; }

    private readonly Dictionary<ReminderKind, double> _elapsed = Kinds.ToDictionary(k => k, _ => 0.0);
    /// <summary>Time of the last reminder of each kind (used for "it's been 1 h since…").</summary>
    private readonly Dictionary<ReminderKind, DateTime> _lastAt = Kinds.ToDictionary(k => k, _ => DateTime.Now);
    private readonly HashSet<ReminderKind> _snoozed = new();

    private DateTime _last = DateTime.Now;
    private DateTime _lastSave = DateTime.Now;
    private bool _pendingFocusBreak;

    public DateTime? PausedUntil { get; private set; }
    public bool PausedIndefinitely { get; private set; }
    public bool IsPaused => PausedIndefinitely || (PausedUntil is { } u && u > DateTime.Now);

    public bool IsAway { get; private set; }
    public bool IsBusyFullScreen { get; private set; }
    public bool InQuietHours { get; private set; }

    /// <summary>Set by the UI while a break or nudge window is on screen.</summary>
    public bool Presenting { get; set; }

    // Focus blocks
    public FocusPhase Phase { get; private set; } = FocusPhase.Idle;
    public int BlockIndex { get; private set; } = 1;
    private DateTime _phaseEnd;
    private TimeSpan _pausedRemaining;
    private string _blockDay = StatsStore.Key(DateTime.Now);

    /// <summary>Overrides sensors (screenshot mode).</summary>
    public bool Frozen { get; set; }

    public event Action? Ticked;
    public event Action<BreakRequest>? BreakDue;
    public event Action<ReminderKind>? NudgeDue;

    public Engine(Settings s, StatsStore stats)
    {
        S = s;
        Stats = stats;
    }

    // ------------------------------------------------------------------ queries

    public double IntervalSec(ReminderKind k) => S.For(k).IntervalMin * 60.0;
    public double Elapsed(ReminderKind k) => _elapsed[k];
    public double Progress(ReminderKind k) => Math.Clamp(_elapsed[k] / IntervalSec(k), 0, 1);
    public double RemainingSec(ReminderKind k) => Math.Max(0, IntervalSec(k) - _elapsed[k]);
    public bool IsDue(ReminderKind k) => S.For(k).Enabled && _elapsed[k] >= IntervalSec(k);
    public bool IsSnoozed(ReminderKind k) => _snoozed.Contains(k);
    public DateTime LastAt(ReminderKind k) => _lastAt[k];

    public ReminderKind? NextKind
    {
        get
        {
            ReminderKind? best = null;
            double bestRem = double.MaxValue;
            foreach (var k in Kinds)
            {
                if (!S.For(k).Enabled) continue;
                double r = RemainingSec(k);
                if (r < bestRem) { bestRem = r; best = k; }
            }
            return best;
        }
    }

    public EngineStatus Status
    {
        get
        {
            if (IsPaused) return EngineStatus.Paused;
            if (IsAway) return EngineStatus.Away;
            if (InQuietHours) return EngineStatus.Quiet;
            if (S.RespectFullScreen && IsBusyFullScreen) return EngineStatus.FullScreen;
            return EngineStatus.Running;
        }
    }

    public TimeSpan FocusRemaining => Phase switch
    {
        FocusPhase.Focus => _phaseEnd - DateTime.Now > TimeSpan.Zero ? _phaseEnd - DateTime.Now : TimeSpan.Zero,
        FocusPhase.Paused => _pausedRemaining,
        _ => TimeSpan.FromMinutes(S.Focus.FocusMin),
    };

    public double FocusProgress => Phase is FocusPhase.Focus or FocusPhase.Paused
        ? Math.Clamp(1 - FocusRemaining.TotalSeconds / (S.Focus.FocusMin * 60.0), 0, 1)
        : 0;

    public DateTime FocusEndsAt => _phaseEnd;

    public DateTime QuietEndsAt()
    {
        var now = DateTime.Now;
        var end = now.Date.AddMinutes(S.QuietToMin);
        if (end <= now) end = end.AddDays(1);
        return end;
    }

    // ------------------------------------------------------------------ actions

    public void Pause(TimeSpan? span)
    {
        if (span is null) { PausedIndefinitely = true; PausedUntil = null; }
        else { PausedIndefinitely = false; PausedUntil = DateTime.Now + span.Value; }
        Ticked?.Invoke();
    }

    public void Resume()
    {
        PausedIndefinitely = false;
        PausedUntil = null;
        Ticked?.Invoke();
    }

    public void StartFocus()
    {
        RollBlockDay();
        Phase = FocusPhase.Focus;
        _phaseEnd = DateTime.Now.AddMinutes(S.Focus.FocusMin);
        Ticked?.Invoke();
    }

    public void PauseFocus()
    {
        if (Phase != FocusPhase.Focus) return;
        _pausedRemaining = FocusRemaining;
        Phase = FocusPhase.Paused;
        Ticked?.Invoke();
    }

    public void ResumeFocus()
    {
        if (Phase != FocusPhase.Paused) return;
        _phaseEnd = DateTime.Now + _pausedRemaining;
        Phase = FocusPhase.Focus;
        Ticked?.Invoke();
    }

    public void StopFocus()
    {
        Phase = FocusPhase.Idle;
        _pendingFocusBreak = false;
        Ticked?.Invoke();
    }

    /// <summary>"Take it now" from a lane.</summary>
    public void TriggerNow(ReminderKind k)
    {
        if (Presenting) return;
        var r = S.For(k);
        if (r.DurationSec > 0 && k is ReminderKind.Eyes or ReminderKind.Stretch)
            BreakDue?.Invoke(MakeBreak(k == ReminderKind.Eyes ? BreakKind.Eyes : BreakKind.Stretch));
        else
            NudgeDue?.Invoke(k);
    }

    public void FinishBreak(BreakRequest req, bool taken)
    {
        foreach (var k in req.Covers) { _elapsed[k] = 0; _lastAt[k] = DateTime.Now; _snoozed.Remove(k); }
        if (taken) Stats.Today.BreaksTaken++; else Stats.Today.BreaksSkipped++;
        if (req.Kind is BreakKind.Focus or BreakKind.LongFocus) Phase = FocusPhase.Idle;
        Stats.Save();
        Ticked?.Invoke();
    }

    public void SnoozeBreak(BreakRequest req)
    {
        foreach (var k in req.Covers)
        {
            _elapsed[k] = Math.Max(0, IntervalSec(k) - 300);
            _snoozed.Add(k);
        }
        if (req.Kind is BreakKind.Focus or BreakKind.LongFocus)
        {
            // Five more minutes of the block, then the break comes back.
            Phase = FocusPhase.Focus;
            _phaseEnd = DateTime.Now.AddMinutes(5);
            BlockIndex = req.Kind == BreakKind.LongFocus ? S.Focus.BlocksUntilLong : Math.Max(1, BlockIndex - 1);
        }
        Ticked?.Invoke();
    }

    public void FinishNudge(ReminderKind k, bool done)
    {
        if (done)
        {
            _elapsed[k] = 0;
            _lastAt[k] = DateTime.Now;
            _snoozed.Remove(k);
            if (k == ReminderKind.Water) Stats.Today.Water++;
            Stats.Save();
        }
        else
        {
            _elapsed[k] = Math.Max(0, IntervalSec(k) - 600);
            _snoozed.Add(k);
        }
        Ticked?.Invoke();
    }

    /// <summary>Called when an interval changes so a shorter interval doesn't fire instantly.</summary>
    public void ClampToIntervals()
    {
        foreach (var k in Kinds)
            if (_elapsed[k] > IntervalSec(k)) _elapsed[k] = Math.Max(0, IntervalSec(k) - 60);
        Ticked?.Invoke();
    }

    public void ResetCounter(ReminderKind k) { _elapsed[k] = 0; _snoozed.Remove(k); }

    // Screenshot / demo seeding
    internal void Seed(ReminderKind k, double elapsedSec) => _elapsed[k] = elapsedSec;
    internal void SeedFocus(FocusPhase phase, TimeSpan remaining, int block)
    {
        Phase = phase; BlockIndex = block;
        _phaseEnd = DateTime.Now + remaining; _pausedRemaining = remaining;
    }
    internal void SeedStatus(bool away, bool busy, bool quiet) { IsAway = away; IsBusyFullScreen = busy; InQuietHours = quiet; }

    // ------------------------------------------------------------------ clock

    public void Tick()
    {
        var now = DateTime.Now;
        double dt = (now - _last).TotalSeconds;
        _last = now;
        if (Frozen) { Ticked?.Invoke(); return; }

        if (PausedUntil is { } until && until <= now) PausedUntil = null;

        // The PC slept or the process was suspended: treat it like time away.
        if (dt > 90)
        {
            ResetRestKinds();
            dt = 0;
        }
        dt = Math.Clamp(dt, 0, 5);

        double idle = Native.IdleSeconds();
        bool wasAway = IsAway;
        IsAway = S.IdleResets && idle >= S.IdleMinutes * 60;
        if (IsAway && !wasAway) ResetRestKinds();

        IsBusyFullScreen = S.RespectFullScreen && Native.IsBusyFullScreen();
        InQuietHours = S.QuietHoursEnabled && InWindow(now, S.QuietFromMin, S.QuietToMin);

        var today = Stats.Today;
        if (!IsAway && idle < 120) today.ActiveSeconds += dt;

        if (!IsAway && !IsPaused && !Presenting)
            foreach (var k in Kinds)
                if (S.For(k).Enabled) _elapsed[k] += dt;

        // Focus block
        if (Phase == FocusPhase.Focus)
        {
            today.FocusSeconds += dt;
            if (now >= _phaseEnd)
            {
                today.FocusBlocks++;
                Phase = FocusPhase.Break;
                _pendingFocusBreak = true;
            }
        }

        if (CanInterrupt())
        {
            if (_pendingFocusBreak)
            {
                _pendingFocusBreak = false;
                bool longBreak = BlockIndex >= S.Focus.BlocksUntilLong;
                var req = MakeFocusBreak(longBreak);
                BlockIndex = longBreak ? 1 : BlockIndex + 1;
                BreakDue?.Invoke(req);
            }
            else
            {
                FireDue();
            }
        }

        if ((now - _lastSave).TotalSeconds >= 60)
        {
            _lastSave = now;
            Stats.Save();
        }

        Ticked?.Invoke();
    }

    private bool CanInterrupt() =>
        !Presenting && !IsPaused && !IsAway && !InQuietHours && !(S.RespectFullScreen && IsBusyFullScreen);

    private void FireDue()
    {
        var timed = Kinds.Where(k => IsDue(k) && S.For(k).DurationSec > 0 && k is ReminderKind.Eyes or ReminderKind.Stretch).ToList();
        if (timed.Count > 0)
        {
            var main = timed.OrderByDescending(k => S.For(k).DurationSec).First();
            BreakDue?.Invoke(MakeBreak(main == ReminderKind.Eyes ? BreakKind.Eyes : BreakKind.Stretch));
            return;
        }
        var nudge = Kinds.FirstOrDefault(k => IsDue(k));
        if (IsDue(nudge)) NudgeDue?.Invoke(nudge);
    }

    private BreakRequest MakeBreak(BreakKind kind)
    {
        var covers = new List<ReminderKind>();
        if (kind == BreakKind.Eyes) covers.Add(ReminderKind.Eyes);
        else
        {
            covers.Add(ReminderKind.Stretch);
            covers.Add(ReminderKind.Eyes);
            covers.Add(ReminderKind.Posture);
        }
        var r = S.For(kind == BreakKind.Eyes ? ReminderKind.Eyes : ReminderKind.Stretch);
        return new BreakRequest
        {
            Kind = kind,
            DurationSec = Math.Max(5, r.DurationSec),
            Style = r.Style,
            Covers = covers,
            AllowSkip = !(S.Strict && r.Style == BreakStyle.FullScreen),
        };
    }

    private BreakRequest MakeFocusBreak(bool longBreak) => new()
    {
        Kind = longBreak ? BreakKind.LongFocus : BreakKind.Focus,
        DurationSec = (longBreak ? S.Focus.LongBreakMin : S.Focus.ShortBreakMin) * 60,
        Style = BreakStyle.FullScreen,
        Covers = longBreak
            ? new[] { ReminderKind.Eyes, ReminderKind.Stretch, ReminderKind.Posture }
            : new[] { ReminderKind.Eyes, ReminderKind.Posture },
        AllowSkip = !S.Strict,
    };

    private void ResetRestKinds()
    {
        foreach (var k in new[] { ReminderKind.Eyes, ReminderKind.Stretch, ReminderKind.Posture })
        {
            _elapsed[k] = 0;
            _snoozed.Remove(k);
        }
    }

    private void RollBlockDay()
    {
        string key = StatsStore.Key(DateTime.Now);
        if (key != _blockDay) { _blockDay = key; BlockIndex = 1; }
    }

    public static bool InWindow(DateTime now, int fromMin, int toMin)
    {
        int m = now.Hour * 60 + now.Minute;
        if (fromMin == toMin) return false;
        return fromMin < toMin ? m >= fromMin && m < toMin : m >= fromMin || m < toMin;
    }
}
