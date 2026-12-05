// SPDX-License-Identifier: AGPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using BepInEx.Logging;

public class MigratorService
{
    static readonly (Version version, Action<MigratorService> apply)[] Steps =
    {
        (new Version(0, 6, 0), m =>
        {
            m.RenameSection("Lobby", "Server");
            m.Remove("General", "Enabled");
            m.Rename("General", "RebootEnabled", "Schedule", "RestartEnabled");
            m.Rename("General", "RebootTime", "Schedule", "RestartTimes");
        }),
    };

    static readonly Regex Header = new Regex(@"^## Settings file was created by plugin .* v(\d+(?:\.\d+){1,3})\s*$");

    readonly ConfigFile _config;
    readonly ManualLogSource _log;
    Dictionary<ConfigDefinition, string> _values;
    int _changes;

    public MigratorService(ConfigFile config, ManualLogSource log)
    {
        _config = config;
        _log = log;
    }

    public void Run()
    {
        try
        {
            var path = _config.ConfigFilePath;
            if (!File.Exists(path)) return;
            var original = File.ReadAllText(path);
            var from = ReadVersion(original);
            var pending = Steps.Where(s => s.version > from).OrderBy(s => s.version).ToList();
            if (pending.Count == 0) return;

            var prop = typeof(ConfigFile).GetProperty("OrphanedEntries", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            _values = prop?.GetValue(_config) as Dictionary<ConfigDefinition, string>;
            if (_values == null) { _log.LogWarning("Config migration skipped: loaded values are not reachable."); return; }

            foreach (var step in pending) step.apply(this);
            if (_changes == 0) return;

            var backup = $"{path}.{from}.bak";
            if (!File.Exists(backup)) File.WriteAllText(backup, original);
            _log.LogInfo($"Config migrated {from} -> {pending.Last().version} ({_changes} change(s)), backup at {Path.GetFileName(backup)}");
        }
        catch (Exception e) { _log.LogWarning("Config migration failed: " + e.Message); }
    }

    static Version ReadVersion(string text)
    {
        foreach (var line in text.Split('\n').Take(5))
        {
            var m = Header.Match(line.TrimEnd('\r'));
            if (m.Success && Version.TryParse(m.Groups[1].Value, out var v)) return v;
        }
        return new Version(0, 0, 0);
    }

    List<ConfigDefinition> KeysIn(string section) => _values.Keys.Where(k => k.Section == section).ToList();

    void Note(string msg)
    {
        _changes++;
        _log.LogInfo("Config: " + msg);
    }

    public void Rename(string section, string key, string newSection, string newKey)
    {
        var from = new ConfigDefinition(section, key);
        if (!_values.TryGetValue(from, out var value)) return;
        _values.Remove(from);
        var to = new ConfigDefinition(newSection, newKey);
        if (_values.ContainsKey(to)) { Note($"{section}.{key} dropped, {newSection}.{newKey} already set"); return; }
        _values[to] = value;
        Note($"{section}.{key} -> {newSection}.{newKey}");
    }

    public void RenameSection(string section, string newSection)
    {
        foreach (var def in KeysIn(section)) Rename(section, def.Key, newSection, def.Key);
    }

    public void Remove(string section, string key)
    {
        if (_values.Remove(new ConfigDefinition(section, key))) Note($"{section}.{key} removed");
    }

    public void RemoveSection(string section)
    {
        foreach (var def in KeysIn(section)) Remove(section, def.Key);
    }

    public void Transform(string section, string key, Func<string, string> change)
    {
        var def = new ConfigDefinition(section, key);
        if (!_values.TryGetValue(def, out var value)) return;
        var next = change(value);
        if (next == value) return;
        _values[def] = next;
        Note($"{section}.{key} '{value}' -> '{next}'");
    }

    public void AddIfMissing(string section, string key, string value)
    {
        var def = new ConfigDefinition(section, key);
        if (_values.ContainsKey(def)) return;
        _values[def] = value;
        Note($"{section}.{key} = '{value}' added");
    }
}
