using System;

namespace StandingWave.Core
{
    /// <summary>
    /// 2D wave equation on a regular grid. Pure C#, no UnityEngine dependency, allocation-free per step.
    /// World space: x,z in [-ArenaSize/2, +ArenaSize/2]. Cell (i,j) covers x index i, z index j.
    /// </summary>
    public sealed class WaveField
    {
        public const float FixedDt = 1f / 120f;
        public const int MaxStepsPerFrame = 4;
        const float Snap = 1e-5f;
        const int MaxMutes = 16;
        const int MaxDrivers = 16;

        public readonly int Cells;
        public readonly float ArenaSize;
        public readonly float CellSize;
        public readonly float Half;

        public readonly float[] H;
        public readonly float[] V;
        readonly bool[] solid;
        readonly float[] dampBase;
        readonly float[] damp;
        readonly float[] muteDamp; // absolute extra damping rate (1/s) from Mute zones

        float c;
        float baseDamping;
        float heightClamp;
        float maxInject;
        float accumulator;
        float time;

        // Reflection gain applied to solid/wall neighbours (Echo Chamber tuning). 1 = perfect reflection.
        float reflectGain = 1f;

        struct Mute { public float X, Z, Radius, Strength, TimeLeft; public bool Active; }
        struct Driver { public int Cell; public float Amp, Omega, TimeLeft; public bool Active; }
        readonly Mute[] mutes = new Mute[MaxMutes];
        readonly Driver[] drivers = new Driver[MaxDrivers];
        bool dampDirty;

        public float WaveSpeed => c;
        public float Damping => baseDamping;
        public float Time => time;
        public float Courant => c * FixedDt / CellSize;

        public WaveField(WaveParams p)
        {
            Cells = p.Cells;
            ArenaSize = p.ArenaSize;
            CellSize = ArenaSize / Cells;
            Half = ArenaSize * 0.5f;
            H = new float[Cells * Cells];
            V = new float[Cells * Cells];
            solid = new bool[Cells * Cells];
            dampBase = new float[Cells * Cells];
            damp = new float[Cells * Cells];
            muteDamp = new float[Cells * Cells];
            for (int i = 0; i < damp.Length; i++) { dampBase[i] = 1f; damp[i] = 1f; }
            SetParams(p.WaveSpeed, p.Damping);
            heightClamp = p.HeightClamp;
            maxInject = p.MaxInjectedAmplitude;
        }

        public void SetParams(float waveSpeed, float damping)
        {
            if (waveSpeed * FixedDt / CellSize >= 0.5f)
                throw new InvalidOperationException($"CFL violated: c*dt/dx = {waveSpeed * FixedDt / CellSize:F3} must stay below 0.5");
            c = waveSpeed;
            baseDamping = damping;
        }

        public void SetReflectGain(float g) => reflectGain = Math.Min(1f, g); // >1 would be unstable at walls

        public int Index(int i, int j) => j * Cells + i;

        public void Clear()
        {
            Array.Clear(H, 0, H.Length);
            Array.Clear(V, 0, V.Length);
            for (int k = 0; k < mutes.Length; k++) mutes[k].Active = false;
            for (int k = 0; k < drivers.Length; k++) drivers[k].Active = false;
            Array.Copy(dampBase, damp, damp.Length);
            Array.Clear(muteDamp, 0, muteDamp.Length);
            accumulator = 0f;
            time = 0f;
        }

        // ---------- Terrain ----------

        public void SetSolid(int i, int j, bool isSolid)
        {
            int k = Index(i, j);
            solid[k] = isSolid;
            if (isSolid) { H[k] = 0f; V[k] = 0f; }
        }

        public bool IsSolidCell(int i, int j)
        {
            if (i < 0 || j < 0 || i >= Cells || j >= Cells) return true;
            return solid[Index(i, j)];
        }

        public void SetBaseDamping(int i, int j, float multiplier)
        {
            int k = Index(i, j);
            dampBase[k] = multiplier;
            dampDirty = true;
        }

