// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Steamworks;
using UnityEngine;

public partial class HOTServerPlugin
{
    const float MuteReminderEvery = 60f;
    ConfigEntry<string> _muted;
    readonly HashSet<string> _mutedIds = new HashSet<string>();
    readonly HashSet<string> _muteReminders = new HashSet<string>();
    readonly Dictionary<string, float> _muteReminded = new Dictionary<string, float>();

    void BindModeration()
    {
        _muted = Config.Bind("Moderation", "Muted", "", "Steam IDs muted server-wide, comma separated. Their chat messages are dropped for everyone.");
        foreach (var id in _muted.Value.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)) _mutedIds.Add(id);
    }

    internal bool IsMuted(string steamId) => _mutedIds.Contains(steamId);

    void TickMuteReminders()
    {
        if (_muteReminders.Count == 0) return;
        foreach (var steamId in _muteReminders.ToList())
        {
            _muteReminders.Remove(steamId);
            if (!IsMuted(steamId)) continue;
            if (_muteReminded.TryGetValue(steamId, out var last) && Time.realtimeSinceStartup - last < MuteReminderEvery) continue;
            _muteReminded[steamId] = Time.realtimeSinceStartup;
            var result = Tell(steamId, "You're muted. Nobody can see your messages.");
            if (result != "OK") Logger.LogWarning("Mute reminder: " + result);
        }
    }

    static DataManager Data => MonoSingleton<DataManager>.I;

    string NameOf(string steamId)
    {
        var panel = Panel;
        if (panel != null)
        {
            int i = panel.PlayerSteamIDs.IndexOf(steamId);
            if (i >= 0 && i < panel.IDInfos.Count) return Utf16(panel.IDInfos[i].Name);
        }
        if (_names.TryGetValue(steamId, out var name)) return name;
        var bans = Data?.BanData;
        if (bans != null)
        {
            int i = bans.BanServerPlayers.IndexOf(steamId);
            if (i >= 0 && i < bans.BanServerPlayerNicks.Count) return bans.BanServerPlayerNicks[i];
        }
        try
        {
            if (ulong.TryParse(steamId, out var raw))
            {
                var persona = SteamFriends.GetFriendPersonaName(new CSteamID(raw));
                if (!string.IsNullOrEmpty(persona) && persona != "[unknown]") return persona;
            }
        }
        catch { }
        return "";
    }

    void Kick(int index) =>
        NetworkSingleton<TextChannelManager>.I.MainPlayerController.BanRPC(Panel.PlayerIDs[index], isFirstBan: true);

    string Moderate(string command, string steamId)
    {
        if (!ulong.TryParse(steamId, out _)) return $"ERR usage: {command} <steamid>";
        if (steamId == OwnSteamId) return "ERR You can't do that to the server";
        switch (command)
        {
            case "kick":
            {
                int i = OnlineIndex(steamId);
                if (i < 0) return "ERR Player is not on the server";
                var name = NameOf(steamId);
                Kick(i);
                AddChat("event", "", steamId, $"{Plain(name)} was kicked.");
                return "OK";
            }
            case "ban":
            {
                var data = Data;
                if (data?.BanData == null) return "ERR Ban list isn't loaded yet. Try again in a moment";
                var name = NameOf(steamId);
                if (!data.BanData.BanServerPlayers.Contains(steamId))
                {
                    data.BanData.BanServerPlayers.Add(steamId);
                    data.BanData.BanServerPlayerNicks.Add(name);
                    data.SaveBanData();
                }
                int i = OnlineIndex(steamId);
                if (i >= 0)
                {
                    Kick(i);
                    AddChat("event", "", steamId, $"{Plain(name)} was banned.");
                }
                return "OK";
            }
            case "unban":
            {
                var data = Data;
                if (data?.BanData == null) return "ERR Ban list isn't loaded yet. Try again in a moment";
                int i = data.BanData.BanServerPlayers.IndexOf(steamId);
                if (i < 0) return "ERR Player is not banned";
                data.BanData.BanServerPlayers.RemoveAt(i);
                if (i < data.BanData.BanServerPlayerNicks.Count) data.BanData.BanServerPlayerNicks.RemoveAt(i);
                data.SaveBanData();
                return "OK";
            }
            case "mute":
            case "unmute":
            {
                var name = NameOf(steamId);
                if (name.Length > 0) _names[steamId] = name;
                if (command == "mute") _mutedIds.Add(steamId);
                else if (!_mutedIds.Remove(steamId)) return "ERR Player is not muted";
                _muted.Value = string.Join(",", _mutedIds);
                _muteReminders.Remove(steamId);
                if (command == "mute") _muteReminded[steamId] = Time.realtimeSinceStartup;
                else _muteReminded.Remove(steamId);
                if (OnlineIndex(steamId) >= 0)
                    Tell(steamId, command == "mute"
                        ? "You've been muted by the server. Your messages won't be shown to anyone."
                        : "You can chat again.");
                return "OK";
            }
        }
        return null;
    }

    string BanList()
    {
        var bans = Data?.BanData;
        if (bans == null) return "";
        return string.Join("\n", bans.BanServerPlayers.Select((id, i) =>
            $"{id}\t{Clean(Plain(i < bans.BanServerPlayerNicks.Count ? bans.BanServerPlayerNicks[i] : NameOf(id)))}"));
    }

    string MuteList() => string.Join("\n", _mutedIds.Select(id => $"{id}\t{Clean(Plain(NameOf(id)))}"));
}
