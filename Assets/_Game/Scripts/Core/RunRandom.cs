using System;
using System.Collections.Generic;

namespace StandingWave.Core
{
    /// <summary>One seeded random source per run so a seed reproduces layouts, spawns and offers.</summary>
    public sealed class RunRandom
    {
        readonly Random r;
        public readonly int Seed;
        public RunRandom(int seed) { Seed = seed; r = new Random(seed); }
        public float Value() => (float)r.NextDouble();
        public float Range(float a, float b) => a + (b - a) * Value();
        public int Range(int a, int bExclusive) => r.Next(a, bExclusive);
        public bool Chance(float p) => Value() < p;
        public T Pick<T>(IList<T> list) => list[r.Next(list.Count)];
        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = r.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }

    public static class SeedUtil
    {
        public static int Daily(DateTime utc) => Hash(utc.ToString("yyyyMMdd"));

        /// <summary>Numbers are used as-is; any other text is hashed (FNV-1a) so players can type words.</summary>
        public static int Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return Environment.TickCount & 0x7fffffff;
            text = text.Trim();
            return int.TryParse(text, out int n) ? Math.Abs(n) : Hash(text);
        }

        public static int Hash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s) { h ^= c; h *= 16777619; }
                return (int)(h & 0x7fffffff);
            }
        }
    }
}
