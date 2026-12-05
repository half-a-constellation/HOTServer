// SPDX-License-Identifier: AGPL-3.0-or-later
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using Steamworks;

public partial class HOTServerPlugin
{
    string _requesterName = "";
    readonly Dictionary<string, long> _requestSince = new Dictionary<string, long>();

    static LobbyRequestManager RequestManager => MonoSingleton<LobbyRequestManager>.I;

    static bool ReadRequests(out CSteamID current, out List<CSteamID> pending, out List<string> messages)
    {
        current = CSteamID.Nil;
        pending = null;
        messages = null;
        var manager = RequestManager;
        if (manager == null) return false;
        var fields = Traverse.Create(manager);
        current = fields.Field("_currentRequester").GetValue<CSteamID>();
        pending = fields.Field("_pendingRequester").GetValue<List<CSteamID>>();
        messages = fields.Field("_requestMessage").GetValue<List<string>>();
        return pending != null && messages != null;
    }

    static string RequestName(string message) =>
        message == null ? "" : message.StartsWith("JOIN-") ? message.Substring(5) : message;

    long RequestSince(string steamId)
    {
        if (!_requestSince.TryGetValue(steamId, out var since)) _requestSince[steamId] = since = UnixNow;
        return since;
    }

    internal void OnRequestOpened(string requester)
    {
        _requesterName = requester ?? "";
        if (ReadRequests(out var current, out _, out _) && current != CSteamID.Nil) RequestSince(current.ToString());
    }

    string Requests()
    {
        if (!ReadRequests(out var current, out var pending, out var messages)) return "";
        var lines = new List<string>();
        var live = new HashSet<string>();
        if (current != CSteamID.Nil)
        {
            var id = current.ToString();
            live.Add(id);
            lines.Add($"{id}\t{Clean(Plain(_requesterName))}\t{RequestSince(id)}");
        }
        for (int i = 0; i < pending.Count; i++)
        {
            var id = pending[i].ToString();
            if (!live.Add(id)) continue;
            lines.Add($"{id}\t{Clean(Plain(RequestName(i < messages.Count ? messages[i] : "")))}\t{RequestSince(id)}");
        }
        foreach (var id in _requestSince.Keys.Where(k => !live.Contains(k)).ToList()) _requestSince.Remove(id);
        return string.Join("\n", lines);
    }

    string Answer(string steamId, bool accept)
    {
        if (!ulong.TryParse(steamId, out _)) return $"ERR usage: {(accept ? "accept" : "deny")} <steamid>";
        if (!ReadRequests(out var current, out var pending, out var messages)) return "ERR HOTServer is starting up.";
        _requestSince.Remove(steamId);
        if (current != CSteamID.Nil && current.ToString() == steamId)
        {
            var ui = MonoSingleton<UIManager>.I;
            if (ui != null)
            {
                if (accept) ui.AcceptLobbyRequest();
                else ui.RejectLobbyRequest();
            }
            else if (accept) RequestManager.AcceptRequester();
            else RequestManager.RejectRequester(RejectReason.HostDecision);
            return "OK";
        }
        int i = pending.FindIndex(p => p.ToString() == steamId);
        if (i < 0) return "ERR Join request no longer exists";
        var text = accept ? "ACCEPT" : $"REJECT {RejectReason.HostDecision}";
        var bytes = Encoding.ASCII.GetBytes(text);
        SteamNetworking.SendP2PPacket(pending[i], bytes, (uint)bytes.Length, EP2PSend.k_EP2PSendReliable, 1);
        pending.RemoveAt(i);
        if (i < messages.Count) messages.RemoveAt(i);
        return "OK";
    }
}
