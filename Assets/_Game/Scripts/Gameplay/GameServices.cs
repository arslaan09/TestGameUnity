using System;
using StandingWave.Audio;
using StandingWave.Core;
using UnityEngine;

namespace StandingWave.Gameplay
{
    public enum Phase { Intro, Fight, Cleared, Pick, Dead, Won }

    /// <summary>Small service bootstrap shared by gameplay systems (no singletons: created by GameBootstrap and passed around).</summary>
    public sealed class GameServices
    {
        public WaveField Field;
        public WaveSurfaceView View;
        public ArenaBuilder Arena;
        public FlowField Flow;
        public AudioService Audio;
        public RunRandom Rng;
        public SettingsData Settings;
        public PaletteDef Palette;
        public MovementDef Movement;
        public TuningState Tunings = new TuningState();
        public Modifiers Mods = Modifiers.Neutral;
        public HarmonyMeter Harmony = new HarmonyMeter();
        public Tuner Tuner;
        public EnemyManager Enemies;
        public ShardManager Shards;
        public OrbManager Orbs;
        public Feel Feel;
        public Vfx Vfx;
        public CameraRig Cam;
        public GameController Controller;
        public BossDiscord Boss;

        public Action<Vector3, string, Color> Popup = (p, t, c) => { };
        public Phase Phase;
        public int Score, RunShards, Kills, PerfectCount, Heat;
        public float RunTime;
        public int Seed;
        public bool DidMove, DidJump, DidSlam, DidChime;
        public bool Daily;

        public Color TunerColor => Palette.Tuner;
        public Color EnemyColor => Settings.colorBlind ? new Color(1f, 0.85f, 0.1f) : (Color)Palette.Enemy;
        public double Now => AudioSettings.dspTime;

        public void Impact(float x, float z, float energy01)
        {
            EventBus.Raise(new ImpactEvent { X = x, Z = z, Energy = energy01 });
            if (Audio != null && Audio.Ready)
            {
                int cell = Mathf.RoundToInt((x + Field.Half) / Field.CellSize) + 7 * Mathf.RoundToInt((z + Field.Half) / Field.CellSize);
                Audio.PlayNote(cell, energy01);
            }
        }
    }
}
