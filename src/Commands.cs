// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class HOTServerPlugin
{
    const string Help =
        "status | players | roster | config | set <key> <value> | tag <add|remove> <tag> | chat [after-id] | say <text> | " +
        "tell <steamid> <text> | kick|ban|unban|mute|unmute <steamid> | bans | mutes | requests | accept|deny <steamid> | " +
        "reports | dismiss <id> | portrait <steamid> [retake] | restart | stop";

    string Handle(string line)
    {
        var parts = line.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "";
        var command = parts[0].ToLowerInvariant();
        var rest = parts.Length > 1 ? parts[1].Trim() : "";
        switch (command)
        {
            case "help":     return Help;
            case "status":   return Status();
            case "players":  return Players();
            case "roster":   return Roster();
            case "config":   return ConfigLine();
            case "set":      return Set(rest);
            case "tag":      return Tag(rest);
            case "chat":     return ChatLog(rest);
            case "say":      return Say(rest);
            case "tell":
            {
                var split = rest.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
                return Tell(split.Length > 0 ? split[0] : "", split.Length > 1 ? split[1] : "");
            }
            case "kick":
            case "ban":
            case "unban":
            case "mute":
            case "unmute":   return Moderate(command, rest);
            case "bans":     return BanList();
            case "mutes":    return MuteList();
            case "requests": return Requests();
            case "accept":   return Answer(rest, true);
            case "deny":     return Answer(rest, false);
            case "reports":  return Reports();
            case "dismiss":  return Dismiss(rest);
            case "portrait": return Portrait(rest);
            case "restart":  Quit(intentionalStop: false); return "OK";
            case "stop":     Quit(intentionalStop: true); return "OK";
            case "start":    return "ERR HOTServer is already running";
            default:         return "ERR unknown command (try: help)";
        }
    }

    static string Quote(string text) => "\"" + Clean(text).Replace('"', '\'') + "\"";

    string Status()
    {
        var fps = (1f / Time.smoothDeltaTime).ToString("F1", CultureInfo.InvariantCulture);
        var uptime = (long)(DateTime.UtcNow - _startedAt).TotalSeconds;
        var status = new StringBuilder();
        status.AppendLine($"running=true scene={SceneManager.GetActiveScene().buildIndex} fps={fps} batchmode={Bool(Application.isBatchMode)} " +
                          $"uptime={uptime} headless={Bool(!HasGraphics)} window={WindowState()}");
        status.AppendLine(_nextRestart == DateTime.MaxValue ? "restart=off" : $"restart={_nextRestart:yyyy-MM-dd HH:mm}");
        if (TryGetOwnedServer(out var id))
            status.Append($"server={id.m_SteamID} members={SteamMatchmaking.GetNumLobbyMembers(id)}/{SteamMatchmaking.GetLobbyMemberLimit(id)} " +
                          $"name={Quote(SteamMatchmaking.GetLobbyData(id, "Name"))}");
        else
            status.Append($"server=none inmenu={Bool(_inMenu)} attempts={_attempts}");
        return status.ToString();
    }

    string Players()
    {
        if (!TryGetOwnedServer(out var id)) return "ERR HOTServer is starting up.";
        int count = SteamMatchmaking.GetNumLobbyMembers(id);
        var players = new StringBuilder($"{count} member(s)");
        for (int i = 0; i < count; i++)
        {
            var member = SteamMatchmaking.GetLobbyMemberByIndex(id, i);
            players.Append($"\n{member.m_SteamID} {SteamFriends.GetFriendPersonaName(member)}");
        }
        return players.ToString();
    }

    string ConfigLine() => string.Join(" ",
        $"name={Quote(_name.Value)}",
        $"maxplayers={_maxPlayers.Value}",
        $"public={Bool(_public.Value)}",
        $"voicechat={Bool(_voiceChat.Value)}",
        $"requesttojoin={Bool(_requestToJoin.Value)}",
        $"tags={(_tags.Value.Length > 0 ? _tags.Value : "(none)")}",
        $"welcomemessageenabled={Bool(_welcomeMessageEnabled.Value)}",
        $"welcomemessage={Quote(_welcomeMessage.Value)}",
        $"port={_port.Value}",
        $"targetfps={_targetFps.Value}",
        $"showlaunchnotice={Bool(_showLaunchNotice.Value)}",
        $"crashdetection={Bool(_crashDetection.Value)}",
        $"restartenabled={Bool(_restartEnabled.Value)}",
        $"restarttimes={_restartTimes.Value}",
        $"restartdays={_restartDays.Value}",
        $"smartrestart={Bool(_smartRestart.Value)}",
        $"smartrestartmaxwait={_smartRestartMaxWait.Value}",
        $"restartwarnings={Bool(_restartWarnings.Value)}",
        $"restartwarnleads={_restartWarnLeads.Value}",
        $"restartwarnmessage={Quote(_restartWarnMessage.Value)}",
        $"headless={Bool(_headless.Value)}",
        $"portraits={Bool(_portraits.Value)}",
        $"showwindow={Bool(_showWindow.Value)}");

    string Tag(string rest)
    {
        var parts = rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var operation = parts.Length > 0 ? parts[0].ToLowerInvariant() : "";
        if (parts.Length < 2 || (operation != "add" && operation != "remove"))
            return "ERR usage: tag <add|remove> <tag>   (tags: " + string.Join(",", TagKeys) + ")";
        var tag = parts[1].ToLowerInvariant();
        if (!TagKeys.Contains(tag)) return "ERR unknown tag (tags: " + string.Join(",", TagKeys) + ")";
        var current = TagSet().ToList();
        if (operation == "add") { if (!current.Contains(tag)) current.Add(tag); }
        else current.Remove(tag);
        _tags.Value = string.Join(",", TagKeys.Where(current.Contains));
        PushLive("tags");
        return "OK";
    }

    string Set(string rest)
    {
        var parts = rest.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return "ERR usage: set <key> <value>";
        var key = parts[0].ToLowerInvariant();
        var value = parts[1].Trim();
        switch (key)
        {
            case "name":
                _name.Value = value;
                break;
            case "maxplayers":
                if (!int.TryParse(value, out var maxPlayers) || maxPlayers < 1 || maxPlayers > MaxPlayersLimit) return "ERR maxplayers must be 1-128";
                _maxPlayers.Value = maxPlayers;
                break;
            case "public":                _public.Value = ParseBool(value); break;
            case "voicechat":             _voiceChat.Value = ParseBool(value); break;
            case "requesttojoin":         _requestToJoin.Value = ParseBool(value); break;
            case "welcomemessageenabled": _welcomeMessageEnabled.Value = ParseBool(value); break;
            case "welcomemessage":        _welcomeMessage.Value = value; break;
            case "port":
                if (!int.TryParse(value, out var port) || port < 1 || port > 65535) return "ERR port must be 1-65535";
                _port.Value = port;
                break;
            case "targetfps":
                if (!int.TryParse(value, out var fps) || !FpsSteps.Contains(fps)) return "ERR targetfps must be 10-60 in steps of 5";
                _targetFps.Value = fps;
                ApplyPerf();
                break;
            case "showlaunchnotice":      _showLaunchNotice.Value = ParseBool(value); break;
            case "crashdetection":
                _crashDetection.Value = ParseBool(value);
                if (!_crashDetection.Value) _restartEnabled.Value = false;
                ScheduleRestart();
                break;
            case "restartenabled":
                _restartEnabled.Value = ParseBool(value);
                if (_restartEnabled.Value) _crashDetection.Value = true;
                ScheduleRestart();
                break;
            case "restarttimes":
                if (!TryParseTimes(value, out var times)) return "ERR restarttimes must be HH:MM (24h), comma separated";
                _restartTimes.Value = FormatTimes(times);
                ScheduleRestart();
                break;
            case "restartdays":
                if (!TryParseDays(value, out var days)) return "ERR restartdays must be daily, or days like mon,thu";
                _restartDays.Value = FormatDays(days);
                ScheduleRestart();
                break;
            case "smartrestart":
                _smartRestart.Value = ParseBool(value);
                _waitLogged = false;
                break;
            case "smartrestartmaxwait":
                if (!int.TryParse(value, out var wait) || !WaitSteps.Contains(wait)) return "ERR smartrestartmaxwait must be 30, 60, 120 or 240";
                _smartRestartMaxWait.Value = wait;
                break;
            case "restartwarnings":       _restartWarnings.Value = ParseBool(value); break;
            case "restartwarnleads":
            {
                var leadsText = value.ToLowerInvariant();
                if (leadsText == "off" || leadsText == "none")
                {
                    _restartWarnings.Value = false;
                    _restartWarnLeads.Value = DefaultLeads;
                }
                else if (TryParseLeads(leadsText, out var leads)) _restartWarnLeads.Value = string.Join(",", leads);
                else return "ERR restartwarnleads must be minutes from 30,15,5,1, comma separated, or off";
                _warned.Clear();
                break;
            }
            case "restartwarnmessage":    _restartWarnMessage.Value = value; break;
            case "headless":
                _headless.Value = ParseBool(value);
                if (_headless.Value) _portraits.Value = false;
                break;
            case "portraits":
                _portraits.Value = ParseBool(value);
                if (_portraits.Value) _headless.Value = false;
                break;
            case "showwindow":            _showWindow.Value = ParseBool(value); break;
            default:                      return "ERR unknown key";
        }
        PushLive(key);
        return "OK";
    }
}
