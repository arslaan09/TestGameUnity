using System;
using System.Collections.Generic;

namespace StandingWave.Core
{
    public enum ArenaKind { OpenHall, FourPillars, Ring, Chambers, Cathedral, BossArena }

    public sealed class MovementDef
    {
        public int Index;
        public string Name;
        public ArenaKind Arena;
        public int Skitters, Sirens, Bulwarks, EliteBulwarks, EliteMixed;
        public bool Chorus, Boss, Rain, LowDamping, ReflectiveRim, Tutorial;
        public float TempoMul = 1f;
        public bool Sponge;
        public float BaseBpm;

        public int TotalEnemies => Skitters + Sirens + Bulwarks + EliteBulwarks + EliteMixed + (Chorus ? 3 : 0);
    }

    public static class MovementTable
    {
        public const int Count = 10;
        public static readonly MovementDef[] All = Build();

        static MovementDef[] Build()
        {
            MovementDef M(int i, string n, ArenaKind a, int sk, int si, int bu, Action<MovementDef> f = null)
            {
                var d = new MovementDef { Index = i, Name = n, Arena = a, Skitters = sk, Sirens = si, Bulwarks = bu, BaseBpm = 96 };
                f?.Invoke(d);
                return d;
            }
            return new[]
            {
                M(1, "Open Hall", ArenaKind.OpenHall, 10, 0, 0, d => { d.Tutorial = true; d.Sponge = true; }),
                M(2, "Open Hall", ArenaKind.OpenHall, 16, 2, 0, d => d.Sponge = true),
                M(3, "Four Pillars", ArenaKind.FourPillars, 14, 0, 1),
                M(4, "Four Pillars", ArenaKind.FourPillars, 12, 2, 2),
                M(5, "The Ring", ArenaKind.Ring, 8, 0, 0, d => d.Chorus = true),
                M(6, "The Ring", ArenaKind.Ring, 6, 5, 0, d => { d.Rain = true; d.EliteMixed = 3; }),
                M(7, "Chambers", ArenaKind.Chambers, 10, 3, 2, d => { d.LowDamping = true; d.EliteMixed = 2; }),
                M(8, "Chambers", ArenaKind.Chambers, 10, 3, 2, d => { d.EliteBulwarks = 2; d.TempoMul = 1.10f; }),
                M(9, "Cathedral", ArenaKind.Cathedral, 14, 4, 3, d => { d.ReflectiveRim = true; d.EliteMixed = 3; }),
                M(10, "The Discord", ArenaKind.BossArena, 0, 0, 0, d => { d.Boss = true; }),
            };
        }

        /// <summary>BPM varies +-10% across the run, deterministic per index.</summary>
        public static double Bpm(MovementDef d)
        {
            double[] wobble = { 0, 0.04, -0.03, 0.06, 0.02, -0.05, 0.08, 0.0, -0.07, 0.03 };
            return 96.0 * (1.0 + wobble[d.Index - 1]) * d.TempoMul;
        }
    }

    public struct SpawnRequest { public EnemyKind Kind; public bool Elite; public int Mod; public bool ChorusMember; }

    /// <summary>
    /// Budget-driven spawner: surges of 15-20 s separated by 5 s lulls, deterministic from the run seed.
    /// The game asks for spawns each frame; positions (never within 8 m of the player) are chosen by the caller.
    /// </summary>
    public sealed class RunDirector
    {
        public const float LullSeconds = 5f;
        readonly List<SpawnRequest> queue = new List<SpawnRequest>();
        readonly RunRandom rng;
        int next;
        float timer, surgeLeft, surgeLen, interval;
        bool inSurge = true;
        public int Remaining => queue.Count - next;
        public int TotalPlanned => queue.Count;

        public RunDirector(MovementDef def, RunRandom rng, int heat)
        {
            this.rng = rng;
            float mul = 1f + 0.1f * heat;
            void Add(EnemyKind k, int n, bool elite = false, bool chorus = false)
            {
                n = (int)Math.Ceiling(n * mul);
                for (int i = 0; i < n; i++) queue.Add(new SpawnRequest { Kind = k, Elite = elite, Mod = elite ? rng.Range(0, 4) : 0, ChorusMember = chorus });
            }
            if (def.Chorus)
            {
                for (int i = 0; i < 3; i++) queue.Add(new SpawnRequest { Kind = EnemyKind.Bulwark, ChorusMember = true });
            }
            Add(EnemyKind.Skitter, def.Skitters);
            Add(EnemyKind.Siren, def.Sirens);
            Add(EnemyKind.Bulwark, def.Bulwarks);
            Add(EnemyKind.Bulwark, def.EliteBulwarks, true);
            for (int i = 0; i < def.EliteMixed; i++)
                queue.Add(new SpawnRequest { Kind = rng.Pick(new[] { EnemyKind.Skitter, EnemyKind.Siren, EnemyKind.Bulwark }), Elite = true, Mod = rng.Range(0, 4) });
            // Keep the Chorus (first three) at the front, shuffle the rest.
            int start = def.Chorus ? 3 : 0;
            var rest = queue.GetRange(start, queue.Count - start);
            rng.Shuffle(rest);
            queue.RemoveRange(start, queue.Count - start);
            queue.AddRange(rest);
            BeginSurge();
        }

        void BeginSurge()
        {
            inSurge = true;
            surgeLen = rng.Range(15f, 20f);
            surgeLeft = surgeLen;
            int perSurge = Math.Max(4, (int)Math.Ceiling(queue.Count / 3f));
            interval = surgeLen / perSurge;
            timer = 0f;
        }

        /// <summary>Returns true and the next request when an enemy should spawn now.</summary>
        public bool Tick(float dt, int alive, int aliveCap, out SpawnRequest req)
        {
            req = default;
            if (next >= queue.Count) return false;
            if (inSurge)
            {
                surgeLeft -= dt;
                timer -= dt;
                if (surgeLeft <= 0f) { inSurge = false; timer = LullSeconds; return false; }
                if (timer <= 0f && alive < aliveCap)
                {
                    timer += interval;
                    req = queue[next++];
                    return true;
                }
                return false;
            }
            timer -= dt;
            if (timer <= 0f) BeginSurge();
            return false;
        }

        public SpawnRequest Peek(int i) => queue[i];
    }
}