        // ---------- Coordinates ----------

        public float CellCenterX(int i) => -Half + (i + 0.5f) * CellSize;
        public float CellCenterZ(int j) => -Half + (j + 0.5f) * CellSize;

        void ToGrid(float x, float z, out float gx, out float gz)
        {
            gx = (x + Half) / CellSize - 0.5f;
            gz = (z + Half) / CellSize - 0.5f;
        }

        // ---------- Sampling ----------

        float Cell(float[] a, int i, int j)
        {
            if (i < 0) i = 0; else if (i >= Cells) i = Cells - 1;
            if (j < 0) j = 0; else if (j >= Cells) j = Cells - 1;
            return a[j * Cells + i];
        }

        float Bilinear(float[] a, float x, float z)
        {
            ToGrid(x, z, out float gx, out float gz);
            int i0 = (int)Math.Floor(gx), j0 = (int)Math.Floor(gz);
            float fx = gx - i0, fz = gz - j0;
            float a00 = Cell(a, i0, j0), a10 = Cell(a, i0 + 1, j0);
            float a01 = Cell(a, i0, j0 + 1), a11 = Cell(a, i0 + 1, j0 + 1);
            return (a00 * (1 - fx) + a10 * fx) * (1 - fz) + (a01 * (1 - fx) + a11 * fx) * fz;
        }

        public float Height(float x, float z) => Bilinear(H, x, z);
        public float Velocity(float x, float z) => Bilinear(V, x, z);

        public void Gradient(float x, float z, out float gx, out float gz)
        {
            float e = CellSize;
            gx = (Height(x + e, z) - Height(x - e, z)) / (2f * e);
            gz = (Height(x, z + e) - Height(x, z - e)) / (2f * e);
        }

        public bool IsSolid(float x, float z)
        {
            ToGrid(x, z, out float gx, out float gz);
            return IsSolidCell((int)Math.Round(gx), (int)Math.Round(gz));
        }

        /// <summary>Mean wave energy density (kinetic + potential) within a radius.</summary>
        public float Energy(float x, float z, float radius)
        {
            ToGrid(x, z, out float gx, out float gz);
            int r = (int)Math.Ceiling(radius / CellSize);
            int ci = (int)Math.Round(gx), cj = (int)Math.Round(gz);
            float sum = 0f; int n = 0;
            float r2 = radius * radius;
            for (int j = cj - r; j <= cj + r; j++)
            for (int i = ci - r; i <= ci + r; i++)
            {
                if (i < 0 || j < 0 || i >= Cells || j >= Cells) continue;
                float dx = CellCenterX(i) - x, dz = CellCenterZ(j) - z;
                if (dx * dx + dz * dz > r2) continue;
                sum += CellEnergy(i, j); n++;
            }
            return n == 0 ? 0f : sum / n;
        }

        float CellEnergy(int i, int j)
        {
            int k = Index(i, j);
            float hx = (Cell(H, i + 1, j) - Cell(H, i - 1, j)) / (2f * CellSize);
            float hz = (Cell(H, i, j + 1) - Cell(H, i, j - 1)) / (2f * CellSize);
            return 0.5f * V[k] * V[k] + 0.5f * c * c * (hx * hx + hz * hz);
        }

        public double TotalEnergy()
        {
            double e = 0;
            for (int j = 0; j < Cells; j++)
            for (int i = 0; i < Cells; i++)
                if (!solid[Index(i, j)]) e += CellEnergy(i, j);
            return e * CellSize * CellSize;
        }

        // ---------- Emitters ----------

        float ClampAmp(float amp)
        {
            if (amp > maxInject) return maxInject;
            if (amp < -maxInject) return -maxInject;
            return amp;
        }

        void AddH(int k, float dh)
        {
            if (solid[k]) return;
            float h = H[k] + dh;
            if (h > heightClamp) h = heightClamp; else if (h < -heightClamp) h = -heightClamp;
            H[k] = h;
        }

