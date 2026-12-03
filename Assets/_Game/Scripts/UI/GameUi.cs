using System.Collections.Generic;
using System.Text;
using StandingWave.Audio;
using StandingWave.Core;
using StandingWave.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace StandingWave.UI
{
    /// <summary>HUD, tuning pick, pause, run summary, banners, tutorial prompts and floating text.</summary>
    public sealed class GameUi : MonoBehaviour
    {
        GameServices S; GameController C;
        Canvas canvas; RectTransform hud;
        readonly List<Image> cells = new List<Image>(), cellGlows = new List<Image>(), pips = new List<Image>(), dashPips = new List<Image>(), harmonySegs = new List<Image>();
        RectTransform energyFill, bossFill, bossRoot, bannerRoot;
        Text moveText, enemyText, scoreText, shardText, harmonyText, bannerText, bannerSub, hintText, tutorialText, bossLabel;
        Image hurtFlash, lowHp, energyGlow;
        WaveLineGraphic harmonyWave, bannerWave;
        GameObject pickPanel, pausePanel, summaryPanel, settingsPanel;
        Phase shownPhase = (Phase)(-1);
        bool padActive;
        int lastHealth = -1; float hurt, bannerAge; string lastBanner = "";
        static Color Gold => UIKit.Accent;
        static Color Magenta => UIKit.Signal;

        sealed class Popup { public Text T; public Vector3 World; public float Life; public float Max; }
        readonly List<Popup> popups = new List<Popup>();

        public void Init(GameServices s, GameController c)
        {
            S = s; C = c;
            UIKit.ApplyPalette(S.Palette);
            canvas = UIKit.MakeCanvas("GameUI", 10, transform);
            UIKit.EnsureEventSystem();
            hud = UIKit.Rect(canvas.transform, "HUD", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Vector2 tl = new Vector2(0, 1), tr = new Vector2(1, 1), tc = new Vector2(0.5f, 1), bc = new Vector2(0.5f, 0), bl = Vector2.zero;
            Color neon = UIKit.Accent;

            // screen-edge feedback
            lowHp = UISkin.Picture(hud, "LowHp", UISkin.Vignette, new Color(UIKit.Warning.r, UIKit.Warning.g, UIKit.Warning.b, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); lowHp.preserveAspect = false;
            hurtFlash = UISkin.Picture(hud, "Hurt", UISkin.Vignette, new Color(UIKit.Warning.r, UIKit.Warning.g, UIKit.Warning.b, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); hurtFlash.preserveAspect = false;

            // top-left: health crystals + energy
            UISkin.GlassPanel(hud, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.88f), neon, tl, tl, new Vector2(24, -128), new Vector2(480, -24));
            for (int i = 0; i < 10; i++)
            {
                float x = 44 + i * 42;
                cellGlows.Add(UISkin.Picture(hud, "CG" + i, UISkin.Glow, UIKit.Ink, tl, tl, new Vector2(x - 26, -86), new Vector2(x + 26, -34)));
                cells.Add(UISkin.Picture(hud, "C" + i, UISkin.Diamond, UIKit.Ink, tl, tl, new Vector2(x - 17, -77), new Vector2(x + 17, -43)));
            }
            UISkin.Sliced(hud, "EnergyBg", UISkin.Panel, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.9f), tl, tl, new Vector2(44, -112), new Vector2(430, -96));
            energyGlow = UISkin.Picture(hud, "EnergyGlow", UISkin.Glow, new Color(UIKit.Signal.r, UIKit.Signal.g, UIKit.Signal.b, 0.35f), tl, tl, new Vector2(30, -128), new Vector2(444, -80));
            var eHost = UIKit.Rect(hud, "EnergyHost", tl, tl, new Vector2(44, -112), new Vector2(430, -96));
            energyFill = UISkin.Sliced(eHost, "Energy", UISkin.Panel, neon, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).rectTransform;
            UIKit.Label(hud, "ENERGY", 13, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.75f), TextAnchor.MiddleLeft, tl, tl, new Vector2(46, -96), new Vector2(160, -80));

            // top-centre: movement track
            UISkin.GlassPanel(hud, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.88f), neon, tc, tc, new Vector2(-330, -128), new Vector2(330, -24));
            moveText = UIKit.Label(hud, "", 28, UIKit.Ink, TextAnchor.MiddleCenter, tc, tc, new Vector2(-320, -62), new Vector2(320, -28));
            for (int i = 0; i < 10; i++)
                pips.Add(UISkin.Picture(hud, "P" + i, UISkin.Diamond, UIKit.Ink, tc, tc, new Vector2(-252 + i * 56 - 11, -92), new Vector2(-252 + i * 56 + 11, -70)));
            enemyText = UIKit.Label(hud, "", 18, UIKit.Warning, TextAnchor.MiddleCenter, tc, tc, new Vector2(-320, -126), new Vector2(320, -100));

            // top-right: score + shards
            UISkin.GlassPanel(hud, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.88f), neon, tr, tr, new Vector2(-440, -118), new Vector2(-24, -24));
            scoreText = UIKit.Label(hud, "", 46, UIKit.Ink, TextAnchor.MiddleRight, tr, tr, new Vector2(-430, -78), new Vector2(-40, -26));
            UISkin.Picture(hud, "ShardIcon", UISkin.Diamond, Gold, tr, tr, new Vector2(-84, -106), new Vector2(-62, -84));
            shardText = UIKit.Label(hud, "", 26, Gold, TextAnchor.MiddleRight, tr, tr, new Vector2(-300, -110), new Vector2(-92, -80));

            // bottom-centre: harmony
            UISkin.GlassPanel(hud, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.82f), Gold, bc, bc, new Vector2(-250, 22), new Vector2(250, 142));
            harmonyText = UIKit.Label(hud, "", 54, Gold, TextAnchor.MiddleCenter, bc, bc, new Vector2(-250, 72), new Vector2(250, 138));
            for (int i = 0; i < 3; i++)
                harmonySegs.Add(UISkin.Sliced(hud, "H" + i, UISkin.Panel, UIKit.Ink, bc, bc, new Vector2(-180 + i * 124, 38), new Vector2(-180 + i * 124 + 112, 52)));
            harmonyWave = UIKit.Rect(hud, "HarmonyWave", bc, bc, new Vector2(-230, 56), new Vector2(230, 78)).gameObject.AddComponent<WaveLineGraphic>();
            harmonyWave.raycastTarget = false; harmonyWave.Amplitude = 6; harmonyWave.Thickness = 1.6f; harmonyWave.Left = Gold; harmonyWave.Right = Magenta;

            // dash charges, bottom-left
            for (int i = 0; i < 2; i++)
            {
                UISkin.Picture(hud, "DG" + i, UISkin.Glow, new Color(neon.r, neon.g, neon.b, 0.3f), bl, bl, new Vector2(30 + i * 46, 62), new Vector2(82 + i * 46, 114));
                dashPips.Add(UISkin.Picture(hud, "D" + i, UISkin.Diamond, neon, bl, bl, new Vector2(42 + i * 46, 74), new Vector2(70 + i * 46, 102)));
            }
            UIKit.Label(hud, "DASH", 13, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.72f), TextAnchor.MiddleLeft, bl, bl, new Vector2(124, 78), new Vector2(200, 98));

            // boss / chorus bar
            bossRoot = UIKit.Rect(hud, "Boss", tc, tc, new Vector2(-460, -184), new Vector2(460, -142));
            UISkin.GlassPanel(bossRoot, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.9f), UIKit.Warning, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var bHost = UIKit.Rect(bossRoot, "Host", Vector2.zero, Vector2.one, new Vector2(10, 22), new Vector2(-10, -8));
            bossFill = UISkin.Sliced(bHost, "Fill", UISkin.Panel, UIKit.Warning, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).rectTransform;
            bossLabel = UIKit.Label(bossRoot, "", 18, UIKit.Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(0, 0));
            bossLabel.rectTransform.anchorMin = new Vector2(0, 0); bossLabel.rectTransform.anchorMax = new Vector2(1, 0); bossLabel.rectTransform.offsetMin = new Vector2(0, 0); bossLabel.rectTransform.offsetMax = new Vector2(0, 22);

            // banner
            bannerRoot = UIKit.Rect(hud, "Banner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-760, 120), new Vector2(760, 330));
            bannerText = UIKit.Label(bannerRoot, "", 78, UIKit.Ink, TextAnchor.LowerCenter, new Vector2(0, 0.28f), Vector2.one, Vector2.zero, Vector2.zero);
            bannerSub = UIKit.Label(bannerRoot, "", 30, UIKit.Accent, TextAnchor.UpperCenter, Vector2.zero, new Vector2(1, 0.3f), Vector2.zero, Vector2.zero);
            bannerWave = UIKit.Rect(bannerRoot, "Wave", new Vector2(0.1f, 0.2f), new Vector2(0.9f, 0.34f), Vector2.zero, Vector2.zero).gameObject.AddComponent<WaveLineGraphic>();
            bannerWave.raycastTarget = false; bannerWave.Amplitude = 10;

            tutorialText = UIKit.Label(hud, "", 32, UIKit.Accent, TextAnchor.MiddleCenter, bc, bc, new Vector2(-700, 160), new Vector2(700, 230));
            hintText = UIKit.Label(hud, "", 20, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.76f), TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-330, 14), new Vector2(-24, 44));

            for (int i = 0; i < 18; i++)
            {
                var t = UIKit.Label(hud, "", 34, UIKit.Ink, TextAnchor.MiddleCenter, bl, bl, new Vector2(-150, -20), new Vector2(150, 20));
                var ol = t.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.85f); ol.effectDistance = new Vector2(2, -2);
                t.gameObject.SetActive(false);
                popups.Add(new Popup { T = t });
            }
            S.Popup = AddPopup;
            UiFade.Create(canvas.transform);
        }

        void AddPopup(Vector3 world, string text, Color c)
        {
            foreach (var p in popups)
                if (p.Life <= 0f) { p.T.text = text; p.T.color = c; p.World = world; p.Life = p.Max = 0.9f; p.T.gameObject.SetActive(true); return; }
        }

        void Update()
        {
            if (S == null) return;
            var kb = Keyboard.current; var pad = Gamepad.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) padActive = false;
            if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.3f || pad.buttonSouth.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame)) padActive = true;

            hud.gameObject.SetActive(!C.PhotoMode);
            if (C.PhotoMode) return;
            float dt = Time.unscaledDeltaTime;
            var t = S.Tuner;
            Color tc = S.TunerColor;

            // health crystals
            if (lastHealth >= 0 && t.Health < lastHealth) hurt = 1f;
            lastHealth = t.Health; hurt = Mathf.MoveTowards(hurt, 0f, dt * 2.2f);
            hurtFlash.color = new Color(UIKit.Warning.r, UIKit.Warning.g, UIKit.Warning.b, hurt * 0.55f);
            lowHp.color = new Color(UIKit.Warning.r, UIKit.Warning.g, UIKit.Warning.b, t.Alive && t.Health <= 1 ? 0.18f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f) : 0f);
            for (int i = 0; i < cells.Count; i++)
            {
                bool on = i < t.MaxHealth, full = i < t.Health;
                cells[i].enabled = cellGlows[i].enabled = on;
                float pulse = full && t.Health <= 1 ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 8f) : 1f;
                cells[i].color = full ? new Color(tc.r, tc.g, tc.b, 1f) * pulse : new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.18f);
                cellGlows[i].color = full ? new Color(tc.r, tc.g, tc.b, 0.32f * pulse) : Color.clear;
                cells[i].rectTransform.localScale = Vector3.one * (full ? 1f : 0.8f);
            }
            float en = Mathf.Clamp01(t.Energy / 100f);
            energyFill.anchorMax = new Vector2(Mathf.Max(0.02f, en), 1f);
            energyFill.GetComponent<Image>().color = en < 0.2f ? UIKit.Warning : Color.Lerp(UIKit.Accent, UIKit.Ink, en > 0.98f ? 0.35f : 0f);
            energyGlow.color = new Color(UIKit.Signal.r, UIKit.Signal.g, UIKit.Signal.b, 0.12f + 0.2f * en);

            // movement track
            int idx = S.Movement != null ? S.Movement.Index : 1;
            string inkHex = ColorUtility.ToHtmlStringRGB(UIKit.Ink);
            string signalHex = ColorUtility.ToHtmlStringRGB(UIKit.Signal);
            moveText.text = S.Movement != null && S.Movement.Boss ? "THE DISCORD" : $"MOVEMENT {idx}  <color=#{inkHex}>/ 10</color>   <color=#{signalHex}>{S.Movement?.Name.ToUpper()}</color>";
            moveText.supportRichText = true;
            for (int i = 0; i < pips.Count; i++)
            {
                bool done = i < idx - 1, cur = i == idx - 1; bool bossPip = i == 9;
                Color c = done ? tc : cur ? (bossPip ? UIKit.Warning : Magenta) : new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.18f);
                pips[i].color = c;
                pips[i].rectTransform.localScale = Vector3.one * (cur ? 1.35f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f) : (bossPip ? 1.15f : 0.85f));
            }
            int remaining = (C.Director != null ? C.Director.Remaining : 0) + S.Enemies.Count;
            enemyText.text = S.Movement != null && S.Movement.Boss ? "" : (S.Phase == Phase.Fight ? remaining + " DISSONANTS REMAIN" : "");

            scoreText.text = S.Score.ToString("N0");
            shardText.text = S.RunShards.ToString();

            // harmony
            int hm = S.Harmony.Multiplier;
            bool hasH = S.Harmony.Streak > 0;
            harmonyText.text = hasH ? "HARMONY  <size=70>x" + hm + "</size>" : $"<color=#{inkHex}>HARMONY</color>";
            harmonyText.supportRichText = true;
            int filled = hm >= 4 ? 3 : S.Harmony.Streak % 3;
            for (int i = 0; i < harmonySegs.Count; i++)
                harmonySegs[i].color = i < filled || hm >= 4 ? Gold : new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.18f);
            harmonyWave.Left = UIKit.Signal; harmonyWave.Right = UIKit.Accent;
            harmonyWave.Amplitude = 2f + hm * 3.5f; harmonyWave.color = new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, hasH ? 1f : 0.3f);

            // dash charges
            for (int i = 0; i < dashPips.Count; i++) dashPips[i].color = i < t.DashCharges ? UIKit.Accent : new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.18f);

            // boss / chorus bar
            bool bossActive = S.Boss != null && !S.Boss.Dead && S.Movement != null && S.Movement.Boss;
            bool chorus = S.Enemies.Group != null && !S.Enemies.Group.Dead;
            bossRoot.gameObject.SetActive(bossActive || chorus);
            if (bossActive)
            {
                bossLabel.text = "THE DISCORD   PHASE " + S.Boss.PhaseNo + (S.Boss.ShieldUp ? "   -   SHIELDED: converge waves on it" : "   -   EXPOSED!");
                bossFill.anchorMax = new Vector2(Mathf.Clamp01(S.Boss.Hp / S.Boss.MaxHp), 1f);
                bossFill.GetComponent<Image>().color = S.Boss.ShieldUp ? UIKit.Signal : UIKit.Warning;
            }
            else if (chorus) { bossLabel.text = "THE CHORUS"; bossFill.anchorMax = new Vector2(Mathf.Clamp01(S.Enemies.Group.Hp / S.Enemies.Group.MaxHp), 1f); bossFill.GetComponent<Image>().color = UIKit.Warning; }

            // banner animation
            string bannerFull = C.BannerT > 0f ? C.Banner : "";
            if (bannerFull != lastBanner) { lastBanner = bannerFull; bannerAge = 0f; }
            bannerAge += dt;
            string[] parts = bannerFull.Split('\n');
            bannerText.text = parts.Length > 0 ? parts[0] : ""; bannerSub.text = parts.Length > 1 ? parts[1] : "";
            float fade = bannerFull.Length == 0 ? 0f : Mathf.Clamp01(bannerAge / 0.25f) * Mathf.Clamp01(C.BannerT / 0.6f);
            bannerRoot.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(bannerAge / 0.35f));
            bannerText.color = new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, fade); bannerSub.color = new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, fade);
            bannerWave.Left = UIKit.Signal; bannerWave.Right = UIKit.Accent;
            bannerWave.color = new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, fade);

            tutorialText.text = TutorialLine();
            hintText.text = padActive ? "START PAUSE" : "ESC PAUSE";

            UpdatePopups();
            UpdatePanels();
        }

        string TutorialLine()
        {
            if (!C.Tutorial || S.Phase == Phase.Dead || S.Phase == Phase.Won || S.Phase == Phase.Pick) return "";
            if (!S.DidMove) return padActive ? "Move with the left stick" : "Move with W A S D";
            if (!S.DidJump) return padActive ? "Press A to jump" : "Press SPACE to jump";
            if (!S.DidSlam) return padActive ? "Press A in the air to SLAM: waves hurt Dissonants" : "Press SPACE in the air to SLAM: waves hurt Dissonants";
            if (!S.DidChime) return padActive ? "Right trigger fires a CHIME wave" : "Left-click fires a CHIME wave toward your cursor";
            if (S.PerfectCount == 0) return "Act when the ring around you tightens onto the beat for a PERFECT";
            return "";
        }

        void UpdatePopups()
        {
            var cam = S.Cam.Cam; float k = 1f / canvas.scaleFactor;
            foreach (var p in popups)
            {
                if (p.Life <= 0f) continue;
                p.Life -= Time.unscaledDeltaTime; p.World += Vector3.up * Time.unscaledDeltaTime * 1.4f;
                if (p.Life <= 0f) { p.T.gameObject.SetActive(false); continue; }
                Vector3 sp = cam.WorldToScreenPoint(p.World);
                p.T.rectTransform.anchoredPosition = new Vector2(sp.x, sp.y) * k;
                var c = p.T.color; c.a = Mathf.Clamp01(p.Life / (p.Max * 0.5f)); p.T.color = c;
                p.T.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, Mathf.Clamp01((p.Max - p.Life) / 0.15f));
            }
        }

        // ---------- panels ----------

        void UpdatePanels()
        {
            var kb = Keyboard.current; var pad = Gamepad.current;
            if (S.Phase != shownPhase)
            {
                shownPhase = S.Phase;
                if (pickPanel != null) Destroy(pickPanel);
                if (summaryPanel != null) Destroy(summaryPanel);
                if (S.Phase == Phase.Pick) BuildPick();
                if (S.Phase == Phase.Dead || S.Phase == Phase.Won) BuildSummary();
            }
            if (S.Phase == Phase.Pick && kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) C.ChooseTuning(0);
                else if (kb.digit2Key.wasPressedThisFrame) C.ChooseTuning(1);
                else if (kb.digit3Key.wasPressedThisFrame) C.ChooseTuning(2);
            }
            if (C.CanRestart && ((kb != null && (kb.rKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) || (pad != null && pad.buttonNorth.wasPressedThisFrame)))
                C.Restart();

            if (C.Paused && pausePanel == null) BuildPause();
            if (!C.Paused && pausePanel != null) { Destroy(pausePanel); pausePanel = null; if (settingsPanel != null) Destroy(settingsPanel); }
        }

        void BuildPick()
        {
            var root = UIKit.Rect(canvas.transform, "Pick", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            root.gameObject.AddComponent<Image>().color = new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.9f);
            UISkin.Picture(root, "Vig", UISkin.Vignette, new Color(UIKit.Signal.r, UIKit.Signal.g, UIKit.Signal.b, 0.28f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).preserveAspect = false;
            pickPanel = root.gameObject;
            var half = new Vector2(0.5f, 0.5f);
            UIKit.Label(root, "CHOOSE A TUNING", 64, UIKit.Ink, TextAnchor.MiddleCenter, half, half, new Vector2(-700, 300), new Vector2(700, 380));
            var wl = UIKit.Rect(root, "Wave", half, half, new Vector2(-420, 262), new Vector2(420, 304)).gameObject.AddComponent<WaveLineGraphic>(); wl.raycastTarget = false; wl.Amplitude = 9; wl.Left = UIKit.Signal; wl.Right = UIKit.Accent;
            UIKit.Label(root, "1 / 2 / 3   -   click   -   d-pad + A", 22, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.75f), TextAnchor.MiddleCenter, half, half, new Vector2(-600, 222), new Vector2(600, 258));
            Button first = null;
            for (int i = 0; i < C.Offers.Length; i++)
            {
                int slot = i; var def = TuningCatalog.All[C.Offers[i]];
                float x = (i - (C.Offers.Length - 1) / 2f) * 500f;
                Color rc = def.Rarity == Rarity.Mythic ? UIKit.Accent : def.Rarity == Rarity.Rare ? UIKit.Signal : S.Palette.Mid;
                var host = UIKit.Rect(root, "Card" + i, half, half, new Vector2(x - 220, -250), new Vector2(x + 220, 190));
                var glow = UISkin.Sliced(host, "Glow", UISkin.Panel, new Color(rc.r, rc.g, rc.b, 0.22f), Vector2.zero, Vector2.one, new Vector2(-16, -16), new Vector2(16, 16));
                glow.gameObject.AddComponent<UiPulse>().Speed = 2.4f;
                var b = UIKit.Btn(host, "", () => C.ChooseTuning(slot), 0, 26);
                var le = b.GetComponent<LayoutElement>(); if (le != null) Destroy(le);
                var rt = (RectTransform)b.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                var bi = b.GetComponent<Image>(); bi.color = Color.Lerp(UIKit.Panel, rc, 0.22f);
                b.transform.Find("Edge").GetComponent<Image>().color = new Color(rc.r, rc.g, rc.b, 0.8f);
                b.GetComponent<UiHover>().Grow = 1.06f;
                Destroy(b.transform.Find("Label").gameObject);
                // gem + rarity
                UISkin.Picture(b.transform, "GemGlow", UISkin.Glow, new Color(rc.r, rc.g, rc.b, 0.6f), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-70, -150), new Vector2(70, -10));
                UISkin.Picture(b.transform, "Gem", UISkin.Diamond, rc, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-34, -118), new Vector2(34, -50));
                UIKit.Label(b.transform, def.Rarity.ToString().ToUpper(), 18, rc, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -170), new Vector2(0, -144));
                UIKit.Label(b.transform, def.Name.ToUpper(), 36, UIKit.Ink, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -240), new Vector2(-14, -172));
                var line = UIKit.Block(b.transform, "Line", new Color(rc.r, rc.g, rc.b, 0.6f), new Vector2(0.15f, 1), new Vector2(0.85f, 1), new Vector2(0, -246), new Vector2(0, -244));
                UIKit.Label(b.transform, def.Description, 24, UIKit.Ink, TextAnchor.UpperCenter, Vector2.zero, Vector2.one, new Vector2(26, 80), new Vector2(-26, -262)).fontStyle = FontStyle.Normal;
                int st = S.Tunings.Stack(C.Offers[i]);
                UIKit.Label(b.transform, st > 0 ? $"OWNED {st}/{def.MaxStacks}  -  stacks" : $"max {def.MaxStacks} stack" + (def.MaxStacks > 1 ? "s" : ""), 18, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.72f), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1, 0), new Vector2(0, 40), new Vector2(0, 74));
                var badge = UISkin.Picture(b.transform, "Key", UISkin.Circle, new Color(rc.r, rc.g, rc.b, 0.9f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-18, 8), new Vector2(18, 44));
                UIKit.Label(badge.transform, (i + 1).ToString(), 24, UIKit.Panel, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                if (first == null) first = b;
            }
            if (first != null) UIKit.Select(first.gameObject);
            var sb = new StringBuilder("BUILD   ");
            foreach (var (d, n) in S.Tunings.Active()) sb.Append(d.Name).Append(n > 1 ? " x" + n : "").Append("    ");
            UIKit.Label(root, sb.ToString(), 20, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.75f), TextAnchor.MiddleCenter, half, half, new Vector2(-940, -330), new Vector2(940, -280));
            UiFade.Create(canvas.transform);
        }

        void BuildSummary()
        {
            bool won = S.Phase == Phase.Won;
            var root = UIKit.Rect(canvas.transform, "Summary", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            root.gameObject.AddComponent<Image>().color = new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.92f);
            summaryPanel = root.gameObject;
            var col = UIKit.Column(root, "Col", new Vector2(0.5f, 0.5f), new Vector2(860, 720), 8f, UIKit.Panel);
            UIKit.Line(col, won ? "THE DISCORD IS SILENCED" : "RUN OVER", 52, won ? UIKit.Accent : UIKit.Warning, TextAnchor.MiddleCenter, 70);
            UIKit.Line(col, $"Movement {S.Movement.Index} / 10      Score {S.Score:N0}" + (C.NewBest ? "   NEW BEST" : ""), 34, UIKit.Ink, TextAnchor.MiddleCenter, 48);
            UIKit.Line(col, $"Shards +{S.RunShards}     Kills {S.Kills}     Perfects {S.PerfectCount}     Time {(int)(S.RunTime / 60)}:{(int)(S.RunTime % 60):00}", 26, UIKit.Ink, TextAnchor.MiddleCenter, 40);
            UIKit.Line(col, "Seed " + S.Seed + (S.Daily ? "  (Daily)" : "") + (S.Heat > 0 ? "   Heat " + S.Heat : ""), 24, new Color(UIKit.Ink.r, UIKit.Ink.g, UIKit.Ink.b, 0.82f), TextAnchor.MiddleCenter, 36);
            var sb = new StringBuilder();
            foreach (var (d, n) in S.Tunings.Active()) sb.Append(d.Name).Append(n > 1 ? " x" + n : "").Append("\n");
            if (sb.Length == 0) sb.Append("(no tunings)");
            UIKit.Line(col, "BUILD", 26, UIKit.Accent, TextAnchor.MiddleCenter, 36);
            UIKit.Line(col, sb.ToString(), 22, UIKit.Ink, TextAnchor.UpperCenter, Mathf.Max(60, 28 * (S.Tunings.Active().GetEnumerator().MoveNext() ? CountActive() : 1)));
            var again = UIKit.Btn(col, "Run again  [R / Enter]", () => { if (C.CanRestart) C.Restart(); });
            UIKit.Btn(col, "Retry same seed", () => { if (C.CanRestart) C.Restart(true); });
            var copy = UIKit.Btn(col, "Copy share text", () => { }, 56, 26);
            copy.onClick.AddListener(() => { GUIUtility.systemCopyBuffer = C.ShareText(); UIKit.SetText(copy, "Copied!"); });
            UIKit.Btn(col, "Main menu", () => C.ToMenu());
            UIKit.Select(again.gameObject);
        }

        int CountActive() { int n = 0; foreach (var _ in S.Tunings.Active()) n++; return n; }

        void BuildPause()
        {
            var root = UIKit.Rect(canvas.transform, "Pause", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            root.gameObject.AddComponent<Image>().color = new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 0.86f);
            pausePanel = root.gameObject;
            var col = UIKit.Column(root, "Col", new Vector2(0.5f, 0.5f), new Vector2(520, 520), 10f, UIKit.Panel);
            UIKit.Line(col, "PAUSED", 46, UIKit.Accent, TextAnchor.MiddleCenter, 64);
            var resume = UIKit.Btn(col, "Resume", () => C.SetPaused(false));
            UIKit.Btn(col, "Settings", () => { col.gameObject.SetActive(false); settingsPanel = SettingsPanel.Build(root, () => { Destroy(settingsPanel); col.gameObject.SetActive(true); UIKit.Select(resume.gameObject); }); });
            UIKit.Btn(col, "Restart run", () => C.Restart());
            UIKit.Btn(col, "Main menu", () => C.ToMenu());
            UIKit.Btn(col, "Quit game", () => Application.Quit());
            UIKit.Select(resume.gameObject);
        }
    }
}
