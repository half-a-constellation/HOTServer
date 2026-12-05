// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using PurrNet;
using PurrNet.Modules;
using PurrNet.Packing;
using PurrNet.Transports;
using Steamworks;
using UnityEngine;

public partial class HOTServerPlugin
{
    const int ChatLimit = 500;
    const int MessageLimit = 250;
    const string ServerName = "Server";
    const string ServerWireName = "</color><color=#FFFFFF>" + ServerName;

    class ChatLine
    {
        public long Id, Time;
        public string Kind, Name, SteamId, Text;
    }

    readonly List<ChatLine> _chat = new List<ChatLine>();
    long _chatId;
    readonly List<(float at, string name)> _welcomes = new List<(float, string)>();

    static long UnixNow => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    static long UnixMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    static string Clean(string text) => text == null ? "" : text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
    internal static string Utf16(byte[] bytes) => bytes == null ? "" : Encoding.Unicode.GetString(bytes);

    static readonly Regex RichText = new Regex(
        @"</?(?:color|b|i|u|s|size|sup|sub|mark|font|material|sprite|alpha|noparse|nobr|lowercase|uppercase|smallcaps|voffset|cspace|mspace|pos|indent|line-height|link|style|gradient|rotate|space|width|align|margin)(?:=[^>]*)?>|<#[0-9a-fA-F]{3,8}>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static string Plain(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var plain = RichText.Replace(text, "").Trim();
        return plain.Length > 0 ? plain : text;
    }

    static string OwnSteamId
    {
        get { try { return SteamUser.GetSteamID().ToString(); } catch { return ""; } }
    }

    void AddChat(string kind, string name, string steamId, string text)
    {
        name = name ?? "";
        text = text ?? "";
        long now = UnixMs;
        for (int i = _chat.Count - 1; i >= 0 && now - _chat[i].Time < 3000; i--)
            if (_chat[i].Name == name && _chat[i].Text == text) return;
        _chat.Add(new ChatLine { Id = ++_chatId, Time = now, Kind = kind, Name = name, SteamId = steamId ?? "", Text = text });
        if (_chat.Count > ChatLimit) _chat.RemoveAt(0);
        if (!string.IsNullOrEmpty(steamId) && name.Length > 0) _names[steamId] = name;
    }

    internal void OnChat(string name, string steamId, string text, bool isLocal)
    {
        bool server = name == ServerWireName;
        AddChat(isLocal ? "local" : server ? "server" : "msg", server ? ServerName : name, steamId, text);
    }

    internal void OnMutedChat(string steamId, string text)
    {
        AddChat("muted", NameOf(steamId), steamId, text);
        _muteReminders.Add(steamId);
    }

    internal void OnNotification(string text)
    {
        text = Regex.Replace(text ?? "", "<[^>]*>", "").Trim();
        if (text.Length > 0) AddChat("event", "", "", text);
    }

    void DropLastEvent()
    {
        if (_chat.Count > 0 && _chat[_chat.Count - 1].Kind == "event") _chat.RemoveAt(_chat.Count - 1);
    }

    internal void OnJoined(string name)
    {
        if (string.IsNullOrEmpty(name)) return;
        if (name == NetworkSingleton<TextChannelManager>.I?.UserName) { DropLastEvent(); return; }
        if (!_welcomeMessageEnabled.Value) return;
        _welcomes.Add((Time.realtimeSinceStartup + 4f, name));
    }

    internal void OnLeft(string steamId, string name)
    {
        if (steamId == OwnSteamId) return;
        AddChat("event", "", steamId, $"{Plain(name)} has left the server.");
    }

    void TickWelcomes()
    {
        for (int i = 0; i < _welcomes.Count;)
        {
            if (Time.realtimeSinceStartup < _welcomes[i].at) { i++; continue; }
            var name = _welcomes[i].name;
            _welcomes.RemoveAt(i);
            var result = Say(_welcomeMessage.Value.Replace("{name}", Plain(name)));
            if (result != "OK") Logger.LogWarning("Welcome: " + result);
        }
    }

    string Say(string text)
    {
        text = (text ?? "").Trim();
        if (text.Length == 0) return "ERR usage: say <text>";
        var chat = NetworkSingleton<TextChannelManager>.I;
        if (chat == null || !TryGetOwnedServer(out _)) return "ERR HOTServer is starting up.";
        if (text.Length > MessageLimit) text = text.Substring(0, MessageLimit);
        chat.SendMessageAsync(Encoding.Unicode.GetBytes(text), Encoding.Unicode.GetBytes(ServerWireName), false, Vector3.zero, OwnSteamId);
        AddChat("server", ServerName, OwnSteamId, text);
        return "OK";
    }

    string Tell(string steamId, string text)
    {
        text = (text ?? "").Trim();
        if (!ulong.TryParse(steamId, out _) || text.Length == 0) return "ERR usage: tell <steamid> <text>";
        var chat = NetworkSingleton<TextChannelManager>.I;
        if (chat == null || !TryGetOwnedServer(out _)) return "ERR HOTServer is starting up.";
        int i = OnlineIndex(steamId);
        if (i < 0 || i >= Panel.PlayerIDs.Count) return "ERR Player is not on the server";
        if (text.Length > MessageLimit) text = text.Substring(0, MessageLimit);
        var signature = RPCSignature.MakeWithTarget(RPCType.TargetRPC, Channel.ReliableOrdered, false, false, false, true, false,
            "SendMessageAsync", false, 5f, PurrNet.CompressionLevel.None, false, false, Panel.PlayerIDs[i], null, null);
        var packer = RPCModule.AllocStream(false);
        try
        {
            var packet = RPCModule.BuildRawRPC(chat.id, chat.sceneId, 0, packer);
            Packer<byte[]>.Write(packer, Encoding.Unicode.GetBytes(text));
            Packer<byte[]>.Write(packer, Encoding.Unicode.GetBytes(ServerWireName));
            Packer<bool>.Write(packer, false);
            Packer<Vector3>.Write(packer, Vector3.zero);
            Packer<string>.Write(packer, OwnSteamId);
            RPCModule.PreProcessRpc(signature, ref packer, ref packet.data);
            if (!chat.ValidateSendingRPC(signature, out var module)) return "ERR Message could not be sent";
            chat.SendRPCNormal(null, module, packet, signature);
        }
        finally { RPCModule.FreeStream(packer); }
        AddChat("tell", NameOf(steamId), steamId, text);
        return "OK";
    }

    string ChatLog(string arg)
    {
        long.TryParse(arg, out var after);
        var log = new StringBuilder($"latest={_chatId}");
        foreach (var line in _chat)
            if (line.Id > after)
                log.Append($"\n{line.Id}\t{line.Time}\t{line.Kind}\t{Clean(Plain(line.Name))}\t{line.SteamId}\t{Clean(Plain(line.Text))}");
        return log.ToString();
    }
}