        public void AddGaussian(float x, float z, float sigma, float amp)
        {
            amp = ClampAmp(amp);
            ForEachNear(x, z, sigma * 3f, (k, dx, dz) =>
                AddH(k, amp * (float)Math.Exp(-(dx * dx + dz * dz) / (2f * sigma * sigma))));
        }

        public void AddRing(float x, float z, float radius, float thickness, float amp)
        {
            amp = ClampAmp(amp);
            ForEachNear(x, z, radius + thickness * 3f, (k, dx, dz) =>
            {
                float d = (float)Math.Sqrt(dx * dx + dz * dz) - radius;
                AddH(k, amp * (float)Math.Exp(-(d * d) / (2f * thickness * thickness)));
            });
        }

        /// <summary>One-way travelling front: seeds h and v = -c * dh/dn so the pulse only moves along dir.</summary>
        public void AddDirectional(float x, float z, float dirX, float dirZ, float width, float length, float amp)
        {
            amp = ClampAmp(amp);
            float len = (float)Math.Sqrt(dirX * dirX + dirZ * dirZ);
            if (len < 1e-6f) return;
            dirX /= len; dirZ /= len;
            float sl = length * 0.25f;       // sigma along travel
            float sw = width * 0.25f;        // sigma across travel
            float reach = Math.Max(sl, sw) * 3f;
            ForEachNear(x, z, reach, (k, dx, dz) =>
            {
                if (solid[k]) return;
                float s = dx * dirX + dz * dirZ;
                float t = -dx * dirZ + dz * dirX;
                float g = (float)Math.Exp(-(s * s) / (2f * sl * sl) - (t * t) / (2f * sw * sw));
                float h = amp * g;
                float dhds = -s / (sl * sl) * h;
                AddH(k, h);
                V[k] += -c * dhds;
            });
        }

        public void AddMute(float x, float z, float radius, float strength, float duration)
        {
            for (int m = 0; m < mutes.Length; m++)
            {
                if (mutes[m].Active) continue;
                mutes[m] = new Mute { X = x, Z = z, Radius = radius, Strength = strength, TimeLeft = duration, Active = true };
                dampDirty = true;
                return;
            }
        }

        public int AddDriver(float x, float z, float frequencyHz, float amp, float duration)
        {
            ToGrid(x, z, out float gx, out float gz);
            int i = Math.Max(0, Math.Min(Cells - 1, (int)Math.Round(gx)));
            int j = Math.Max(0, Math.Min(Cells - 1, (int)Math.Round(gz)));
            for (int d = 0; d < drivers.Length; d++)
            {
                if (drivers[d].Active) continue;
                drivers[d] = new Driver
                {
                    Cell = Index(i, j), Amp = ClampAmp(amp),
                    Omega = 2f * (float)Math.PI * frequencyHz, TimeLeft = duration, Active = true,
                };
                return d;
            }
            return -1;
        }

        void ForEachNear(float x, float z, float reach, Action3 f)
        {
            ToGrid(x, z, out float gx, out float gz);
            int r = (int)Math.Ceiling(reach / CellSize) + 1;
            int ci = (int)Math.Round(gx), cj = (int)Math.Round(gz);
            for (int j = Math.Max(0, cj - r); j <= Math.Min(Cells - 1, cj + r); j++)
            for (int i = Math.Max(0, ci - r); i <= Math.Min(Cells - 1, ci + r); i++)
                f(Index(i, j), CellCenterX(i) - x, CellCenterZ(j) - z);
        }

        delegate void Action3(int k, float dx, float dz);

        // ---------- Simulation ----------

        /// <summary>Accumulates frame time and runs up to MaxStepsPerFrame fixed steps.</summary>
        public int Advance(float frameDt)
        {
            accumulator += frameDt;
            int steps = 0;
            while (accumulator >= FixedDt && steps < MaxStepsPerFrame)
            {
                Step();
                accumulator -= FixedDt;
                steps++;
            }
            if (steps == MaxStepsPerFrame && accumulator > FixedDt) accumulator = 0f; // drop backlog
            return steps;
        }

