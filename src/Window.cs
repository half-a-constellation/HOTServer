// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

public partial class HOTServerPlugin
{
    IntPtr _window;
    readonly List<Camera> _parked = new List<Camera>();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string className, string title);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
    [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
    delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    static IntPtr FindGameWindow()
    {
        uint own = GetCurrentProcessId();
        var found = IntPtr.Zero;
        var name = new StringBuilder(64);
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid != own) return true;
            name.Length = 0;
            GetClassName(hwnd, name, name.Capacity);
            if (name.ToString() != "UnityWndClass") return true;
            found = hwnd;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    void HideBatchWindow()
    {
        // Fix a blank window (on linux atleast) when the game loads into a server
        if (Application.isBatchMode)
        {
            if (_window == IntPtr.Zero) _window = FindWindow("Unity.BatchModeWindow", null);
            if (_window != IntPtr.Zero && IsWindowVisible(_window)) ShowWindow(_window, 0);
        }
        else ApplyWindow();
    }

    void ApplyWindow()
    {
        if (_window == IntPtr.Zero) _window = FindGameWindow();
        if (_window == IntPtr.Zero) return;
        bool show = _showWindow.Value;
        if (IsWindowVisible(_window) != show) ShowWindow(_window, show ? 5 : 0);
        if (show) { if (_parked.Count > 0) UnparkCameras(); }
        else if (Camera.allCamerasCount > 0) ParkCameras();
    }

    void ParkCameras()
    {
        foreach (var camera in Camera.allCameras) { camera.enabled = false; _parked.Add(camera); }
    }

    void UnparkCameras()
    {
        foreach (var camera in _parked) if (camera != null) camera.enabled = true;
        _parked.Clear();
    }

    string WindowState() => Application.isBatchMode ? "none" : _showWindow.Value ? "shown" : "hidden";
}
