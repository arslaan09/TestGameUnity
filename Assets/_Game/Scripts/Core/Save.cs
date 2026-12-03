using System;
using System.IO;
using UnityEngine;

namespace StandingWave.Core
{
    [Serializable]
    public class SettingsData
    {
        public float master = 1f, music = 0.7f, sfx = 0.9f;
        public float fov = 65f, sensitivity = 1f, deadzone = 0.15f;
        public bool invertY, reduceShake, reduceFlash, highContrast, beatAssist, colorBlind;
        public int vsync = 1, quality = 1;
        public bool fullscreen = true;
    }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public SettingsData settings = new SettingsData();
        public int shards;
        public bool[] palettes = { true, false, false, false, false };
        public int palette;
        public bool[] startTunings = new bool[6];
        public int heatUnlocked, heat;
        public int bestScore, bestMovement, wins, runs;
        public string dailyDate = "";
        public int dailyBest, dailyMovement;
        public bool tutorialDone;
    }

    /// <summary>Versioned JSON save with an atomic write and a backup fallback if the main file is corrupt.</summary>
    public static class SaveService
    {
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "save.json");

        public static void Write(SaveData data, string path)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp", bak = path + ".bak";
            File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
            if (File.Exists(path))
            {
                File.Copy(path, bak, true);
                File.Delete(path);
            }
            File.Move(tmp, path);
        }

        public static SaveData Read(string path)
        {
            var d = TryRead(path);
            if (d != null) return d;
            d = TryRead(path + ".bak");
            return d ?? new SaveData();
        }

        static SaveData TryRead(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(file));
                if (d == null || d.version < 1 || d.palettes == null || d.startTunings == null || d.settings == null) return null;
                return d;
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>Tiny service holder created by the Boot scene and read by later scenes.</summary>
    public static class AppServices
    {
        public static SaveData Save = new SaveData();
        public static string SavePath = SaveService.DefaultPath;
        public static void Load() { Save = SaveService.Read(SavePath); }
        public static void Persist() { try { SaveService.Write(Save, SavePath); } catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); } }
    }

    public struct RunRequest
    {
        public int Seed; public bool Daily; public int Heat;
        public static RunRequest Pending;
    }

    public struct PaletteDef
    {
        public string Name; public Color32 Trough, Mid, Crest, White, Tuner, Enemy, Background;
        public int Cost;

        public static readonly PaletteDef[] All =
        {
            new PaletteDef { Name = "Standing Wave", Trough = new Color32(0x1B,0x26,0x2D,255), Mid = new Color32(0x3B,0x47,0x4F,255), Crest = new Color32(0xE9,0xAA,0x5C,255), White = new Color32(0xC9,0xD1,0xD4,255), Tuner = new Color32(0x74,0xD4,0xD0,255), Enemy = new Color32(0xD5,0x76,0x56,255), Background = new Color32(0x10,0x17,0x1D,255) },
            new PaletteDef { Name = "Aurora", Cost = 40, Trough = new Color32(0x18,0x30,0x2E,255), Mid = new Color32(0x35,0x56,0x50,255), Crest = new Color32(0xD3,0xBD,0x82,255), White = new Color32(0xD8,0xE3,0xDA,255), Tuner = new Color32(0x91,0xC9,0xB9,255), Enemy = new Color32(0xD7,0x7B,0x67,255), Background = new Color32(0x0B,0x19,0x19,255) },
            new PaletteDef { Name = "Ember", Cost = 40, Trough = new Color32(0x32,0x25,0x20,255), Mid = new Color32(0x64,0x48,0x3B,255), Crest = new Color32(0xE2,0x9B,0x59,255), White = new Color32(0xE8,0xDA,0xC6,255), Tuner = new Color32(0xA9,0xC5,0xC4,255), Enemy = new Color32(0xC9,0x73,0x5F,255), Background = new Color32(0x1A,0x13,0x11,255) },
            new PaletteDef { Name = "Deep Sea", Cost = 60, Trough = new Color32(0x1C,0x30,0x40,255), Mid = new Color32(0x38,0x59,0x6A,255), Crest = new Color32(0xD8,0xB8,0x79,255), White = new Color32(0xD9,0xE5,0xE7,255), Tuner = new Color32(0x7B,0xC9,0xD0,255), Enemy = new Color32(0xD7,0x78,0x61,255), Background = new Color32(0x10,0x1C,0x28,255) },
            new PaletteDef { Name = "Monochrome", Cost = 80, Trough = new Color32(0x26,0x2A,0x2C,255), Mid = new Color32(0x48,0x4C,0x4D,255), Crest = new Color32(0xD0,0xC5,0xAE,255), White = new Color32(0xD5,0xD9,0xD5,255), Tuner = new Color32(0xAF,0xC9,0xC7,255), Enemy = new Color32(0xC7,0x82,0x69,255), Background = new Color32(0x17,0x19,0x1A,255) },
        };
    }
}
