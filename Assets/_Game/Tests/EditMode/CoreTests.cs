using System.IO;
using System.Linq;
using NUnit.Framework;
using StandingWave.Core;

namespace StandingWave.Tests
{
    public class CoreTests
    {
        [Test]
        public void Beat_WindowMath()
        {
            var c = new BeatClock();
            c.Start(10.0, 96);                      // beat = 0.625 s
            Assert.AreEqual(0.0, c.Offset(10.625), 1e-9);
            Assert.IsTrue(c.IsPerfect(10.625 + 0.069, 0.070));
            Assert.IsFalse(c.IsPerfect(10.625 + 0.071, 0.070));
            Assert.IsTrue(c.IsPerfect(10.625 - 0.069, 0.070));
            Assert.AreEqual(-0.1, c.Offset(10.625 - 0.1), 1e-9);
            c.Retempo(20.0, 120);
            Assert.AreEqual(c.Phase(20.0), c.Phase(20.0 + 1e-9), 1e-6, "no phase jump");
        }

        [Test]
        public void Harmony_RisesAndResets()
        {
            var h = new HarmonyMeter();
            Assert.AreEqual(1, h.Multiplier);
            for (int i = 0; i < 3; i++) h.Perfect();
            Assert.AreEqual(2, h.Multiplier);
            for (int i = 0; i < 30; i++) h.Perfect();
            Assert.AreEqual(4, h.Multiplier);
            h.Miss();
            Assert.AreEqual(1, h.Multiplier);
        }

        [Test]
        public void Tunings_StackingMath()
        {
            var t = new TuningState();
            t.Add(TuningCatalog.LongResonance); t.Add(TuningCatalog.LongResonance);
            t.Add(TuningCatalog.Amplifier);
            t.Add(TuningCatalog.PhaseLock); t.Add(TuningCatalog.PhaseLock);
            var m = t.Compute();
            Assert.AreEqual(0.6f, m.DampingMul, 1e-5f);
            Assert.AreEqual(1.15f, m.AmpMul, 1e-5f);
            Assert.AreEqual(0.05f, m.PerfectWindowBonus, 1e-5f);
            Assert.AreEqual(2.0f, m.PerfectMul, 1e-5f);
            for (int i = 0; i < 6; i++) t.Add(TuningCatalog.Amplifier);
            Assert.AreEqual(3, t.Stack(TuningCatalog.Amplifier), "stacks cap at 3");
            t.Add(TuningCatalog.TuningFork); t.Add(TuningCatalog.TuningFork);
            Assert.AreEqual(1, t.Stack(TuningCatalog.TuningFork), "mythic caps at 1");
        }

        [Test]
        public void Tunings_OffersAreDistinct_AndMythicGated()
        {
            var t = new TuningState();
            var rng = new RunRandom(5);
            for (int i = 0; i < 200; i++)
            {
                var early = t.Offers(rng, 2);
                Assert.AreEqual(3, early.Length);
                Assert.AreEqual(3, early.Distinct().Count());
                Assert.IsFalse(early.Contains(TuningCatalog.TuningFork) || early.Contains(TuningCatalog.GrandChord));
            }
            bool sawMythic = false;
            for (int i = 0; i < 400; i++) sawMythic |= t.Offers(rng, 7).Any(o => TuningCatalog.All[o].Rarity == Rarity.Mythic);
            Assert.IsTrue(sawMythic);
        }

        [Test]
        public void Director_IsDeterministic_AndSpendsWholeBudget()
        {
            string Run(int seed)
            {
                var def = MovementTable.All[3];
                var d = new RunDirector(def, new RunRandom(seed), 0);
                var sb = new System.Text.StringBuilder();
                for (float t = 0; t < 400f && d.Remaining > 0; t += 0.1f)
                    if (d.Tick(0.1f, 0, 99, out var r)) sb.Append((int)r.Kind).Append(r.Elite ? "e" : "").Append(',');
                Assert.AreEqual(0, d.Remaining);
                return sb.ToString();
            }
            Assert.AreEqual(Run(42), Run(42));
            Assert.AreNotEqual(Run(42), Run(43));
            Assert.AreEqual(MovementTable.All[3].TotalEnemies, Run(42).Split(',', System.StringSplitOptions.RemoveEmptyEntries).Length);
        }

        [Test]
        public void Director_RespectsAliveCap()
        {
            var d = new RunDirector(MovementTable.All[1], new RunRandom(1), 0);
            for (float t = 0; t < 60f; t += 0.1f) Assert.IsFalse(d.Tick(0.1f, 99, 5, out _));
        }

        [Test]
        public void Seeds_DailyIsStable_AndParseHashesWords()
        {
            var day = new System.DateTime(2026, 12, 3, 0, 0, 0, System.DateTimeKind.Utc);
            Assert.AreEqual(SeedUtil.Daily(day), SeedUtil.Daily(day.AddHours(20)));
            Assert.AreNotEqual(SeedUtil.Daily(day), SeedUtil.Daily(day.AddDays(1)));
            Assert.AreEqual(123, SeedUtil.Parse("123"));
            Assert.AreEqual(SeedUtil.Parse("standing wave"), SeedUtil.Parse("standing wave"));
        }

        [Test]
        public void Save_RoundTrip_And_CorruptionRecovery()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sw_test_" + System.Guid.NewGuid().ToString("N"));
            string path = Path.Combine(dir, "save.json");
            try
            {
                var d = new SaveData { shards = 77, bestScore = 1234 };
                d.settings.master = 0.5f;
                SaveService.Write(d, path);
                var r = SaveService.Read(path);
                Assert.AreEqual(77, r.shards); Assert.AreEqual(0.5f, r.settings.master, 1e-5f);

                d.shards = 99;
                SaveService.Write(d, path);               // creates a backup of the previous (77)
                File.WriteAllText(path, "{ not json !!");   // corrupt the main file
                var rec = SaveService.Read(path);
                Assert.AreEqual(77, rec.shards, "falls back to the backup");

                File.WriteAllText(path + ".bak", "garbage");
                Assert.AreEqual(0, SaveService.Read(path).shards, "falls back to defaults");
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Test]
        public void MovementTable_MatchesSpec()
        {
            Assert.AreEqual(10, MovementTable.All.Length);
            Assert.AreEqual(10, MovementTable.All[0].Skitters);
            Assert.IsTrue(MovementTable.All[4].Chorus);
            Assert.IsTrue(MovementTable.All[9].Boss);
            foreach (var m in MovementTable.All)
            {
                double bpm = MovementTable.Bpm(m);
                Assert.That(bpm, Is.InRange(96 * 0.89, 96 * 1.22));
            }
        }
    }
}
