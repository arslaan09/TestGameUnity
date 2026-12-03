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
            new PaletteDef { Name = "Standing Wave", Trough = new Color32(0x1B,0x2A,0x6B,255), Mid = new Color32(0x3A,0x7B,0xFF,255), Crest = new Color32(0xFF,0x4F,0xD8,255), White = new Color32(0xFF,0xF3,0xFF,255), Tuner = new Color32(0x5C,0xFF,0xF0,255), Enemy = new Color32(0xFF,0x6B,0x3D,255), Background = new Color32(0x0B,0x0F,0x2A,255) },
            new PaletteDef { Name = "Aurora", Cost = 40, Trough = new Color32(0x0B,0x3B,0x3A,255), Mid = new Color32(0x2B,0xD9,0x9A,255), Crest = new Color32(0xA8,0x6B,0xFF,255), White = new Color32(0xEE,0xFF,0xF6,255), Tuner = new Color32(0xFF,0xF0,0x7A,255), Enemy = new Color32(0xFF,0x5C,0x8A,255), Background = new Color32(0x04,0x14,0x16,255) },
            new PaletteDef { Name = "Ember", Cost = 40, Trough = new Color32(0x3B,0x10,0x14,255), Mid = new Color32(0xE0,0x4A,0x2A,255), Crest = new Color32(0xFF,0xC1,0x4D,255), White = new Color32(0xFF,0xF6,0xE0,255), Tuner = new Color32(0x6B,0xE6,0xFF,255), Enemy = new Color32(0xB0,0x5C,0xFF,255), Background = new Color32(0x14,0x06,0x08,255) },
            new PaletteDef { Name = "Deep Sea", Cost = 60, Trough = new Color32(0x03,0x16,0x3A,255), Mid = new Color32(0x1D,0x8F,0xC9,255), Crest = new Color32(0x6B,0xFF,0xD0,255), White = new Color32(0xE8,0xFF,0xFF,255), Tuner = new Color32(0xFF,0xA8,0x3D,255), Enemy = new Color32(0xFF,0x4D,0x6D,255), Background = new Color32(0x02,0x0A,0x1E,255) },
            new PaletteDef { Name = "Monochrome", Cost = 80, Trough = new Color32(0x18,0x18,0x1C,255), Mid = new Color32(0x7C,0x7C,0x88,255), Crest = new Color32(0xD8,0xD8,0xE8,255), White = new Color32(0xFF,0xFF,0xFF,255), Tuner = new Color32(0xFF,0xFF,0xFF,255), Enemy = new Color32(0x55,0x55,0x60,255), Background = new Color32(0x08,0x08,0x0A,255) },
        };
    }
}
