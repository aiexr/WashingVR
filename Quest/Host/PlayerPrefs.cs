using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using WashingVR.Storage;

namespace WashingVR.Quest;

// Private app storage survives in-place installs. Preserve unknown keys on update
// and replace the complete file only after a successful write and flush.
static class PlayerPrefs
{
    static string path;
    static Dictionary<string,string> values;
    static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
    const string Settings = "WashingVR.play.v1";

    public static void Open(string directory)
    {
        path = Path.Combine(directory,"player.json");
        values = File.Exists(path) ?
            JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllBytes(path))
                ?? throw new InvalidDataException("Invalid player data") : new();
    }
    public static void Save()
    {
        using (var output = File.Create(path+".tmp"))
        {
            JsonSerializer.Serialize(output,values);
            output.Flush(true);
        }
        File.Move(path+".tmp",path,true);
    }
    public static bool HasKey(string key) => values.ContainsKey(key);
    public static void DeleteKey(string key) => values.Remove(key);
    public static int GetInt(string key,int fallback) => int.TryParse(GetString(key),out int n) ? n : fallback;
    public static float GetFloat(string key,float fallback) =>
        float.TryParse(GetString(key),NumberStyles.Float,CultureInfo.InvariantCulture,out float n) ? n : fallback;
    public static string GetString(string key) => values.GetValueOrDefault(key);
    public static void SetString(string key,string value) => values[key]=value;
    public static void SetInt(string key,int value) => SetString(key,value.ToString(CultureInfo.InvariantCulture));
    public static void SetFloat(string key,float value) => SetString(key,value.ToString(CultureInfo.InvariantCulture));
    public static void SaveSettings(PlaySettings settings) => SetString(Settings,JsonSerializer.Serialize(settings,Options));
    public static void LoadSettings(PlaySettings target)
    {
        if (!HasKey(Settings)) return;
        var saved = JsonSerializer.Deserialize<PlaySettings>(GetString(Settings),Options);
        target.reach = saved.reach;
        target.height = saved.height;
        target.horizontal = saved.horizontal;
        target.approachSeconds = saved.approachSeconds;
        target.sensitivity = saved.sensitivity;
        target.tapDistanceCm = saved.tapDistanceCm;
        target.perfectMs = saved.perfectMs;
        target.goodMs = saved.goodMs;
        target.latencyMs = saved.latencyMs;
        target.display = saved.display ?? new();
    }
}