        public void Step()
        {
            UpdateMutes();
            float dt = FixedDt;
            float k2 = c * c / (CellSize * CellSize);
            int n = Cells;
            float clamp = heightClamp;
            float gain = reflectGain;

            bool[] sol = solid;
            float[] h0 = H, v0 = V;
            for (int j = 0; j < n; j++)
            {
                int row = j * n;
                bool edgeRow = j == 0 || j == n - 1;
                for (int i = 0; i < n; i++)
                {
                    int k = row + i;
                    if (sol[k]) continue;
                    float hc = h0[k];
                    float sum;
                    if (edgeRow || i == 0 || i == n - 1)
                    {
                        sum = Neighbour(i - 1, j, hc, gain) + Neighbour(i + 1, j, hc, gain)
                            + Neighbour(i, j - 1, hc, gain) + Neighbour(i, j + 1, hc, gain);
                    }
                    else
                    {
                        float refl = hc * gain;
                        sum = (sol[k - 1] ? refl : h0[k - 1]) + (sol[k + 1] ? refl : h0[k + 1])
                            + (sol[k - n] ? refl : h0[k - n]) + (sol[k + n] ? refl : h0[k + n]);
                    }
                    v0[k] += k2 * (sum - 4f * hc) * dt;
                }
            }
            for (int k = 0; k < V.Length; k++)
            {
                if (solid[k]) { H[k] = 0f; V[k] = 0f; continue; }
                float v = V[k] * (1f - (baseDamping * damp[k] + muteDamp[k]) * dt);
                float h = H[k] + v * dt;
                if (h > clamp) { h = clamp; if (v > 0f) v = 0f; }
                else if (h < -clamp) { h = -clamp; if (v < 0f) v = 0f; }
                if (h < Snap && h > -Snap && v < Snap && v > -Snap) { h = 0f; v = 0f; }
                H[k] = h; V[k] = v;
            }
            time += dt;
            ApplyDrivers(dt);
        }

        // Neighbour value for the Laplacian. Solid or out-of-bounds neighbours substitute the centre value
        // (zero normal gradient = reflecting); gain != 1 scales the reflected part.
        float Neighbour(int i, int j, float centre, float gain)
        {
            if (i < 0 || j < 0 || i >= Cells || j >= Cells || solid[j * Cells + i]) return centre * gain + (1f - gain) * 0f;
            return H[j * Cells + i];
        }

        void ApplyDrivers(float dt)
        {
            for (int d = 0; d < drivers.Length; d++)
            {
                if (!drivers[d].Active) continue;
                drivers[d].TimeLeft -= dt;
                if (drivers[d].TimeLeft <= 0f) { drivers[d].Active = false; continue; }
                int k = drivers[d].Cell;
                if (solid[k]) continue;
                H[k] += drivers[d].Amp * (float)Math.Sin(drivers[d].Omega * time) * dt * drivers[d].Omega * 0.25f;
            }
        }

        void UpdateMutes()
        {
            bool changed = dampDirty;
            for (int m = 0; m < mutes.Length; m++)
            {
                if (!mutes[m].Active) continue;
                mutes[m].TimeLeft -= FixedDt;
                if (mutes[m].TimeLeft <= 0f) { mutes[m].Active = false; changed = true; }
            }
            if (!changed) return;
            dampDirty = false;
            Array.Copy(dampBase, damp, damp.Length);
            Array.Clear(muteDamp, 0, muteDamp.Length);
            for (int m = 0; m < mutes.Length; m++)
            {
                if (!mutes[m].Active) continue;
                var mu = mutes[m];
                float r2 = mu.Radius * mu.Radius;
                for (int j = 0; j < Cells; j++)
                for (int i = 0; i < Cells; i++)
                {
                    float dx = CellCenterX(i) - mu.X, dz = CellCenterZ(j) - mu.Z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 > r2) continue;
                    muteDamp[Index(i, j)] += mu.Strength * (1f - d2 / r2);
                }
            }
        }
    }
}
