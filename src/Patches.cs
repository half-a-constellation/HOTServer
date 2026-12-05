// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using HarmonyLib;
using PurrNet;
using PurrNet.Modules;
using PurrNet.Packing;

public partial class HOTServerPlugin
{
    void ApplyPatches()
    {
        Harmony harmony;
        try { harmony = new Harmony("awe.hotserver"); }
        catch (Exception e) { Logger.LogError("Harmony: " + e.Message); return; }
        Hook(harmony, typeof(TextChannelManager), "SendMessageAsync_Original_0", prefix: nameof(Patches.ChatShown));
        Hook(harmony, typeof(TextChannelManager), "AddNotification", postfix: nameof(Patches.Notification));
        Hook(harmony, typeof(TextChannelManager), "HandleRPCGenerated_0", prefix: nameof(Patches.ChatRpc));
        Hook(harmony, typeof(PlayerPanelController), "DespawnHandle", prefix: nameof(Patches.Despawn));
        Hook(harmony, typeof(UIManager), "OpenRequestUI", postfix: nameof(Patches.RequestOpened));
        Hook(harmony, typeof(PlayerController), "ReportPlayerRPC_Original_0", postfix: nameof(Patches.Reported));
        Hook(harmony, typeof(PlayerCustomizationController), "JoinServerNotificationRPC_Original_1", postfix: nameof(Patches.Joined));
    }

    void Hook(Harmony harmony, Type type, string method, string prefix = null, string postfix = null)
    {
        try
        {
            var original = AccessTools.Method(type, method);
            if (original == null) { Logger.LogError($"Patch target missing: {type.Name}.{method}"); return; }
            harmony.Patch(original,
                prefix == null ? null : new HarmonyMethod(typeof(Patches), prefix),
                postfix == null ? null : new HarmonyMethod(typeof(Patches), postfix));
        }
        catch (Exception e) { Logger.LogError($"Patch {type.Name}.{method}: {e.Message}"); }
    }

    internal void PatchError(string where, Exception e) => Logger.LogWarning($"{where}: {e.Message}");
}

static class Patches
{
    static HOTServerPlugin P => HOTServerPlugin.Instance;

    public static void ChatShown(byte[] textBytes, byte[] userName, bool isLocal, string playerID)
    {
        if (P == null) return;
        try { P.OnChat(HOTServerPlugin.Utf16(userName), playerID, HOTServerPlugin.Utf16(textBytes), isLocal); }
        catch (Exception e) { P.PatchError("Chat", e); }
    }

    public static void Notification(string text)
    {
        if (P == null) return;
        try { P.OnNotification(text); }
        catch (Exception e) { P.PatchError("Notification", e); }
    }

    public static bool ChatRpc(RPCPacket packet, RPCInfo info, bool asServer)
    {
        if (P == null || !asServer) return true;
        try
        {
            var steamId = P.SteamIdOf(info.sender);
            if (steamId == null || !P.IsMuted(steamId)) return true;
            byte[] text = null;
            try
            {
                var data = packet.data;
                RPCModule.PostProcessRpc(info, ref data);
                Packer<byte[]>.Read(data.packer, ref text);
            }
            catch { }
            P.OnMutedChat(steamId, HOTServerPlugin.Utf16(text));
            return false;
        }
        catch (Exception e) { P.PatchError("Mute", e); return true; }
    }

    public static void Despawn(PlayerPanelController __instance, NetworkTransform netTransform)
    {
        if (P == null) return;
        try
        {
            int i = __instance.PlayerTransforms.IndexOf(netTransform);
            if (i < 0 || i >= __instance.PlayerSteamIDs.Count || i >= __instance.IDInfos.Count) return;
            P.OnLeft(__instance.PlayerSteamIDs[i], HOTServerPlugin.Utf16(__instance.IDInfos[i].Name));
        }
        catch (Exception e) { P.PatchError("Despawn", e); }
    }

    public static void RequestOpened(string requester)
    {
        if (P == null) return;
        try { P.OnRequestOpened(requester); }
        catch (Exception e) { P.PatchError("Request", e); }
    }

    public static void Reported(byte[] reportingName, string steamId, ReportReasons reportReason, byte[] reportExplanation, byte[] reportedName)
    {
        if (P == null) return;
        try { P.OnReport(HOTServerPlugin.Utf16(reportingName), steamId, HOTServerPlugin.Utf16(reportedName), reportReason.ToString(), HOTServerPlugin.Utf16(reportExplanation)); }
        catch (Exception e) { P.PatchError("Report", e); }
    }

    public static void Joined(byte[] playerName)
    {
        if (P == null) return;
        try { P.OnJoined(HOTServerPlugin.Utf16(playerName)); }
        catch (Exception e) { P.PatchError("Join", e); }
    }
}
