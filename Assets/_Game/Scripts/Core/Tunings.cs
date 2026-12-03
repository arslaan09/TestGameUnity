using System;
using System.Collections.Generic;

namespace StandingWave.Core
{
    public enum Rarity { Common, Rare, Mythic }

    public sealed class TuningDef
    {
        public readonly string Id, Name, Description;
        public readonly Rarity Rarity;
        public readonly int MaxStacks;
        public TuningDef(string id, string name, string desc, Rarity rarity, int maxStacks = 3)
        { Id = id; Name = name; Description = desc; Rarity = rarity; MaxStacks = maxStacks; }
    }

    /// <summary>Effective run modifiers derived from tuning stacks (stacking math lives here so it is unit-testable).</summary>
    public struct Modifiers
    {
        public float DampingMul, SpeedMul, AmpMul, SurfAccelMul, PerfectMul, PerfectWindowBonus, EchoSpongeMul;
        public int Overtone, Surfboard, Tremor, Spiral, AntiPhase, SonicBoom, Totem, Counterpoint, ExtraHealth, Magnet;
        public bool TuningFork, GrandChord;

        public static Modifiers Neutral => new Modifiers
        {
            DampingMul = 1f, SpeedMul = 1f, AmpMul = 1f, SurfAccelMul = 1f, PerfectMul = 1.5f, EchoSpongeMul = 1f,
        };
    }

    public static class TuningCatalog
    {
        public const int LongResonance = 0, SwiftMedium = 1, Amplifier = 2, Overtone = 3, PhaseLock = 4, Surfboard = 5,
            TremorStep = 6, EchoChamber = 7, SpiralChime = 8, AntiPhase = 9, SonicBoom = 10, MetronomeTotem = 11,
            Counterpoint = 12, ResonantCore = 13, ShardMagnet = 14, TuningFork = 15, GrandChord = 16;

        public static readonly TuningDef[] All =
        {
            new TuningDef("long_resonance", "Long Resonance", "Wave damping -20%: ripples live longer.", Rarity.Common),
            new TuningDef("swift_medium", "Swift Medium", "Wave speed +12%.", Rarity.Common),
            new TuningDef("amplifier", "Amplifier", "Emitted amplitude +15%.", Rarity.Common),
            new TuningDef("overtone", "Overtone", "Slam spawns a weaker second ring after 0.35 s.", Rarity.Common),
            new TuningDef("phase_lock", "Phase Lock", "Perfect window +25 ms; Perfect bonus x1.5 -> x1.75.", Rarity.Rare),
            new TuningDef("surfboard", "Surfboard", "Surf acceleration +35%; nearby enemies take stress while you surf.", Rarity.Rare),
            new TuningDef("tremor_step", "Tremor Step", "Footsteps emit tiny ripples.", Rarity.Common),
            new TuningDef("echo_chamber", "Echo Chamber", "Rim absorption -35%: waves return from the walls stronger.", Rarity.Common),
            new TuningDef("spiral_chime", "Spiral Chime", "Chime fires a spiral twin wave.", Rarity.Rare),
            new TuningDef("anti_phase", "Anti-Phase", "Counterpulse releases an inverted shock when it ends.", Rarity.Rare),
            new TuningDef("sonic_boom", "Sonic Boom", "Dash leaves a cone wave behind.", Rarity.Rare),
            new TuningDef("metronome_totem", "Metronome Totem", "Three Perfects in a row spawn a pulsing emitter for 6 s.", Rarity.Rare),
            new TuningDef("counterpoint", "Counterpoint", "Enemies hit by two different wave sources within 0.5 s take x2 damage.", Rarity.Rare),
            new TuningDef("resonant_core", "Resonant Core", "+1 max health; heal 1 cell every 25 Perfect actions.", Rarity.Rare),
            new TuningDef("shard_magnet", "Shard Magnet", "Shards drift toward you.", Rarity.Common),
            new TuningDef("tuning_fork", "Tuning Fork", "Each Slam also fires a delayed echo from each arena corner.", Rarity.Mythic, 1),
            new TuningDef("grand_chord", "Grand Chord", "At Harmony x4, an automatic Chime fires every 4 s.", Rarity.Mythic, 1),
        };

        public static int Count => All.Length;
    }

    public sealed class TuningState
    {
        readonly int[] stacks = new int[TuningCatalog.Count];
        public int Stack(int id) => stacks[id];

        public bool CanTake(int id) => stacks[id] < TuningCatalog.All[id].MaxStacks;
        public void Add(int id) { if (CanTake(id)) stacks[id]++; }

        public IEnumerable<(TuningDef def, int stacks)> Active()
        {
            for (int i = 0; i < stacks.Length; i++)
                if (stacks[i] > 0) yield return (TuningCatalog.All[i], stacks[i]);
        }

        public Modifiers Compute()
        {
            var m = Modifiers.Neutral;
            m.DampingMul = Math.Max(0.2f, 1f - 0.2f * stacks[TuningCatalog.LongResonance]);
            m.SpeedMul = 1f + 0.12f * stacks[TuningCatalog.SwiftMedium];
            m.AmpMul = 1f + 0.15f * stacks[TuningCatalog.Amplifier];
            m.Overtone = stacks[TuningCatalog.Overtone];
            m.PerfectWindowBonus = 0.025f * stacks[TuningCatalog.PhaseLock];
            m.PerfectMul = 1.5f + 0.25f * stacks[TuningCatalog.PhaseLock];
            m.Surfboard = stacks[TuningCatalog.Surfboard];
            m.SurfAccelMul = 1f + 0.35f * m.Surfboard;
            m.Tremor = stacks[TuningCatalog.TremorStep];
            m.EchoSpongeMul = Math.Max(0.1f, 1f - 0.35f * stacks[TuningCatalog.EchoChamber]);
            m.Spiral = stacks[TuningCatalog.SpiralChime];
            m.AntiPhase = stacks[TuningCatalog.AntiPhase];
            m.SonicBoom = stacks[TuningCatalog.SonicBoom];
            m.Totem = stacks[TuningCatalog.MetronomeTotem];
            m.Counterpoint = stacks[TuningCatalog.Counterpoint];
            m.ExtraHealth = stacks[TuningCatalog.ResonantCore];
            m.Magnet = stacks[TuningCatalog.ShardMagnet];
            m.TuningFork = stacks[TuningCatalog.TuningFork] > 0;
            m.GrandChord = stacks[TuningCatalog.GrandChord] > 0;
            return m;
        }

        /// <summary>Three distinct offers weighted by rarity. Mythic offers start at Movement 6.</summary>
        public int[] Offers(RunRandom rng, int movement, int count = 3)
        {
            var pool = new List<int>();
            var weight = new List<float>();
            for (int i = 0; i < TuningCatalog.Count; i++)
            {
                var d = TuningCatalog.All[i];
                if (!CanTake(i)) continue;
                if (d.Rarity == Rarity.Mythic && movement < 6) continue;
                pool.Add(i);
                weight.Add(d.Rarity == Rarity.Common ? 10f : d.Rarity == Rarity.Rare ? 6f : 3f);
            }
            var result = new List<int>();
            while (result.Count < count && pool.Count > 0)
            {
                float total = 0; foreach (var w in weight) total += w;
                float roll = rng.Value() * total;
                int pick = 0;
                for (; pick < pool.Count - 1; pick++) { roll -= weight[pick]; if (roll <= 0) break; }
                result.Add(pool[pick]);
                pool.RemoveAt(pick); weight.RemoveAt(pick);
            }
            return result.ToArray();
        }
    }
}
