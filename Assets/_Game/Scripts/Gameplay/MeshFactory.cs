using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StandingWave.Gameplay
{
    /// <summary>Procedural low-poly meshes (flat shaded) and shared material instances.</summary>
    public static class MeshFactory
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        static Mesh Primitive(string key, PrimitiveType type)
        {
            if (cache.TryGetValue(key, out var m)) return m;
            var go = GameObject.CreatePrimitive(type);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(go);
            return cache[key] = m;
        }

        static Mesh FromTris(string name, List<Vector3> v)
        {
            var verts = new List<Vector3>(v.Count);
            var norms = new List<Vector3>(v.Count);
            var idx = new List<int>(v.Count);
            for (int i = 0; i + 2 < v.Count; i += 3)
            {
                var n = Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]).normalized;
                for (int k = 0; k < 3; k++) { verts.Add(v[i + k]); norms.Add(n); idx.Add(verts.Count - 1); }
            }
            var m = new Mesh { name = name };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(idx, 0);
            m.RecalculateBounds();
            return m;
        }

        public static Mesh Octahedron()
        {
            if (cache.TryGetValue("oct", out var m)) return m;
            Vector3 t = new Vector3(0, 1, 0), b = new Vector3(0, -1, 0);
            Vector3 a = new Vector3(0.7f, 0, 0), c = new Vector3(0, 0, 0.7f), d = new Vector3(-0.7f, 0, 0), e = new Vector3(0, 0, -0.7f);
            var v = new List<Vector3> { t, a, c, t, c, d, t, d, e, t, e, a, b, c, a, b, d, c, b, e, d, b, a, e };
            return cache["oct"] = FromTris("Octahedron", v);
        }

        public static Mesh Spike()
        {
            if (cache.TryGetValue("spike", out var m)) return m;
            float r = 0.5f; Vector3 top = new Vector3(0, 1f, 0);
            Vector3 p0 = new Vector3(r, 0, 0), p1 = new Vector3(0, 0, r), p2 = new Vector3(-r, 0, 0), p3 = new Vector3(0, 0, -r);
            var v = new List<Vector3> { top, p1, p0, top, p2, p1, top, p3, p2, top, p0, p3, p0, p1, p2, p0, p2, p3 };
            return cache["spike"] = FromTris("Spike", v);
        }

        public static Mesh Cube()
        {
            return Primitive("cube", PrimitiveType.Cube);
        }

        public static Mesh Sphere() => Primitive("sphere", PrimitiveType.Sphere);
        public static Mesh Capsule() => Primitive("capsule", PrimitiveType.Capsule);
        public static Mesh Cylinder() => Primitive("cylinder", PrimitiveType.Cylinder);

        public static Mesh Torus(float major = 0.5f, float minor = 0.06f, int seg = 28, int side = 6)
        {
            string key = "torus" + major + minor;
            if (cache.TryGetValue(key, out var m)) return m;
            var v = new List<Vector3>();
            Vector3 P(int i, int j)
            {
                float u = i * Mathf.PI * 2f / seg, w = j * Mathf.PI * 2f / side;
                float r = major + minor * Mathf.Cos(w);
                return new Vector3(r * Mathf.Cos(u), minor * Mathf.Sin(w), r * Mathf.Sin(u));
            }
            for (int i = 0; i < seg; i++)
            for (int j = 0; j < side; j++)
            {
                var a = P(i, j); var b = P(i + 1, j); var c = P(i + 1, j + 1); var d = P(i, j + 1);
                v.Add(a); v.Add(b); v.Add(c); v.Add(a); v.Add(c); v.Add(d);
            }
            return cache[key] = FromTris("Torus", v);
        }
    }

    public static class MaterialLib
    {
        static Material glowTemplate, additive, wave, sky;
        static readonly Dictionary<int, Material> glowCache = new Dictionary<int, Material>();
        static readonly Dictionary<int, Material> litCache = new Dictionary<int, Material>();

        static Material Load(string name, string shader)
        {
            var m = Resources.Load<Material>(name);
            if (m != null) return m;
            var sh = Shader.Find(shader);
            return sh != null ? new Material(sh) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        }

        public static Material Glow(Color c, float emission = 1f, Color? rim = null)
        {
            int key = c.GetHashCode() * 31 + emission.GetHashCode() * 7 + (rim ?? c).GetHashCode();
            if (glowCache.TryGetValue(key, out var m) && m != null) return m;
            glowTemplate ??= Load("Glow", "StandingWave/Glow");
            m = new Material(glowTemplate) { name = "Glow_" + glowCache.Count };
            m.SetColor("_Color", c);
            m.SetColor("_RimColor", rim ?? Color.Lerp(c, Color.white, 0.5f));
            m.SetFloat("_Emission", emission);
            glowCache[key] = m;
            return m;
        }

        public static Material Lit(Color color, float metallic = 0f, float smoothness = 0.45f, Color? emission = null)
        {
            int key = color.GetHashCode() * 31 + metallic.GetHashCode() * 7 + smoothness.GetHashCode() + (emission ?? Color.clear).GetHashCode() * 13;
            if (litCache.TryGetValue(key, out var m) && m != null) return m;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) throw new System.InvalidOperationException("No supported lit shader is available.");
            m = new Material(shader) { name = "Surface_" + litCache.Count };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            else m.color = color;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission.Value);
            }
            litCache[key] = m;
            return m;
        }

        public static Material Additive() => additive != null ? additive : additive = Load("Additive", "StandingWave/Additive");
        public static Material WaveSurface() => wave != null ? wave : wave = new Material(Load("WaveSurface", "StandingWave/WaveSurface"));
        public static Material Sky()
        {
            if (sky != null) return sky;
            var source = Resources.Load<Material>("Sky");
            return sky = source != null ? new Material(source) { name = source.name + " (Runtime)" } : null;
        }
        public static void Reset() { glowCache.Clear(); litCache.Clear(); }
    }
}
