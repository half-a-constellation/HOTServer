// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PurrNet;
using UnityEngine;

public partial class HOTServerPlugin
{
    readonly Dictionary<string, long> _joined = new Dictionary<string, long>();
    readonly Dictionary<string, string> _names = new Dictionary<string, string>();
    float _nextTrack;

    static PlayerPanelController Panel => NetworkSingleton<PlayerPanelController>.I;

    void TickPlayers()
    {
        TickWelcomes();
        TickPortraits();
        TickMuteReminders();
        if (Time.realtimeSinceStartup < _nextTrack) return;
        _nextTrack = Time.realtimeSinceStartup + 1f;
        if (!TryGetOwnedServer(out _)) { _joined.Clear(); return; }
        var panel = Panel;
        if (panel == null) return;
        var ids = panel.PlayerSteamIDs;
        var own = OwnSteamId;
        for (int i = 0; i < ids.Count; i++)
        {
            var id = ids[i];
            if (id == own || id == panel.HostId) continue;
            if (i < panel.IDInfos.Count) _names[id] = Utf16(panel.IDInfos[i].Name);
            if (_joined.ContainsKey(id)) continue;
            _joined[id] = UnixNow;
            OnFirstSeen(id);
        }
        foreach (var id in _joined.Keys.Where(k => !ids.Contains(k)).ToList()) _joined.Remove(id);
    }

    internal string SteamIdOf(PlayerID player)
    {
        var panel = Panel;
        if (panel == null) return null;
        for (int i = 0; i < panel.PlayerIDs.Count && i < panel.PlayerSteamIDs.Count; i++)
            if (panel.PlayerIDs[i] == player) return panel.PlayerSteamIDs[i];
        return null;
    }

    int OnlineIndex(string steamId)
    {
        var panel = Panel;
        return panel == null || !TryGetOwnedServer(out _) ? -1 : panel.PlayerSteamIDs.IndexOf(steamId);
    }

    string Roster()
    {
        var panel = Panel;
        if (panel == null || !TryGetOwnedServer(out _)) return "";
        var colors = ScriptableSingleton<GameSettings>.I?.IDCardColors;
        var own = OwnSteamId;
        var started = new DateTimeOffset(_startedAt).ToUnixTimeSeconds();
        var lines = new List<string>();
        bool hostListed = false;
        for (int i = 0; i < panel.PlayerSteamIDs.Count; i++)
        {
            var id = panel.PlayerSteamIDs[i];
            bool host = id == own || id == panel.HostId;
            if (host && hostListed) continue;
            hostListed |= host;
            var info = i < panel.IDInfos.Count ? panel.IDInfos[i] : default;
            var status = i < panel.PlayerStatuses.Count ? panel.PlayerStatuses[i].ToString() : "Online";
            var pomo = i < panel.PomoShows.Count && panel.PomoShows[i];
            var color = colors != null && colors.Count > 0
                ? "#" + ColorUtility.ToHtmlStringRGB(colors[Math.Abs(info.IDCardColorIndex) % colors.Count])
                : "#EA9487";
            long joined = started;
            if (!host && !_joined.TryGetValue(id, out joined)) _joined[id] = joined = UnixNow;
            var line = string.Join("\t", id, Clean(Plain(Utf16(info.Name))), joined.ToString(), status, pomo ? "1" : "0", color,
                info.IsGold ? "1" : "0", !host && IsMuted(id) ? "1" : "0", Clean(Plain(Utf16(info.DateOfBirth))), Clean(Plain(Utf16(info.HoroscopeSign))),
                Clean(Plain(Utf16(info.Location))), Clean(Plain(Utf16(info.AreaOfStudy))), Clean(Plain(Utf16(info.FavoriteQuote))), host ? "1" : "0");
            if (host) lines.Insert(0, line);
            else lines.Add(line);
        }
        if (!hostListed)
            lines.Insert(0, string.Join("\t", own, Clean(NetworkSingleton<TextChannelManager>.I?.UserName ?? "Server"), started.ToString(),
                "Online", "0", "#EA9487", "0", "0", "", "", "", "", "", "1"));
        return string.Join("\n", lines);
    }
}
