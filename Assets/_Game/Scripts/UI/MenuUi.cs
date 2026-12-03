using System;
using System.Collections;
using StandingWave.Audio;
using StandingWave.Core;
using StandingWave.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StandingWave.UI
{
    /// <summary>Main menu: animated wave backdrop, Play / Daily Seed / Studio / Settings / Quit.</summary>
    public sealed class MenuBootstrap : MonoBehaviour
    {
        WaveField field; WaveSurfaceView view; Camera cam;
        float ringT, sweepT, t;
        Canvas canvas; GameObject main, studio, settings;
        InputField seedInput; Button heatBtn;
        int heat;

        IEnumerator Start()
        {
            if (AudioService.Instance == null || !AudioService.Instance.Ready)
            {
                AppServices.Load();
                if (AudioService.Instance == null) AudioService.Create();
                yield return AudioService.Instance.Build();
            }
            var save = AppServices.Save;
            SettingsApplier.Apply(save.settings);
            var pal = PaletteDef.All[Mathf.Clamp(save.palette, 0, PaletteDef.All.Length - 1)];
            UIKit.ApplyPalette(pal);
            cam = Camera.main != null ? Camera.main : new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            WorldSetup.SetupCamera(cam, pal); WorldSetup.Lights(pal); WorldSetup.MakeProfile();
            field = new WaveField(WaveParams.Default);
            var backdrop = new GameObject("Backdrop").transform;
            WorldSetup.BuildEnvironment(backdrop, pal);
            view = WorldSetup.Surface(backdrop, field, pal);
            EventBus.Clear();
            canvas = UIKit.MakeCanvas("MenuUI", 10, transform);
            UIKit.EnsureEventSystem();
            BuildMain();
            AudioService.Instance.StartMusic(96); AudioService.Instance.SetIntensity(2, 3);
            Time.timeScale = 1f; Cursor.visible = true;
        }

        void Update()
        {
            if (field == null) return;
            float dt = Time.deltaTime; t += dt;
            ringT -= dt; sweepT -= dt;
            if (ringT <= 0f)
            {
                ringT = UnityEngine.Random.Range(0.7f, 1.6f);
                float x = UnityEngine.Random.Range(-18f, 18f), z = UnityEngine.Random.Range(-18f, 18f);
                field.AddRing(x, z, 2f, 0.8f, UnityEngine.Random.Range(0.6f, 1.4f));
                AudioService.Instance.PlayNote(UnityEngine.Random.Range(0, 15), 0.25f);
            }
            if (sweepT <= 0f) { sweepT = 5f; field.AddDirectional(-20, UnityEngine.Random.Range(-10f, 10f), 1, 0, 14, 6, 1f); }
            field.Advance(dt); view.Refresh();
            cam.transform.SetPositionAndRotation(new Vector3(Mathf.Sin(t * 0.12f) * 8f, 21f, -29f), Quaternion.Euler(34f, Mathf.Sin(t * 0.12f) * 6f, 0));
        }

        void Show(GameObject go) { main.SetActive(false); if (studio != null) Destroy(studio); if (settings != null) Destroy(settings); if (go != null) go.SetActive(true); }

        void BuildMain()
        {
            var save = AppServices.Save;
            if (main != null) Destroy(main);
            var root = UIKit.Rect(canvas.transform, "Main", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            main = root.gameObject;
            var top = new Vector2(0.5f, 1);
            UISkin.Picture(root, "Vig", UISkin.Vignette, new Color(0.03f, 0.05f, 0.06f, 0.75f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).preserveAspect = false;
            var glow = UISkin.Picture(root, "TitleGlow", UISkin.Glow, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.16f), top, top, new Vector2(-620, -310), new Vector2(620, -30));
            glow.gameObject.AddComponent<UiPulse>().Speed = 1.4f;
            var eyebrow = UIKit.Label(root, "RESONANCE RESEARCH  /  CONTAINMENT FACILITY 07", 18, UIKit.Signal, TextAnchor.MiddleCenter, top, top, new Vector2(-640, -142), new Vector2(640, -104));
            eyebrow.fontStyle = FontStyle.Bold;
            var title = UIKit.Label(root, "STANDING WAVE", 92, UIKit.Ink, TextAnchor.MiddleCenter, top, top, new Vector2(-720, -246), new Vector2(720, -150));
            title.fontStyle = FontStyle.Bold;
            title.GetComponent<Shadow>().effectColor = new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.72f);
            var wave = UIKit.Rect(root, "TitleWave", top, top, new Vector2(-380, -274), new Vector2(380, -266)).gameObject.AddComponent<WaveLineGraphic>();
            wave.raycastTarget = false; wave.Amplitude = 5; wave.Thickness = 1.4f; wave.Left = UIKit.Signal; wave.Right = UIKit.Accent;
            UIKit.Label(root, "THE FLOOR IS THE WEAPON. SHAPE THE WAVE. SURVIVE THE BREACH.", 19, UIKit.Ink, TextAnchor.MiddleCenter, top, top, new Vector2(-700, -322), new Vector2(700, -286));
            var col = UIKit.Column(root, "Buttons", new Vector2(0.5f, 0.4f), new Vector2(560, 480), 10f, UIKit.Panel);
            var play = UIKit.Btn(col, "Play", () => StartRun(false));
            seedInput = UIKit.Input(col, "seed (optional: number or word)");
            UIKit.Btn(col, "Daily Seed  (" + DateTime.UtcNow.ToString("yyyy-MM-dd") + ")", () => StartRun(true));
            heatBtn = UIKit.Btn(col, "", () => { heat = (heat + 1) % (save.heatUnlocked + 1); HeatText(); }, 48, 24);
            HeatText();
            UIKit.Btn(col, "Studio  (" + save.shards + " shards)", () => BuildStudio());
            UIKit.Btn(col, "Settings", () => { main.SetActive(false); settings = SettingsPanel.Build(canvas.transform, () => { Destroy(settings); main.SetActive(true); UIKit.Select(play.gameObject); }); });
            UIKit.Btn(col, "Quit", () => Application.Quit());
            UIKit.Label(root, $"CAREER RECORD   {save.bestScore:N0}   /   MOVEMENT {save.bestMovement}/10   /   {save.wins} WINS   /   {save.runs} RUNS", 18, UIKit.Ink, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-800, 70), new Vector2(800, 110));
            UIKit.Label(root, "v" + Application.version + "  /  NO DATA COLLECTED", 15, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.55f), TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero, new Vector2(24, 12), new Vector2(600, 38));
            if (save.dailyDate == DateTime.UtcNow.ToString("yyyy-MM-dd") && save.dailyBest > 0)
                UIKit.Label(root, $"Today's daily: {save.dailyBest:N0}  (Movement {save.dailyMovement})", 22, UIKit.Accent, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-600, 120), new Vector2(600, 156));
            UIKit.Select(play.gameObject);
            UiFade.Create(canvas.transform);
        }

        void HeatText()
        {
            var save = AppServices.Save;
            heatBtn.gameObject.SetActive(save.heatUnlocked > 0);
            UIKit.SetText(heatBtn, "Dissonance heat: " + heat + (heat == 0 ? " (normal)" : "  (+" + heat * 10 + "% enemies)"));
        }

        void StartRun(bool daily)
        {
            int seed = daily ? SeedUtil.Daily(DateTime.UtcNow) : SeedUtil.Parse(seedInput != null ? seedInput.text : null);
            RunRequest.Pending = new RunRequest { Seed = seed, Daily = daily, Heat = daily ? 0 : heat };
            AudioService.Instance.PlaySfx(Sfx.UiConfirm, 0.8f);
            SceneManager.LoadScene(SceneNames.Game);
        }

        // ---------- Studio ----------

        void BuildStudio()
        {
            if (studio != null) Destroy(studio);
            main.SetActive(false);
            var save = AppServices.Save;
            var root = UIKit.Rect(canvas.transform, "Studio", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            studio = root.gameObject;
            var col = UIKit.Column(root, "Col", new Vector2(0.5f, 0.5f), new Vector2(940, 1040), 6f, UIKit.Panel);
            string accentHex = ColorUtility.ToHtmlStringRGB(UIKit.Accent);
            UIKit.Line(col, $"THE STUDIO     <color=#{accentHex}>{save.shards} shards</color>", 40, UIKit.Accent, TextAnchor.MiddleCenter, 56).supportRichText = true;
            UIKit.Line(col, "PALETTES", 26, UIKit.Ink, TextAnchor.MiddleCenter, 34);
            for (int i = 1; i < PaletteDef.All.Length; i++)
            {
                int idx = i; var pal = PaletteDef.All[i];
                string text = save.palettes[i] ? (save.palette == i ? pal.Name + "  (equipped)" : pal.Name + "  - equip") : pal.Name + "  - " + pal.Cost + " shards";
                UIKit.Btn(col, text, () =>
                {
                    if (!save.palettes[idx]) { if (save.shards < pal.Cost) { Deny(); return; } save.shards -= pal.Cost; save.palettes[idx] = true; }
                    save.palette = idx; AppServices.Persist(); BuildStudio();
                }, 46, 24);
            }
            if (save.palette != 0) UIKit.Btn(col, "Standing Wave (default) - equip", () => { save.palette = 0; AppServices.Persist(); BuildStudio(); }, 46, 24);
            UIKit.Line(col, "STARTING TUNINGS  (every owned one begins each run at stack 1)", 24, UIKit.Ink, TextAnchor.MiddleCenter, 34);
            for (int i = 0; i < GameController.StartTunings.Length; i++)
            {
                int idx = i; var def = TuningCatalog.All[GameController.StartTunings[i]]; int cost = 50 + 20 * i;
                UIKit.Btn(col, save.startTunings[i] ? def.Name + "  (owned)" : def.Name + "  - " + cost + " shards", () =>
                {
                    if (save.startTunings[idx]) return;
                    if (save.shards < cost) { Deny(); return; }
                    save.shards -= cost; save.startTunings[idx] = true; AppServices.Persist(); BuildStudio();
                }, 44, 24);
            }
            UIKit.Line(col, "DISSONANCE HEAT  (unlocked after your first win)", 24, UIKit.Ink, TextAnchor.MiddleCenter, 34);
            int next = save.heatUnlocked + 1; int hc = 25 * next;
            if (next > 5) UIKit.Line(col, "All heat tiers unlocked", 22, UIKit.Accent, TextAnchor.MiddleCenter, 36);
            else UIKit.Btn(col, save.wins < 1 ? "Heat " + next + "  - win a run first" : "Unlock heat " + next + "  - " + hc + " shards", () =>
            {
                if (save.wins < 1 || save.shards < hc) { Deny(); return; }
                save.shards -= hc; save.heatUnlocked = next; AppServices.Persist(); BuildStudio();
            }, 46, 24);
            var back = UIKit.Btn(col, "Back", () => { Destroy(studio); BuildMain(); }, 52);
            UIKit.Select(back.gameObject);
        }

        static void Deny() => AudioService.Instance.PlaySfx(Sfx.Hurt, 0.4f, 1.4f);
    }
}
