// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using UnityEngine;

public partial class HOTServerPlugin
{
    readonly ConcurrentQueue<(string line, TaskCompletionSource<string> reply)> _commands =
        new ConcurrentQueue<(string, TaskCompletionSource<string>)>();
    TcpListener _listener;

    // stopped on purpose, don't relaunch
    static string StopFlag => Path.Combine(Paths.BepInExRootPath, "hotserver.stopped");
    static string PortFile => Path.Combine(Paths.BepInExRootPath, "hotserver.port");

    void ClearStopFlag()
    {
        // Game is running on purpose now, so crash-restart is armed again
        try { if (File.Exists(StopFlag)) File.Delete(StopFlag); } catch (Exception e) { Logger.LogWarning("Stop flag: " + e.Message); }
    }

    void StartControl()
    {
        try
        {
            _listener = new TcpListener(IPAddress.Loopback, _port.Value);
            _listener.Start();
        }
        catch (Exception e) { Logger.LogError("Control port failed: " + e.Message); return; }

        try { File.WriteAllText(PortFile, _port.Value.ToString()); }
        catch (Exception e) { Logger.LogWarning("Port file: " + e.Message); }

        new Thread(() =>
        {
            while (true)
            {
                try
                {
                    var client = _listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(_ => Serve(client));
                }
                catch (Exception e) { Logger.LogError(e); Thread.Sleep(1000); }
            }
        }) { IsBackground = true, Name = "HOTServerControl" }.Start();
    }

    void Serve(TcpClient client)
    {
        try
        {
            using (client)
            using (var stream = client.GetStream())
            using (var reader = new StreamReader(stream))
            using (var writer = new StreamWriter(stream) { AutoFlush = true, NewLine = "\n" })
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var reply = new TaskCompletionSource<string>();
                    _commands.Enqueue((line.Trim(), reply));
                    writer.WriteLine(reply.Task.Wait(5000) ? reply.Task.Result : "ERR HOTServer not responsive");
                    writer.WriteLine(".");
                }
            }
        }
        catch (Exception e) { Logger.LogWarning("Control client: " + e.Message); }
    }

    void RunCommands()
    {
        while (_commands.TryDequeue(out var command))
        {
            try { command.reply.TrySetResult(Handle(command.line)); }
            catch (Exception e) { command.reply.TrySetResult("ERR " + e.Message); }
        }
    }

    void Quit(bool intentionalStop)
    {
        if (_quitting) return;
        _quitting = true;
        if (intentionalStop)
        {
            try { File.WriteAllText(StopFlag, DateTime.Now.ToString("o")); }
            catch (Exception e) { Logger.LogWarning("Stop flag: " + e.Message); }
        }
        StartCoroutine(QuitSoon());
    }

    IEnumerator QuitSoon()
    {
        yield return new WaitForSecondsRealtime(1f);
        try { if (File.Exists(PortFile)) File.Delete(PortFile); } catch { }
        new Thread(() =>
        {
            Thread.Sleep(15000);
            try { Process.GetCurrentProcess().Kill(); } catch { }
        }) { IsBackground = true, Name = "HOTServerQuit" }.Start();
        Application.Quit();
    }
}
