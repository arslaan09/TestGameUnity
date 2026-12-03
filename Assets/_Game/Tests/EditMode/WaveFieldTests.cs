using System;
using NUnit.Framework;
using StandingWave.Core;

namespace StandingWave.Tests
{
    public class WaveFieldTests
    {
        static WaveParams P(float damping = 0f)
        {
            var p = WaveParams.Default;
            p.Damping = damping;
            return p;
        }

        static void Run(WaveField f, float seconds)
        {
            int steps = (int)(seconds / WaveField.FixedDt);
            for (int i = 0; i < steps; i++) f.Step();
        }

        [Test]
        public void Courant_StaysBelowHalf()
        {
            var f = new WaveField(WaveParams.Default);
            Assert.Less(f.Courant, 0.5f);
            Assert.AreEqual(0.15f, f.Courant, 1e-4f);
            Assert.Throws<InvalidOperationException>(() => f.SetParams(30f, 0.4f));
        }

        [Test]
        public void RandomEmitters_60s_NoNaN_BoundedEnergy()
        {
            var f = new WaveField(P(0.45f));
            f.SetSolid(30, 30, true);
            var rng = new Random(1234);
            double maxE = 0;
            int steps = (int)(60f / WaveField.FixedDt);
            for (int s = 0; s < steps; s++)
            {
                if (s % 30 == 0)
                {
                    float x = (float)(rng.NextDouble() * 40 - 20), z = (float)(rng.NextDouble() * 40 - 20);
                    switch (rng.Next(3))
                    {
                        case 0: f.AddGaussian(x, z, 1.5f, 2f); break;
                        case 1: f.AddRing(x, z, 3f, 0.8f, 1.5f); break;
                        default: f.AddDirectional(x, z, 1f, 0.3f, 6f, 4f, 1.5f); break;
                    }
                }
                f.Step();
                if (s % 120 == 0)
                {
                    double e = f.TotalEnergy();
                    Assert.IsFalse(double.IsNaN(e) || double.IsInfinity(e), "energy NaN/inf at step " + s);
                    maxE = Math.Max(maxE, e);
                }
            }
            for (int k = 0; k < f.H.Length; k++)
            {
                Assert.IsFalse(float.IsNaN(f.H[k]) || float.IsInfinity(f.H[k]));
                Assert.LessOrEqual(Math.Abs(f.H[k]), 3.5f + 1e-3f);
            }
            Assert.Less(maxE, 1e6);
        }

        [Test]
        public void Wall_ReflectsRoughlyIncidentEnergy()
        {
            var f = new WaveField(P(0f));
            f.AddDirectional(0f, 0f, 1f, 0f, 20f, 8f, 1f);
            double e0 = f.TotalEnergy();
            Run(f, 4f); // reaches wall at x=24 (~2.7 s) and travels back
            double e1 = f.TotalEnergy();
            Assert.AreEqual(1.0, e1 / e0, 0.15, "energy conserved through wall reflection");
            // Energy centroid should now be left of the wall, moving back (reflected), around x ~ 12.
            double sx = 0, sw = 0;
            for (int j = 0; j < f.Cells; j++)
            for (int i = 0; i < f.Cells; i++)
            {
                float w = f.H[f.Index(i, j)] * f.H[f.Index(i, j)];
                sx += w * f.CellCenterX(i); sw += w;
            }
            double cx = sx / sw;
            Assert.Greater(cx, 5.0); Assert.Less(cx, 20.0);
        }

        [Test]
        public void Decay_MatchesConfiguredDamping()
        {
            const float d = 0.45f;
            var f = new WaveField(P(d));
            f.AddGaussian(0f, 0f, 2f, 1f);
            Run(f, 0.5f);
            double e0 = f.TotalEnergy();
            Run(f, 3f);
            double e1 = f.TotalEnergy();
            double expected = Math.Exp(-d * 3.0);
            Assert.AreEqual(expected, e1 / e0, expected * 0.35);
        }

        [Test]
        public void Directional_TravelsOneWay()
        {
            var f = new WaveField(P(0f));
            f.AddDirectional(-10f, 0f, 1f, 0f, 12f, 6f, 1f);
            Run(f, 1.2f);
            double left = 0, right = 0;
            for (int j = 0; j < f.Cells; j++)
            for (int i = 0; i < f.Cells; i++)
            {
                float e = f.H[f.Index(i, j)] * f.H[f.Index(i, j)];
                if (f.CellCenterX(i) < -10f) left += e; else right += e;
            }
            Assert.Less(left, right * 0.05, "almost no energy behind the launch point");
            Assert.Greater(right, 0);
        }

        [Test]
        public void SolidColumn_Blocks_AndGapDiffracts()
        {
            double Behind(bool withGap)
            {
                var f = new WaveField(P(0f));
                int wallI = 60;
                for (int j = 0; j < f.Cells; j++)
                {
                    bool gap = withGap && j >= 46 && j <= 49;
                    if (!gap) f.SetSolid(wallI, j, true);
                }
                f.AddDirectional(-5f, 0f, 1f, 0f, 14f, 6f, 1f);
                Run(f, 2.5f);
                double e = 0;
                for (int j = 0; j < f.Cells; j++)
                for (int i = wallI + 2; i < f.Cells - 4; i++)
                    e += f.H[f.Index(i, j)] * f.H[f.Index(i, j)];
                return e;
            }
            double blocked = Behind(false);
            double diffracted = Behind(true);
            Assert.Less(blocked, 1e-6, "solid wall blocks the wave");
            Assert.Greater(diffracted, blocked * 100 + 1e-6, "a gap lets energy through");
        }

        [Test]
        public void Sampling_MatchesGridAtCellCenters()
        {
            var f = new WaveField(P(0f));
            for (int k = 0; k < f.H.Length; k++) { f.H[k] = (k % 7) * 0.1f; f.V[k] = (k % 5) * 0.2f; }
            foreach (var (i, j) in new[] { (10, 10), (0, 0), (95, 95), (47, 3) })
            {
                float x = f.CellCenterX(i), z = f.CellCenterZ(j);
                Assert.AreEqual(f.H[f.Index(i, j)], f.Height(x, z), 1e-5f);
                Assert.AreEqual(f.V[f.Index(i, j)], f.Velocity(x, z), 1e-5f);
            }
        }

        [Test]
        public void Mute_DampsWaves()
        {
            float Peak(bool mute)
            {
                var f = new WaveField(P(0f));
                if (mute) f.AddMute(8f, 0f, 6f, 30f, 10f);
                f.AddDirectional(-5f, 0f, 1f, 0f, 8f, 5f, 1f);
                Run(f, 2.6f); // front crosses the mute zone (x 2..14) and exits
                float m = 0;
                for (int j = 0; j < f.Cells; j++)
                for (int i = 0; i < f.Cells; i++)
                    if (f.CellCenterX(i) > 14.5f) m = Math.Max(m, Math.Abs(f.H[f.Index(i, j)]));
                return m;
            }
            Assert.Less(Peak(true), Peak(false) * 0.8f);
        }
    }
}
