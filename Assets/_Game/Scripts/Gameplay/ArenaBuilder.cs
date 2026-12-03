using System.Collections.Generic;
using StandingWave.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace StandingWave.Gameplay
{
    /// <summary>Generates solid masks in code (per arena kind) and one merged visual mesh for them.</summary>
    public sealed class ArenaBuilder
    {
        const float WallHeight = 2.6f;
        readonly WaveField f;
        readonly Transform root;
        readonly MeshFilter solidMf;
        readonly Color tint;

        public ArenaBuilder(WaveField field, Transform parent, Color wallColor)
        {
            f = field; tint = wallColor;
            root = new GameObject("Arena").transform; root.SetParent(parent, false);
            var go = new GameObject("Solids");
            go.transform.SetParent(root, false);
            solidMf = go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLib.Lit(wallColor, 0.72f, 0.36f);
            BuildRim();
        }

        void BuildRim()
        {
            float h = f.Half, t = 0.5f;
            var mat = MaterialLib.Lit(tint * 0.62f, 0.68f, 0.34f);
            var edge = MaterialLib.Lit(Color.Lerp(tint, tint * 1.45f, 0.3f), 0.72f, 0.52f);
            void Seg(string n, Vector3 pos, Vector3 scale)
            {
                var g = new GameObject(n); g.transform.SetParent(root, false);
                g.transform.localPosition = pos; g.transform.localScale = scale;
                g.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Cube();
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            void Strip(string n, Vector3 pos, Vector3 scale)
            {
                var g = new GameObject(n); g.transform.SetParent(root, false);
                g.transform.localPosition = pos; g.transform.localScale = scale;
                g.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Cube();
                g.AddComponent<MeshRenderer>().sharedMaterial = edge;
            }
            Seg("RimN", new Vector3(0, 0.3f, h + t * 0.5f), new Vector3(f.ArenaSize + 2 * t, 1.2f, t));
            Seg("RimS", new Vector3(0, 0.3f, -h - t * 0.5f), new Vector3(f.ArenaSize + 2 * t, 1.2f, t));
            Seg("RimE", new Vector3(h + t * 0.5f, 0.3f, 0), new Vector3(t, 1.2f, f.ArenaSize));
            Seg("RimW", new Vector3(-h - t * 0.5f, 0.3f, 0), new Vector3(t, 1.2f, f.ArenaSize));
            Strip("RimCapN", new Vector3(0, 0.91f, h + t * 0.5f), new Vector3(f.ArenaSize + 2 * t, 0.08f, t));
            Strip("RimCapS", new Vector3(0, 0.91f, -h - t * 0.5f), new Vector3(f.ArenaSize + 2 * t, 0.08f, t));
            Strip("RimCapE", new Vector3(h + t * 0.5f, 0.91f, 0), new Vector3(t, 0.08f, f.ArenaSize));
            Strip("RimCapW", new Vector3(-h - t * 0.5f, 0.91f, 0), new Vector3(t, 0.08f, f.ArenaSize));
        }

        public void Clear()
        {
            for (int j = 0; j < f.Cells; j++)
                for (int i = 0; i < f.Cells; i++) { f.SetSolid(i, j, false); f.SetBaseDamping(i, j, 1f); }
        }

        public void Block(float cx, float cz, float halfX, float halfZ)
        {
            for (int j = 0; j < f.Cells; j++)
            for (int i = 0; i < f.Cells; i++)
            {
                float x = f.CellCenterX(i), z = f.CellCenterZ(j);
                if (Mathf.Abs(x - cx) <= halfX && Mathf.Abs(z - cz) <= halfZ) f.SetSolid(i, j, true);
            }
        }

        public void Build(MovementDef d, RunRandom rng)
        {
            Clear();
            switch (d.Arena)
            {
                case ArenaKind.FourPillars:
                    foreach (var sx in new[] { -10f, 10f }) foreach (var sz in new[] { -10f, 10f }) Block(sx, sz, 2f, 2f);
                    break;
                case ArenaKind.Ring:
                    for (int j = 0; j < f.Cells; j++)
                    for (int i = 0; i < f.Cells; i++)
                    {
                        float x = f.CellCenterX(i), z = f.CellCenterZ(j);
                        float r = Mathf.Sqrt(x * x + z * z);
                        if (r < 8f || r > 10f) continue;
                        float ang = Mathf.Atan2(z, x) * Mathf.Rad2Deg;
                        float a90 = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 90f) * 90f));
                        if (a90 < 15f) continue; // doorways on the axes
                        f.SetSolid(i, j, true);
                    }
                    break;
                case ArenaKind.Chambers:
                    for (int j = 0; j < f.Cells; j++)
                    for (int i = 0; i < f.Cells; i++)
                    {
                        float x = f.CellCenterX(i), z = f.CellCenterZ(j);
                        bool wallX = Mathf.Abs(x) < 0.8f && Mathf.Abs(z) < 23f && Mathf.Abs(z) > 3.5f && Mathf.Abs(Mathf.Abs(z) - 13f) > 3.5f;
                        bool wallZ = Mathf.Abs(z) < 0.8f && Mathf.Abs(x) < 23f && Mathf.Abs(x) > 3.5f && Mathf.Abs(Mathf.Abs(x) - 13f) > 3.5f;
                        if (wallX || wallZ) f.SetSolid(i, j, true);
                    }
                    break;
                case ArenaKind.Cathedral:
                    foreach (var sx in new[] { -16f, -8f, 8f, 16f }) foreach (var sz in new[] { -16f, -8f, 8f, 16f }) Block(sx, sz, 1f, 1f);
                    break;
            }
            // absorbing sponge band on the rim for the early arenas (Echo Chamber reduces it)
            if (d.Sponge && !d.ReflectiveRim) ApplySponge(1f);
            RebuildVisual();
        }

        public void ApplySponge(float strengthMul)
        {
            for (int j = 0; j < f.Cells; j++)
            for (int i = 0; i < f.Cells; i++)
            {
                int edge = Mathf.Min(Mathf.Min(i, j), Mathf.Min(f.Cells - 1 - i, f.Cells - 1 - j));
                if (edge < 6) f.SetBaseDamping(i, j, 1f + 7f * strengthMul * (1f - edge / 6f));
            }
        }

        public void AddPillar(float x, float z, float half)
        {
            Block(x, z, half, half);
            RebuildVisual();
        }

        public void RebuildVisual()
        {
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var idx = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                int s = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (int k = 0; k < 4; k++) norms.Add(n);
                idx.Add(s); idx.Add(s + 1); idx.Add(s + 2); idx.Add(s); idx.Add(s + 2); idx.Add(s + 3);
            }
            float cs = f.CellSize, h = WallHeight;
            for (int j = 0; j < f.Cells; j++)
            for (int i = 0; i < f.Cells; i++)
            {
                if (!f.IsSolidCell(i, j)) continue;
                float x0 = f.CellCenterX(i) - cs / 2, x1 = x0 + cs, z0 = f.CellCenterZ(j) - cs / 2, z1 = z0 + cs;
                Quad(new Vector3(x0, h, z0), new Vector3(x0, h, z1), new Vector3(x1, h, z1), new Vector3(x1, h, z0), Vector3.up);
                if (!f.IsSolidCell(i + 1, j)) Quad(new Vector3(x1, 0, z0), new Vector3(x1, h, z0), new Vector3(x1, h, z1), new Vector3(x1, 0, z1), Vector3.right);
                if (!f.IsSolidCell(i - 1, j)) Quad(new Vector3(x0, 0, z1), new Vector3(x0, h, z1), new Vector3(x0, h, z0), new Vector3(x0, 0, z0), Vector3.left);
                if (!f.IsSolidCell(i, j + 1)) Quad(new Vector3(x1, 0, z1), new Vector3(x1, h, z1), new Vector3(x0, h, z1), new Vector3(x0, 0, z1), Vector3.forward);
                if (!f.IsSolidCell(i, j - 1)) Quad(new Vector3(x0, 0, z0), new Vector3(x0, h, z0), new Vector3(x1, h, z0), new Vector3(x1, 0, z0), Vector3.back);
            }
            var m = solidMf.sharedMesh;
            if (m == null) { m = new Mesh { name = "Solids", indexFormat = IndexFormat.UInt32 }; solidMf.sharedMesh = m; }
            m.Clear();
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(idx, 0);
            m.RecalculateBounds();
        }

        public void Dispose() { if (solidMf != null && solidMf.sharedMesh != null) Object.Destroy(solidMf.sharedMesh); if (root != null) Object.Destroy(root.gameObject); }
    }
}
