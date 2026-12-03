using System;
using System.Collections.Generic;
using StandingWave.Audio;
using StandingWave.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace StandingWave.Gameplay
{
    /// <summary>Owns the run: movement flow, spawning, tuning picks, death/win and restart.</summary>
    public sealed class GameController : MonoBehaviour
    {
        [NonSerialized] public GameServices S;
        [NonSerialized] public RunDirector Director;
        public int[] Offers = new int[0];
        public string Banner = "";
        public float BannerT;
        public bool Paused;
        public bool PhotoMode;
        public bool NewBest;
        public float ClearedTimer;
        public bool AutoPick;               // tests / balance probes only

        float introT, rainT, deadT;
        public int MovementIndex => S.Movement != null ? S.Movement.Index : 1;
        public bool Tutorial => S.Movement != null && S.Movement.Tutorial;

        public void Init(GameServices services) { S = services; S.Controller = this; }

        public void StartRun()
        {
            S.Phase = Phase.Intro;
            // start-with tunings bought in the Studio
            for (int i = 0; i < AppServices.Save.startTunings.Length && i < StartTunings.Length; i++)
                if (AppServices.Save.startTunings[i]) S.Tunings.Add(StartTunings[i]);
            S.Mods = S.Tunings.Compute();
            S.Tuner.ApplyTunings();
            S.Tuner.Health = S.Tuner.MaxHealth;
            BeginMovement(1);
        }

        public static readonly int[] StartTunings =
        {
            TuningCatalog.LongResonance, TuningCatalog.Amplifier, TuningCatalog.PhaseLock,
            TuningCatalog.ShardMagnet, TuningCatalog.ResonantCore, TuningCatalog.EchoChamber,
        };

        // ---------- movement setup ----------

        public void DebugBegin(int index) { BeginMovement(index); }

        void BeginMovement(int index)
        {
            var def = MovementTable.All[index - 1];
            S.Movement = def;
            var f = S.Field;
            f.Clear();
            S.Arena.Build(def, S.Rng);
            if (def.Sponge && !def.ReflectiveRim) S.Arena.ApplySponge(S.Mods.EchoSpongeMul);
            ApplyWaveMods(def);
            S.Flow.Invalidate();
            S.Enemies.ClearAll(); S.Shards.ClearAll(); S.Orbs.ClearAll();
            S.Tuner.ResetForMovement(new Vector3(0, 1f, def.Arena == ArenaKind.Ring ? 0f : -4f));
            S.Harmony.Reset();
            if (S.Boss != null) S.Boss.gameObject.SetActive(false);

            double bpm = MovementTable.Bpm(def);
            if (S.Audio.Ready) { S.Audio.StartMusic(bpm); S.Audio.SetIntensity(S.Harmony.Multiplier, index); }
            Director = def.Boss ? null : new RunDirector(def, S.Rng, S.Heat);
            S.Enemies.Group = null;
            if (def.Chorus) S.Enemies.BeginChorus(Vector3.zero);
            ApplyGrade(index);
            Banner = (def.Boss ? "THE DISCORD" : "MOVEMENT " + index) + "\n" + def.Name + (def.Rain ? "  -  Rain" : def.LowDamping ? "  -  Low damping" : def.TempoMul > 1f ? "  -  Tempo up" : def.ReflectiveRim ? "  -  Reflective rim" : "");
            BannerT = 3f; introT = 2.6f; S.Phase = Phase.Intro;
            if (def.Boss) { S.Audio.PlaySfx(Sfx.Boss, 0.8f); }
        }

        void ApplyWaveMods(MovementDef def)
        {
            float damping = 0.45f * S.Mods.DampingMul * (def.LowDamping ? 0.4f : 1f);
            float c = 9f * S.Mods.SpeedMul;
            S.Field.SetParams(c, damping);
        }

        void ApplyGrade(int idx)
        {
            Color[] g = { Color.white, new Color(0.95f, 1f, 1f), new Color(1f, 0.95f, 1f), new Color(1f, 0.9f, 0.95f), new Color(0.9f, 1f, 0.95f),
                          new Color(1f, 0.9f, 0.85f), new Color(0.85f, 0.95f, 1f), new Color(0.9f, 0.9f, 1f), new Color(1f, 0.85f, 0.95f), new Color(1f, 0.8f, 0.8f) };
            S.Feel.SetGrade(g[Mathf.Clamp(idx - 1, 0, g.Length - 1)], 5f);
        }

        public void SetTempo(double bpm) { if (S.Audio.Ready) S.Audio.SetTempo(bpm); }

        public Vector3 RandomSpawnPoint(float minFromPlayer)
        {
            var f = S.Field; float lim = f.Half - 3f;
            for (int tries = 0; tries < 30; tries++)
            {
                var p = new Vector3(S.Rng.Range(-lim, lim), 0, S.Rng.Range(-lim, lim));
                if (f.IsSolid(p.x, p.z) || f.IsSolid(p.x + 1.2f, p.z) || f.IsSolid(p.x, p.z + 1.2f) || f.IsSolid(p.x - 1.2f, p.z) || f.IsSolid(p.x, p.z - 1.2f)) continue;
                if ((p - S.Tuner.Pos).sqrMagnitude < minFromPlayer * minFromPlayer) continue;
                return p;
            }
            return new Vector3(lim, 0, lim);
        }

        // ---------- per frame ----------

        void Update()
        {
            if (S == null || S.Phase == Phase.Dead && false) return;
            var kb = UnityEngine.InputSystem.Keyboard.current; var pad = UnityEngine.InputSystem.Gamepad.current;
            bool pausePressed = (kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame && false)) || (pad != null && pad.startButton.wasPressedThisFrame);
            if (pausePressed && S.Phase != Phase.Dead && S.Phase != Phase.Won && S.Phase != Phase.Pick) SetPaused(!Paused);
            if (kb != null && kb.pKey.wasPressedThisFrame && !Paused && S.Phase != Phase.Pick) TogglePhoto();
            if (kb != null && kb.f12Key.wasPressedThisFrame) Screenshot();
            if (Paused || PhotoMode) { if (PhotoMode) { S.Cam.Free = true; } return; }

            float dt = Time.deltaTime;
            BannerT -= dt;
            S.Audio.SetIntensity(S.Harmony.Multiplier, MovementIndex);

            bool acting = S.Phase == Phase.Fight || S.Phase == Phase.Intro || S.Phase == Phase.Cleared;
            if (S.Phase != Phase.Dead && S.Phase != Phase.Won) S.Tuner.Tick(dt, acting);
            S.Field.Advance(dt);
            S.View.Refresh();
            S.Flow.Update(S.Tuner.Pos);

            switch (S.Phase)
            {
                case Phase.Intro:
                    introT -= dt;
                    S.Shards.Tick(dt);
                    if (introT <= 0f) StartFight();
                    break;
                case Phase.Fight: TickFight(dt); break;
                case Phase.Cleared:
                    ClearedTimer -= dt; S.Shards.Tick(dt); S.Orbs.Tick(dt);
                    if (ClearedTimer <= 0f) AfterCleared();
                    break;
                case Phase.Pick: S.Shards.Tick(dt); if (AutoPick) ChooseTuning(S.Rng.Range(0, Offers.Length)); break;
                case Phase.Dead: deadT += Time.unscaledDeltaTime; break;
                case Phase.Won: S.Shards.Tick(dt); deadT += Time.unscaledDeltaTime; break;
            }
        }

        void StartFight()
        {
            S.Phase = Phase.Fight;
            if (S.Movement.Boss) { if (S.Boss == null) S.Boss = BossDiscord.Create(S, S.Enemies.Active.Count >= 0 ? transform : transform); S.Boss.Begin(); }
        }

        void TickFight(float dt)
        {
            S.RunTime += dt;
            var def = S.Movement;
            if (!def.Boss)
            {
                if (Director != null && Director.Tick(dt, S.Enemies.Count, 60, out var req))
                {
                    var pos = RandomSpawnPoint(8f);
                    S.Enemies.SpawnAt(req.Kind, req.Elite, req.Mod, pos, null);
                }
                if (def.Rain) { rainT -= dt; if (rainT <= 0f) { rainT = 0.22f; var p = RandomSpawnPoint(0f); S.Field.AddGaussian(p.x, p.z, 0.9f, 0.3f); } }
            }
            S.Enemies.Tick(dt); S.Shards.Tick(dt); S.Orbs.Tick(dt);
            if (S.Boss != null && !S.Boss.Dead && def.Boss) S.Boss.Tick(dt);

            if (!S.Tuner.Alive) { Die(); return; }

            bool cleared = def.Boss ? (S.Boss != null && S.Boss.Dead)
                                    : Director.Remaining == 0 && S.Enemies.Count == 0;
            if (cleared) Cleared();
        }

        void Cleared()
        {
            S.Phase = Phase.Cleared; ClearedTimer = S.Movement.Boss ? 3.2f : 2.0f;
            S.Score += 100 * S.Movement.Index;
            if (S.Tuner.Health < S.Tuner.MaxHealth) S.Tuner.Heal(1);   // breather between Movements (no passive regen otherwise)
            EventBus.Raise(new MovementCleared { Index = S.Movement.Index });
            S.Audio.PlaySfx(Sfx.Pick, 0.9f);
            Banner = S.Movement.Boss ? "THE DISCORD IS SILENCED" : "MOVEMENT CLEARED"; BannerT = 2f;
            S.Feel.AddTrauma(0.3f);
        }

        void AfterCleared()
        {
            if (S.Movement.Boss) { Win(); return; }
            Offers = S.Tunings.Offers(S.Rng, S.Movement.Index);
            S.Phase = Phase.Pick;
        }

        public void ChooseTuning(int slot)
        {
            if (S.Phase != Phase.Pick || slot < 0 || slot >= Offers.Length) return;
            S.Tunings.Add(Offers[slot]);
            S.Mods = S.Tunings.Compute();
            S.Tuner.ApplyTunings();
            S.Audio.PlaySfx(Sfx.Pick, 1f);
            BeginMovement(S.Movement.Index + 1);
        }

        // ---------- end of run ----------

        void Die()
        {
            S.Phase = Phase.Dead; deadT = 0f;
            S.Audio.StopMusic(); S.Audio.PlaySfx(Sfx.Lose, 1f);
            S.Feel.SlowMo(0.8f, 0.3f);
            Persist(false);
        }

        void Win()
        {
            S.Phase = Phase.Won; deadT = 0f;
            S.Audio.PlaySfx(Sfx.Win, 1f);
            Persist(true);
        }

        void Persist(bool won)
        {
            var sv = AppServices.Save;
            sv.shards += S.RunShards; sv.runs++;
            NewBest = S.Score > sv.bestScore;
            if (NewBest) sv.bestScore = S.Score;
            sv.bestMovement = Mathf.Max(sv.bestMovement, S.Movement.Index);
            if (won) sv.wins++;
            if (S.Daily)
            {
                string today = DateTime.UtcNow.ToString("yyyy-MM-dd");
                if (sv.dailyDate != today) { sv.dailyDate = today; sv.dailyBest = 0; sv.dailyMovement = 0; }
                sv.dailyBest = Mathf.Max(sv.dailyBest, S.Score); sv.dailyMovement = Mathf.Max(sv.dailyMovement, S.Movement.Index);
            }
            sv.tutorialDone = true;
            AppServices.Persist();
        }

        public bool CanRestart => (S.Phase == Phase.Dead || S.Phase == Phase.Won) && deadT > 0.6f;

        public void Restart(bool sameSeed = false)
        {
            Time.timeScale = 1f; EventBus.Clear();
            RunRequest.Pending = new RunRequest { Seed = (sameSeed || S.Daily) ? S.Seed : (int)(DateTime.UtcNow.Ticks & 0x7fffffff), Daily = S.Daily, Heat = S.Heat };
            SceneManager.LoadScene(SceneNames.Game);
        }

        public void ToMenu() { Time.timeScale = 1f; EventBus.Clear(); SceneManager.LoadScene(SceneNames.Menu); }

        // ---------- pause / photo / screenshot ----------

        public void SetPaused(bool p)
        {
            Paused = p; S.Feel.Frozen = p; Time.timeScale = p ? 0f : 1f;
            if (S.Audio.Ready) S.Audio.SetMusicDuck(p ? 0.4f : 1f);
        }

        void TogglePhoto()
        {
            PhotoMode = !PhotoMode; S.Feel.Frozen = PhotoMode; Time.timeScale = PhotoMode ? 0f : 1f;
            if (!PhotoMode) S.Cam.EndFree();
        }

        public void Screenshot()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, "..", "Screenshots");
            System.IO.Directory.CreateDirectory(dir);
            string file = System.IO.Path.Combine(dir, "StandingWave_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(file, 2);
            S.Popup(S.Tuner.Pos + Vector3.up * 3f, "Screenshot saved", Color.white);
        }

        public string ShareText() =>
            $"Standing Wave - Movement {S.Movement.Index}/10 | Score {S.Score} | Shards {S.RunShards} | Seed {S.Seed}" + (S.Daily ? " (Daily)" : "") + " | v" + Application.version;

        void OnDestroy() { EventBus.Clear(); Time.timeScale = 1f; }
    }
}
