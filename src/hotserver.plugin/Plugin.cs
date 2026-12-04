// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

[BepInPlugin("awe.hotserver", "HOTServer", "0.6.0")]
public partial class HOTServerPlugin : BaseUnityPlugin
{
    public static HOTServerPlugin Instance;

    const int MenuScene = 1;   // SceneManager.LoadScene(1) = The game's main menu
    const int WorldScene = 2;  // On CreateLobby() success, this is the game world
    const int MaxPlayersLimit = 128;
    static readonly string[] TagKeys = { "focus", "mature", "chill", "break", "modded" };
    static readonly int[] FpsSteps = { 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60 };

    ConfigEntry<int> _port, _targetFps, _maxPlayers;
    ConfigEntry<bool> _showLaunchNotice, _crashDetection, _public, _voiceChat, _requestToJoin, _welcomeMessageEnabled;
    ConfigEntry<string> _name, _tags, _welcomeMessage;

    DateTime _startedAt = DateTime.UtcNow;
    bool _active, _inMenu, _quitting;
    float _nextAttempt = -1f, _lastAttempt;
    int _attempts;

    static bool ServerLaunch => Application.isBatchMode ||
        Environment.GetCommandLineArgs().Any(a => a.Equals("-hotserver", StringComparison.OrdinalIgnoreCase));

    void Awake()
    {
        new MigratorService(Config, Logger).Run();
        BindGeneral();
        BindServer();
        BindSchedule();
        BindModeration();
        BindGraphics();
        NormalizeConfig();

        if (!ServerLaunch && _showLaunchNotice.Value)
            SceneManager.sceneLoaded += OnSceneLoadedNotice;

        if (!ServerLaunch) { Logger.LogInfo("HOTServer idle (needs -hotserver)."); return; }
        _active = true;
        Instance = this;
        _startedAt = DateTime.UtcNow;
        ApplyPatches();
        ClearStopFlag();

        Application.runInBackground = true;
        ApplyPerf();
        ScheduleRestart();
        SceneManager.sceneLoaded += OnSceneLoaded;
        StartControl();
        WatchSteam();
        Logger.LogInfo($"HOTServer up. batchmode={Application.isBatchMode} control=127.0.0.1:{_port.Value}");
    }

    void BindGeneral()
    {
        _port             = Config.Bind("General", "Port", 27555,
                                "Port that the server should listen on.\n" +
                                "You generally should not change this value.");
        _targetFps        = Config.Bind("General", "TargetFps", 30, "Target tick/frame rate for the server: 10 to 60 in steps of 5.");
        _showLaunchNotice = Config.Bind("General", "ShowLaunchNotice", true,
                                "Show a one-time notice on a normal (non-hotctl) launch explaining how to start the server.");
        _crashDetection   = Config.Bind("General", "CrashDetection", true,
                                "Run hotwatch alongside the server, which relaunches it after a crash or a scheduled restart. Read by hotcli. RestartEnabled needs this.");
    }

    void BindServer()
    {
        _name                  = Config.Bind("Server", "Name", "My HOTServer", "Server name.");
        _maxPlayers            = Config.Bind("Server", "MaxPlayers", 16, "Max players, 1 to 128 (>16 needs other third party mods that increase player limit).");
        _public                = Config.Bind("Server", "Public", true, "Server visibility (Public or Private, false = Private).");
        _voiceChat             = Config.Bind("Server", "VoiceChat", false, "Enable voice chat functionality.");
        _requestToJoin         = Config.Bind("Server", "RequestToJoin", false, "Players must request to join.");
        _tags                  = Config.Bind("Server", "Tags", "focus", "List of tags, comma separated: focus,mature,chill,break,modded");
        _welcomeMessageEnabled = Config.Bind("Server", "WelcomeMessageEnabled", true, "Post a welcome message in chat when someone joins.");
        _welcomeMessage        = Config.Bind("Server", "WelcomeMessage", "Welcome, {name}! Be kind and keep chat cozy.",
                                     "Welcome message. {name} is replaced with the player's name.");
    }

    void NormalizeConfig()
    {
        if (!FpsSteps.Contains(_targetFps.Value)) _targetFps.Value = (int)_targetFps.DefaultValue;
        if (_maxPlayers.Value < 1 || _maxPlayers.Value > MaxPlayersLimit) _maxPlayers.Value = Mathf.Clamp(_maxPlayers.Value, 1, MaxPlayersLimit);
        _tags.Value = string.Join(",", TagKeys.Where(TagSet().Contains));
        NormalizeSchedule();
        if (_headless.Value && _portraits.Value) _portraits.Value = false;
    }

