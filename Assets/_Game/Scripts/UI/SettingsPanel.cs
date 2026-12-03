using System;
using System.Collections.Generic;
using StandingWave.Audio;
using StandingWave.Core;
using UnityEngine;
using UnityEngine.UI;

namespace StandingWave.UI
{
    public static class SettingsApplier
    {
        public static readonly int[] WaveTiers = { 64, 96, 128 };
        public static int WaveCells(SettingsData s) => WaveTiers[Mathf.Clamp(s.quality, 0, 2)];

        public static void Apply(SettingsData s)
        {
            QualitySettings.vSyncCount = s.vsync;
            int levels = QualitySettings.names.Length;
            QualitySettings.SetQualityLevel(Mathf.Clamp(s.quality * Mathf.Max(1, levels / 3), 0, levels - 1), true);
            QualitySettings.vSyncCount = s.vsync;
            Application.targetFrameRate = s.vsync == 0 ? -1 : 0;
            Screen.fullScreen = s.fullscreen;
            if (AudioService.Instance != null) AudioService.Instance.ApplySettings(s);
        }
    }

    /// <summary>Settings controls shared by the main menu and the pause menu.</summary>
    public static class SettingsPanel
    {
        public static GameObject Build(Transform parent, Action onBack)
        {
            var s = AppServices.Save.settings;
            var col = UIKit.Column(parent, "Settings", new Vector2(0.5f, 0.5f), new Vector2(760, 1020), 4f, UIKit.Panel);
            UIKit.Line(col, "SETTINGS", 38, UIKit.Accent, TextAnchor.MiddleCenter, 48);
            void Commit() { SettingsApplier.Apply(s); AppServices.Persist(); }
            UIKit.Slide(col, "Master volume", 0, 1, s.master, v => { s.master = v; Commit(); });
            UIKit.Slide(col, "Music volume", 0, 1, s.music, v => { s.music = v; Commit(); });
            UIKit.Slide(col, "SFX volume", 0, 1, s.sfx, v => { s.sfx = v; Commit(); });
            UIKit.Slide(col, "Field of view", 50, 90, s.fov, v => { s.fov = v; Commit(); }, "0");
            UIKit.Slide(col, "Camera sensitivity", 0.3f, 2.5f, s.sensitivity, v => { s.sensitivity = v; Commit(); });
            UIKit.Slide(col, "Gamepad deadzone", 0.05f, 0.4f, s.deadzone, v => { s.deadzone = v; Commit(); });
            UIKit.Check(col, "Invert camera Y", s.invertY, v => { s.invertY = v; Commit(); });
            UIKit.Check(col, "Reduce screen shake", s.reduceShake, v => { s.reduceShake = v; Commit(); });
            UIKit.Check(col, "Reduce flashing", s.reduceFlash, v => { s.reduceFlash = v; Commit(); });
            UIKit.Check(col, "High-contrast enemy outlines", s.highContrast, v => { s.highContrast = v; Commit(); });
            UIKit.Check(col, "Beat assist (wider Perfect window)", s.beatAssist, v => { s.beatAssist = v; Commit(); });
            UIKit.Check(col, "Colour-blind-safe palette", s.colorBlind, v => { s.colorBlind = v; Commit(); });
            UIKit.Check(col, "Fullscreen", s.fullscreen, v => { s.fullscreen = v; Commit(); });
            UIKit.Check(col, "VSync", s.vsync > 0, v => { s.vsync = v ? 1 : 0; Commit(); });
            var q = UIKit.Btn(col, "", () => { }, 44, 24);
            string[] names = { "Low (wave 64)", "Medium (wave 96)", "High (wave 128)" };
            UIKit.SetText(q, "Quality: " + names[Mathf.Clamp(s.quality, 0, 2)] + "  (next run)");
            q.onClick.AddListener(() => { s.quality = (s.quality + 1) % 3; UIKit.SetText(q, "Quality: " + names[s.quality] + "  (next run)"); Commit(); });
            var res = UIKit.Btn(col, "", () => { }, 44, 24);
            var list = new List<Resolution>();
            foreach (var r in Screen.resolutions) if (r.width >= 1280 && r.height >= 720 && (list.Count == 0 || list[list.Count - 1].width != r.width || list[list.Count - 1].height != r.height)) list.Add(r);
            UIKit.SetText(res, "Resolution: " + Screen.width + "x" + Screen.height);
            res.onClick.AddListener(() =>
            {
                if (list.Count == 0) return;
                int cur = list.FindIndex(r => r.width == Screen.width && r.height == Screen.height);
                var n = list[(cur + 1) % list.Count];
                Screen.SetResolution(n.width, n.height, s.fullscreen);
                UIKit.SetText(res, "Resolution: " + n.width + "x" + n.height);
            });
            var back = UIKit.Btn(col, "Back", () => onBack(), 52, 28);
            UIKit.Select(back.gameObject);
            return col.gameObject;
        }
    }
}
