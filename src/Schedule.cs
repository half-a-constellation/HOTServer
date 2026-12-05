// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using Steamworks;

public partial class HOTServerPlugin
{
    const string DefaultLeads = "15,5,1";
    static readonly string[] DayKeys = { "sun", "mon", "tue", "wed", "thu", "fri", "sat" };
    static readonly int[] WaitSteps = { 30, 60, 120, 240 };
    static readonly int[] LeadSteps = { 30, 15, 5, 1 };

    ConfigEntry<bool> _restartEnabled, _smartRestart, _restartWarnings;
    ConfigEntry<int> _smartRestartMaxWait;
    ConfigEntry<string> _restartTimes, _restartDays, _restartWarnLeads, _restartWarnMessage;
    DateTime _nextRestart = DateTime.MaxValue;
    readonly HashSet<int> _warned = new HashSet<int>();
    bool _waitLogged;

    void BindSchedule()
    {
        _restartEnabled      = Config.Bind("Schedule", "RestartEnabled", false, "Restart the server at RestartTimes on RestartDays. Needs CrashDetection.");
        _restartTimes        = Config.Bind("Schedule", "RestartTimes", "04:00", "Format: HH:MM (24h). Comma separated for several times a day, e.g. 04:00,16:00");
        _restartDays         = Config.Bind("Schedule", "RestartDays", "daily", "daily, or comma separated days, e.g. mon,thu (one day = weekly)");
        _smartRestart        = Config.Bind("Schedule", "SmartRestart", true, "Scheduled restarts wait until the server is empty, up to SmartRestartMaxWait minutes.");
        _smartRestartMaxWait = Config.Bind("Schedule", "SmartRestartMaxWait", 120, "Longest wait for an empty server before restarting anyway, in minutes: 30, 60, 120 or 240.");
        _restartWarnings     = Config.Bind("Schedule", "RestartWarnings", true, "Warn players in chat before a scheduled restart.");
        _restartWarnLeads    = Config.Bind("Schedule", "RestartWarnLeads", DefaultLeads, "Minutes before the restart to send a warning, comma separated, from 30,15,5,1.");
        _restartWarnMessage  = Config.Bind("Schedule", "RestartWarnMessage", "Restart due in {time}.",
                                   "Restart warning. {time} is replaced with the time left.");
    }

    void NormalizeSchedule()
    {
        if (TryParseTimes(_restartTimes.Value, out var times)) _restartTimes.Value = FormatTimes(times);
        else { Logger.LogWarning($"Bad RestartTimes '{_restartTimes.Value}', reset to default"); _restartTimes.Value = (string)_restartTimes.DefaultValue; }

        if (TryParseDays(_restartDays.Value, out var days)) _restartDays.Value = FormatDays(days);
        else { Logger.LogWarning($"Bad RestartDays '{_restartDays.Value}', reset to default"); _restartDays.Value = (string)_restartDays.DefaultValue; }

        if (!WaitSteps.Contains(_smartRestartMaxWait.Value)) _smartRestartMaxWait.Value = (int)_smartRestartMaxWait.DefaultValue;

        var leadsText = _restartWarnLeads.Value.Trim();
        if (TryParseLeads(leadsText, out var leads)) _restartWarnLeads.Value = string.Join(",", leads);
        else
        {
            if (leadsText.Length == 0) _restartWarnings.Value = false;
            _restartWarnLeads.Value = DefaultLeads;
        }

        if (!_crashDetection.Value && _restartEnabled.Value) _restartEnabled.Value = false;
    }

    static bool TryParseTimes(string text, out TimeSpan[] times)
    {
        times = null;
        var list = new List<TimeSpan>();
        foreach (var part in text.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!DateTime.TryParseExact(part, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) return false;
            if (!list.Contains(time.TimeOfDay)) list.Add(time.TimeOfDay);
        }
        if (list.Count == 0) return false;
        list.Sort();
        times = list.ToArray();
        return true;
    }