    void Update()
    {
        if (!_active) return;

        HideBatchWindow();
        RunCommands();

        if (!_quitting && TickSchedule()) return;
        TickPlayers();

        if (!_quitting && TickSteamRestart()) return;
        if (!_quitting) TickLobby();

        if (_inMenu && _nextAttempt > 0 && Time.realtimeSinceStartup >= _nextAttempt) TryHost();
    }

    void ApplyPerf()
    {
        QualitySettings.vSyncCount = 0;          // targetFrameRate is ignored while vsync is on
        Application.targetFrameRate = Math.Max(1, _targetFps.Value);
        AudioListener.volume = 0f;
        // Disable camera in -batchmode
        if (Application.isBatchMode)
            foreach (var camera in Camera.allCameras) camera.enabled = false;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Logger.LogInfo($"Scene loaded: {scene.buildIndex} {scene.name}");
        ApplyPerf();
        _inMenu = scene.buildIndex == MenuScene;
        if (_inMenu) { _attempts = 0; _nextAttempt = Time.realtimeSinceStartup + 10f; } // give Steam time to init
        else _nextAttempt = -1f;
    }

    void TryHost()
    {
        var now = Time.realtimeSinceStartup;
        var multiplayer = MonoSingleton<MultiplayerManager>.I;
        var menu = MonoSingleton<MainMenuUIController>.I;
        if (multiplayer == null || menu == null) { _nextAttempt = now + 5f; Logger.LogWarning("Menu singletons not ready."); return; }

        if (multiplayer.IsConnecting)
        {
            if (_attempts > 0 && now - _lastAttempt > 60f) { Logger.LogWarning("Stuck connecting, resetting."); multiplayer.IsConnecting = false; }
            else { _nextAttempt = now + 10f; return; }
        }

        ApplyFilters(multiplayer);
        menu.CreateSessionNameInputField.text = _name.Value;
        _attempts++;
        _lastAttempt = now;
        _nextAttempt = now + Math.Min(30f * _attempts, 300f); // if we're still in menu then, it failed
        Logger.LogInfo($"Hosting '{_name.Value}' (attempt {_attempts})");
        multiplayer.CreateLobby();
    }

    void ApplyFilters(MultiplayerManager multiplayer)
    {
        multiplayer.FilterPlayerValue = Math.Max(1, _maxPlayers.Value) - 1; // CreateLobby uses FilterPlayerValue + 1
        var privateFilter = (FilterType)Enum.Parse(typeof(FilterType), "Private");
        multiplayer.FilterTypeValue = _public.Value ? (FilterType)(1 - (int)privateFilter) : privateFilter; // enum has 2 values (ChangeFilterType % 2)
        multiplayer.FilterIsVoiceChat = _voiceChat.Value;
        multiplayer.FilterIsRequestToJoin = _requestToJoin.Value;
        var tags = TagSet();
        for (int i = 0; i < TagKeys.Length; i++) multiplayer.FilterSocialTags[i] = tags.Contains(TagKeys[i]);
    }

    string[] TagSet() => _tags.Value.ToLowerInvariant()
        .Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);

    bool TryGetOwnedServer(out CSteamID id)
    {
        id = default;
        try
        {
            var lobbyManager = MonoSingleton<MultiplayerManager>.I?._lobbyManager;
            if (lobbyManager == null) return false;
            if (!ulong.TryParse(lobbyManager.CurrentLobby.lobbyId, out var raw) || raw == 0) return false;
            id = new CSteamID(raw);
            return SteamMatchmaking.GetLobbyOwner(id) == SteamUser.GetSteamID();
        }
        catch { return false; }
    }

    static string LobbyFlag(bool on) => on ? "t" : "f";

    void PushLive(string key)
    {
        if (!TryGetOwnedServer(out var id)) return;
        switch (key)
        {
            case "name":          SteamMatchmaking.SetLobbyData(id, "Name", _name.Value); break;
            case "public":        SteamMatchmaking.SetLobbyData(id, "public", LobbyFlag(_public.Value)); break;
            case "voicechat":     SteamMatchmaking.SetLobbyData(id, "voice", LobbyFlag(_voiceChat.Value)); break;
            case "requesttojoin": SteamMatchmaking.SetLobbyData(id, "request", LobbyFlag(_requestToJoin.Value)); break;
            case "tags":
                var tags = TagSet();
                foreach (var tag in TagKeys) SteamMatchmaking.SetLobbyData(id, tag, LobbyFlag(tags.Contains(tag)));
                break;
            case "maxplayers":
                SteamMatchmaking.SetLobbyMemberLimit(id, _maxPlayers.Value);
                SteamMatchmaking.SetLobbyData(id, "count", _maxPlayers.Value.ToString());
                break;
        }
    }

    static bool ParseBool(string value)
    {
        value = value.ToLowerInvariant();
        return value == "1" || value == "true" || value == "yes" || value == "on" || value == "t";
    }

    static string Bool(bool value) => value ? "true" : "false";
}
