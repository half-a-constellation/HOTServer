// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

public partial class HOTServerPlugin
{
    ConfigEntry<bool> _headless, _portraits, _showWindow;
    readonly Dictionary<string, float> _portraitDue = new Dictionary<string, float>();

    void BindGraphics()
    {
        _headless   = Config.Bind("Graphics", "Headless", false,
                          "Start the server without graphics (adds -batchmode -nographics). Uses less memory and GPU. Read by hotcli when it launches the game. Turns off Portraits.");
        _portraits  = Config.Bind("Graphics", "Portraits", true, "Take a photo of each player's character when they join. Needs graphics (Headless = false).");
        _showWindow = Config.Bind("Graphics", "ShowWindow", false, "Show the game window. Can be toggled while running. Ignored in headless mode.");
    }

    static bool HasGraphics => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
    static string PortraitDir => Path.Combine(Paths.BepInExRootPath, "hotserver", "portraits");
    static string PortraitPath(string steamId) => Path.Combine(PortraitDir, steamId + ".png");

    void OnFirstSeen(string steamId)
    {
        if (_portraits.Value && HasGraphics) _portraitDue[steamId] = Time.realtimeSinceStartup + 8f;
    }

    void TickPortraits()
    {
        if (_portraitDue.Count == 0) return;
        foreach (var due in _portraitDue.Where(d => Time.realtimeSinceStartup >= d.Value).ToList())
        {
            _portraitDue.Remove(due.Key);
            try
            {
                var error = CapturePortrait(due.Key);
                if (error != null) Logger.LogWarning($"Portrait {due.Key}: {error}");
            }
            catch (Exception e) { Logger.LogWarning($"Portrait {due.Key}: {e.Message}"); }
        }
    }

    string Portrait(string args)
    {
        var parts = args.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !ulong.TryParse(parts[0], out _)) return "ERR usage: portrait <steamid> [retake]";
        var steamId = parts[0];
        var path = PortraitPath(steamId);
        bool retake = parts.Length > 1 && parts[1].ToLowerInvariant() == "retake";
        if (retake || !File.Exists(path))
        {
            if (!HasGraphics) return File.Exists(path) ? path : "ERR no portrait (the server runs without graphics)";
            var error = CapturePortrait(steamId);
            if (error != null && !File.Exists(path)) return error;
        }
        return path;
    }

    string CapturePortrait(string steamId)
    {
        if (!HasGraphics) return "ERR the server runs without graphics";
        var panel = Panel;
        int i = OnlineIndex(steamId);
        if (panel == null || i < 0 || i >= panel.PlayerControllers.Count || panel.PlayerControllers[i] == null) return "ERR Player is not on the server";
        var photo = MonoSingleton<TemporaryPhoto>.I;
        if (photo == null) return "ERR photo camera not ready";
        var fields = Traverse.Create(photo);
        var camera = fields.Field("_photoCamera").GetValue<Camera>();
        var target = fields.Field("_renderTexture").GetValue<RenderTexture>();
        if (camera != null && target == null) target = camera.targetTexture;
        if (camera == null || target == null) return "ERR photo camera not ready";
        float distance = fields.Field("_distance").GetValue<float>();

        var player = panel.PlayerControllers[i];
        var head = player.HeadPos;
        var nameTag = player.PlayerNameText.transform.parent.gameObject;
        bool nameTagShown = nameTag.activeSelf;
        int layer = player.transform.GetChild(0).GetChild(0).gameObject.layer;
        var layers = player.GetComponent<PlayerLayerController>();
        var previous = RenderTexture.active;
        Texture2D picture;
        try
        {
            nameTag.SetActive(false);
            layers.SetPlayerRender();
            photo.transform.forward = head.forward * -1f;
            photo.transform.position = head.position + head.forward * distance;
            camera.gameObject.SetActive(true);
            camera.Render();
            RenderTexture.active = target;
            picture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
        }
        finally
        {
            RenderTexture.active = previous;
            camera.gameObject.SetActive(false);
            nameTag.SetActive(nameTagShown);
            if (layer == LayerMask.NameToLayer("Player")) layers.SetPlayerPlayer();
            else layers.SetPlayerDeskRender();
        }
        try
        {
            Directory.CreateDirectory(PortraitDir);
            File.WriteAllBytes(PortraitPath(steamId), picture.EncodeToPNG());
        }
        finally { Destroy(picture); }
        return null;
    }
}
