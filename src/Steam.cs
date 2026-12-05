// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using Steamworks;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class HOTServerPlugin
{
    Callback<SteamServersDisconnected_t> _steamDown;
    Callback<SteamServersConnected_t> _steamUp;
    Callback<SteamServerConnectFailure_t> _steamConnectFail;
    Callback<IPCFailure_t> _steamIpcFail;
    DateTime _steamDownSince = DateTime.MinValue;
    float _steamRestartAt = -1f;
    float _lobbyLostAt = -1f, _nextLobbyCheck;

    void WatchSteam()
    {
        try
        {
            _steamDown        = Callback<SteamServersDisconnected_t>.Create(OnSteamDown);
            _steamUp          = Callback<SteamServersConnected_t>.Create(OnSteamUp);
            _steamConnectFail = Callback<SteamServerConnectFailure_t>.Create(OnSteamConnectFail);
            _steamIpcFail     = Callback<IPCFailure_t>.Create(OnSteamIpcFail);
        }
        catch (Exception e) { Logger.LogError("Steam callbacks: " + e.Message); }
    }

    void OnSteamDown(SteamServersDisconnected_t e)
    {
        if (_steamDownSince == DateTime.MinValue) _steamDownSince = DateTime.Now;
        _steamRestartAt = -1f;
        Logger.LogWarning($"Steam disconnected ({e.m_eResult}).");
    }

    void OnSteamUp(SteamServersConnected_t e)
    {
        if (_steamDownSince == DateTime.MinValue) return;
        Logger.LogInfo($"Steam reconnected after {(DateTime.Now - _steamDownSince).TotalMinutes:F1} min, restarting in 30s.");
        _steamDownSince = DateTime.MinValue;
        _steamRestartAt = Time.realtimeSinceStartup + 30f;
    }

    void OnSteamConnectFail(SteamServerConnectFailure_t e)
    {
        Logger.LogWarning($"Steam connect failed ({e.m_eResult}, retrying={e.m_bStillRetrying}).");
        if (!e.m_bStillRetrying && _steamRestartAt < 0) _steamRestartAt = Time.realtimeSinceStartup + 120f;
    }

    void OnSteamIpcFail(IPCFailure_t e)
    {
        Logger.LogError($"Steam IPC failure ({e.m_eFailureType}).");
        _steamRestartAt = Time.realtimeSinceStartup;
    }

    bool TickSteamRestart()
    {
        if (_steamRestartAt <= 0 || Time.realtimeSinceStartup < _steamRestartAt) return false;
        Logger.LogInfo("Steam reconnect, restarting for a fresh server.");
        Quit(intentionalStop: false);
        return true;
    }

    void TickLobby()
    {
        var now = Time.realtimeSinceStartup;
        if (now < _nextLobbyCheck) return;
        _nextLobbyCheck = now + 5f;
        if (SceneManager.GetActiveScene().buildIndex != WorldScene || _steamDownSince != DateTime.MinValue || TryGetOwnedServer(out _))
        {
            if (_lobbyLostAt >= 0) Logger.LogInfo("Lobby is back.");
            _lobbyLostAt = -1f;
            return;
        }
        if (_lobbyLostAt < 0)
        {
            _lobbyLostAt = now;
            Logger.LogWarning("Lobby lost, restarting in 30s unless it comes back.");
            return;
        }
        if (now - _lobbyLostAt < 30f) return;
        Logger.LogInfo("Lobby still lost, restarting for a fresh server.");
        Quit(intentionalStop: false);
    }
}