    static string FormatTimes(TimeSpan[] times) => string.Join(",", times.Select(time => time.ToString(@"hh\:mm")));

    static bool TryParseDays(string text, out bool[] days)
    {
        days = new bool[7];
        var value = text.Trim().ToLowerInvariant();
        if (value == "daily" || value == "everyday" || value == "*") { for (int i = 0; i < 7; i++) days[i] = true; return true; }
        bool any = false;
        foreach (var part in value.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            int i = part.Length >= 3 ? Array.IndexOf(DayKeys, part.Substring(0, 3)) : -1;
            if (i < 0) return false;
            days[i] = any = true;
        }
        return any;
    }

    static string FormatDays(bool[] days) => days.All(day => day)
        ? "daily"
        : string.Join(",", Enumerable.Range(1, 7).Select(i => i % 7).Where(i => days[i]).Select(i => DayKeys[i]));

    static bool TryParseLeads(string text, out int[] leads)
    {
        leads = new int[0];
        var list = new List<int>();
        foreach (var part in text.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!int.TryParse(part, out var minutes) || !LeadSteps.Contains(minutes)) return false;
            if (!list.Contains(minutes)) list.Add(minutes);
        }
        leads = list.OrderByDescending(minutes => minutes).ToArray();
        return leads.Length > 0;
    }

    void ScheduleRestart()
    {
        _nextRestart = DateTime.MaxValue;
        _warned.Clear();
        _waitLogged = false;
        if (!_restartEnabled.Value) return;
        if (!TryParseTimes(_restartTimes.Value, out var times) || !TryParseDays(_restartDays.Value, out var days)) return;

        var after = DateTime.Now.AddMinutes(1);
        for (int d = 0; d <= 7 && _nextRestart == DateTime.MaxValue; d++)
        {
            var date = DateTime.Today.AddDays(d);
            if (!days[(int)date.DayOfWeek]) continue;
            foreach (var time in times)
                if (date.Add(time) > after) { _nextRestart = date.Add(time); break; }
        }
        Logger.LogInfo($"Next restart: {_nextRestart:yyyy-MM-dd HH:mm}");
    }

    int OthersOnline() => TryGetOwnedServer(out var id) ? Math.Max(0, SteamMatchmaking.GetNumLobbyMembers(id) - 1) : 0;

    DateTime RestartDeadline => _nextRestart == DateTime.MaxValue || !_smartRestart.Value
        ? _nextRestart
        : _nextRestart.AddMinutes(Math.Max(0, _smartRestartMaxWait.Value));

    bool TickSchedule()
    {
        if (_nextRestart == DateTime.MaxValue) return false;
        var now = DateTime.Now;
        int others = OthersOnline();
        var deadline = RestartDeadline;
        if (_restartWarnings.Value && others > 0) WarnRestart(now, deadline);
        if (now < _nextRestart) return false;
        if (_smartRestart.Value && others > 0 && now < deadline)
        {
            if (!_waitLogged) Logger.LogInfo($"Restart due, waiting for an empty server (at most until {deadline:HH:mm}).");
            _waitLogged = true;
            return false;
        }
        Logger.LogInfo("Scheduled restart.");
        Quit(intentionalStop: false);
        return true;
    }

    void WarnRestart(DateTime now, DateTime deadline)
    {
        var left = deadline - now;
        if (left <= TimeSpan.Zero || !TryParseLeads(_restartWarnLeads.Value, out var leads)) return;
        bool due = false;
        foreach (var lead in leads)
            if (left.TotalMinutes <= lead && _warned.Add(lead)) due = true;
        if (!due) return;
        int minutes = Math.Max(1, (int)Math.Ceiling(left.TotalMinutes));
        var text = _restartWarnMessage.Value.Replace("{time}", minutes == 1 ? "1 minute" : $"{minutes} minutes");
        var result = Say(text);
        if (result != "OK") Logger.LogWarning("Restart warning: " + result);
    }
}
