using StandingWave.Core;
using UnityEngine;

namespace StandingWave.Gameplay
{
    /// <summary>Breadth-first distance field from the player's cell over non-solid cells; enemies follow its gradient around pillars (no NavMesh).</summary>
    public sealed class FlowField
    {
        readonly WaveField f;
        readonly int n;
        readonly int[] dist;
        readonly int[] queue;
        int lastCell = -1;
        bool anySolid;
        static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public FlowField(WaveField field)
        {
            f = field; n = f.Cells; dist = new int[n * n]; queue = new int[n * n];
        }

        public void Invalidate() { lastCell = -1; }

        public void Update(Vector3 target)
        {
            int ci = Mathf.Clamp((int)((target.x + f.Half) / f.CellSize), 0, n - 1);
            int cj = Mathf.Clamp((int)((target.z + f.Half) / f.CellSize), 0, n - 1);
            int cell = cj * n + ci;
            if (cell == lastCell) return;
            lastCell = cell;
            anySolid = false;
            for (int k = 0; k < dist.Length; k++) { dist[k] = -1; if (f.IsSolidCell(k % n, k / n)) anySolid = true; }
            if (!anySolid) return;
            int head = 0, tail = 0;
            if (f.IsSolidCell(ci, cj)) { // target inside a solid: find nearest free cell
                for (int r = 1; r < 6 && head == tail; r++)
                    for (int dz = -r; dz <= r && head == tail; dz++)
                        for (int dx = -r; dx <= r; dx++)
                            if (!f.IsSolidCell(ci + dx, cj + dz)) { cell = (cj + dz) * n + ci + dx; goto found; }
            }
            found:
            dist[cell] = 0; queue[tail++] = cell;
            while (head < tail)
            {
                int c = queue[head++]; int x = c % n, z = c / n;
                for (int d = 0; d < 8; d++)
                {
                    int nx = x + DX[d], nz = z + DZ[d];
                    if (nx < 0 || nz < 0 || nx >= n || nz >= n || f.IsSolidCell(nx, nz)) continue;
                    if (d >= 4 && (f.IsSolidCell(x + DX[d], z) || f.IsSolidCell(x, z + DZ[d]))) continue; // no corner cutting
                    int nc = nz * n + nx;
                    if (dist[nc] >= 0) continue;
                    dist[nc] = dist[c] + 1; queue[tail++] = nc;
                }
            }
        }

        /// <summary>Unit direction (xz) toward the target. Falls back to a straight line when the arena has no solids.</summary>
        public Vector3 Direction(Vector3 from, Vector3 target)
        {
            Vector3 straight = target - from; straight.y = 0f;
            if (!anySolid) return straight.sqrMagnitude > 1e-4f ? straight.normalized : Vector3.zero;
            int x = Mathf.Clamp((int)((from.x + f.Half) / f.CellSize), 0, n - 1);
            int z = Mathf.Clamp((int)((from.z + f.Half) / f.CellSize), 0, n - 1);
            int d0 = dist[z * n + x];
            if (d0 < 0) return straight.sqrMagnitude > 1e-4f ? straight.normalized : Vector3.zero;
            if (d0 <= 3) return straight.sqrMagnitude > 1e-4f ? straight.normalized : Vector3.zero;
            int best = d0, bx = 0, bz = 0;
            for (int d = 0; d < 8; d++)
            {
                int nx = x + DX[d], nz = z + DZ[d];
                if (nx < 0 || nz < 0 || nx >= n || nz >= n) continue;
                int dd = dist[nz * n + nx];
                if (dd >= 0 && dd < best) { best = dd; bx = DX[d]; bz = DZ[d]; }
            }
            if (bx == 0 && bz == 0) return straight.sqrMagnitude > 1e-4f ? straight.normalized : Vector3.zero;
            return new Vector3(bx, 0, bz).normalized;
        }
    }
}
