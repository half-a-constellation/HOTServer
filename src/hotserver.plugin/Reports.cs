// SPDX-License-Identifier: AGPL-3.0-or-later
using System.Collections.Generic;
using System.Linq;

public partial class HOTServerPlugin
{
    class Report
    {
        public int Id;
        public long Time;
        public string Reporter, SteamId, Name, Reason, Explanation;
    }

    readonly List<Report> _reports = new List<Report>();
    int _reportId;

    internal void OnReport(string reporter, string steamId, string name, string reason, string explanation)
    {
        if (Data?.BanData?.BanServerPlayers.Contains(steamId) == true) return;
        _reports.Add(new Report
        {
            Id = ++_reportId, Time = UnixNow, Reporter = reporter, SteamId = steamId, Name = name, Reason = reason, Explanation = explanation
        });
        if (_reports.Count > 200) _reports.RemoveAt(0);
    }

    string Reports() => string.Join("\n", _reports.Select(r =>
        string.Join("\t", r.Id.ToString(), r.Time.ToString(), Clean(Plain(r.Reporter)), r.SteamId, Clean(Plain(r.Name)), r.Reason, Clean(Plain(r.Explanation)))));

    string Dismiss(string arg)
    {
        if (!int.TryParse(arg, out var id)) return "ERR usage: dismiss <id>";
        return _reports.RemoveAll(report => report.Id == id) > 0 ? "OK" : "ERR Report no longer exists";
    }
}
