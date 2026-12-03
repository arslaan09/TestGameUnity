using StandingWave.Core;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace StandingWave.Gameplay
{
    /// <summary>Renders a WaveField as one procedurally updated mesh ((cells+1)^2 vertices).</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class WaveSurfaceView : MonoBehaviour
    {
        [SerializeField] float heightNorm = 3.5f;   // metres mapped to the full colour ramp
        [SerializeField] float velocityNorm = 14f;
        [SerializeField] float energyNorm = 60f;
        [SerializeField] float displayScale = 1f;

        WaveField field;
        Mesh mesh;
        struct Vtx { public Vector3 pos; public Vector3 nrm; public Color32 col; }
        NativeArray<Vtx> buf;
        int vn;

        public void Bind(WaveField f)
        {
            field = f;
            vn = f.Cells + 1;
            int count = vn * vn;
            if (buf.IsCreated) buf.Dispose();
            buf = new NativeArray<Vtx>(count, Allocator.Persistent);
            for (int j = 0; j < vn; j++)
            for (int i = 0; i < vn; i++)
                buf[j * vn + i] = new Vtx { pos = new Vector3(-f.Half + i * f.CellSize, 0f, -f.Half + j * f.CellSize), nrm = Vector3.up, col = new Color32(128, 128, 0, 255) };

            var tris = new int[f.Cells * f.Cells * 6];
            int t = 0;
            for (int j = 0; j < f.Cells; j++)
            for (int i = 0; i < f.Cells; i++)
            {
                int a = j * vn + i, b = a + 1, c = a + vn, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }

            if (mesh != null) Destroy(mesh);
            mesh = new Mesh { name = "WaveSurface", indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(count,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4));
            mesh.SetIndexBufferParams(tris.Length, IndexFormat.UInt32);
            mesh.SetVertexBufferData(buf, 0, 0, count, 0, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetIndexBufferData(tris, 0, 0, tris.Length, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, tris.Length), MeshUpdateFlags.DontRecalculateBounds);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(f.ArenaSize, heightNorm * 4f, f.ArenaSize));
            GetComponent<MeshFilter>().sharedMesh = mesh;
            Refresh();
        }

        public void Refresh()
        {
            if (field == null) return;
            int n = field.Cells;
            float[] h = field.H, v = field.V;
            float invH = 127.5f / heightNorm, invV = 127.5f / velocityNorm, invE = 255f / energyNorm;
            float inv2 = 1f / (2f * field.CellSize);

            for (int j = 0; j < vn; j++)
            {
                int j0 = j > 0 ? j - 1 : 0, j1 = j < n ? j : n - 1;
                for (int i = 0; i < vn; i++)
                {
                    int i0 = i > 0 ? i - 1 : 0, i1 = i < n ? i : n - 1;
                    float hh = 0.25f * (h[j0 * n + i0] + h[j0 * n + i1] + h[j1 * n + i0] + h[j1 * n + i1]);
                    float vv = 0.25f * (v[j0 * n + i0] + v[j0 * n + i1] + v[j1 * n + i0] + v[j1 * n + i1]);
                    var e = buf[j * vn + i];
                    e.pos.y = hh * displayScale;
                    e.col = new Color32(
                        (byte)Mathf.Clamp(127.5f + hh * invH, 0f, 255f),
                        (byte)Mathf.Clamp(127.5f + vv * invV, 0f, 255f),
                        (byte)Mathf.Clamp(0.5f * vv * vv * invE, 0f, 255f), 255);
                    buf[j * vn + i] = e;
                }
            }
            // normals from central differences of vertex heights (second pass reads finished heights)
            for (int j = 0; j < vn; j++)
            {
                int jl = j > 0 ? j - 1 : j, jr = j < vn - 1 ? j + 1 : j;
                float sz = (j > 0 && j < vn - 1) ? inv2 : inv2 * 2f;
                for (int i = 0; i < vn; i++)
                {
                    int il = i > 0 ? i - 1 : i, ir = i < vn - 1 ? i + 1 : i;
                    float sx = (i > 0 && i < vn - 1) ? inv2 : inv2 * 2f;
                    float dx = (buf[j * vn + ir].pos.y - buf[j * vn + il].pos.y) * sx;
                    float dz = (buf[jr * vn + i].pos.y - buf[jl * vn + i].pos.y) * sz;
                    float il2 = 1f / Mathf.Sqrt(dx * dx + 1f + dz * dz);
                    var e = buf[j * vn + i];
                    e.nrm = new Vector3(-dx * il2, il2, -dz * il2);
                    buf[j * vn + i] = e;
                }
            }
            mesh.SetVertexBufferData(buf, 0, 0, buf.Length, 0, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers);
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (buf.IsCreated) buf.Dispose();
        }
    }
}
