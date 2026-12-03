using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace StandingWave.UI
{
    /// <summary>Procedurally generated UI sprites (rounded 9-slice panels, outlines, glows, crystals, rings): no external art.</summary>
    public static class UISkin
    {
        static Sprite panel, outline, glow, diamond, ring, circle, vignette;

        static Sprite Make(int size, System.Func<float, float, Color> px, Vector4 border = default, float ppu = 100f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var data = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    data[y * size + x] = px((x + 0.5f) / size, (y + 0.5f) / size);
            tex.SetPixels32(data); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
        }

        // signed distance to a rounded box centred in the unit square
        static float RoundBox(float u, float v, float radius, int size)
        {
            float px = (u - 0.5f) * size, py = (v - 0.5f) * size, half = size * 0.5f - 1f;
            float qx = Mathf.Abs(px) - (half - radius), qy = Mathf.Abs(py) - (half - radius);
            return Mathf.Sqrt(Mathf.Max(qx, 0) * Mathf.Max(qx, 0) + Mathf.Max(qy, 0) * Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
        }

        public static Sprite Panel => panel != null ? panel : panel = Make(64, (u, v) =>
        {
            float d = RoundBox(u, v, 18f, 64); float a = Mathf.Clamp01(0.5f - d);
            float g = Mathf.Lerp(0.62f, 1f, v);                       // brighter at the top
            return new Color(g, g, g, a);
        }, new Vector4(22, 22, 22, 22));

        public static Sprite Outline => outline != null ? outline : outline = Make(64, (u, v) =>
        {
            float d = RoundBox(u, v, 18f, 64); float a = Mathf.Clamp01(0.5f - Mathf.Abs(d + 1.2f) + 0.6f) * Mathf.Clamp01(0.5f - d + 1f);
            return new Color(1, 1, 1, Mathf.Clamp01(a));
        }, new Vector4(22, 22, 22, 22));

        public static Sprite Glow => glow != null ? glow : glow = Make(64, (u, v) =>
        {
            float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
            float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
            return new Color(1, 1, 1, a);
        });

        public static Sprite Circle => circle != null ? circle : circle = Make(64, (u, v) =>
        {
            float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 64f;
            return new Color(1, 1, 1, Mathf.Clamp01(31f - d));
        });

        public static Sprite Diamond => diamond != null ? diamond : diamond = Make(64, (u, v) =>
        {
            float dx = Mathf.Abs(u - 0.5f) * 2f, dy = Mathf.Abs(v - 0.5f) * 2f;
            float d = (dx + dy - 0.94f) * 32f;
            float a = Mathf.Clamp01(0.5f - d);
            float facet = (u > 0.5f ? 1f : 0.82f) * (v > 0.5f ? 1f : 0.78f);   // two-tone bevel
            float rim = Mathf.Clamp01(1f - Mathf.Abs(d + 3f) * 0.4f) * 0.35f;
            float c = Mathf.Clamp01(facet + rim);
            return new Color(c, c, c, a);
        });

        public static Sprite Ring => ring != null ? ring : ring = Make(128, (u, v) =>
        {
            float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 128f;
            float a = Mathf.Clamp01(0.5f - Mathf.Abs(d - 56f) + 5f);
            return new Color(1, 1, 1, a);
        });

        public static Sprite Vignette => vignette != null ? vignette : vignette = Make(128, (u, v) =>
        {
            float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
            return new Color(0, 0, 0, Mathf.Pow(Mathf.Clamp01((d - 0.55f) / 0.7f), 1.6f));
        });

        // ---------- component helpers ----------

        public static Image Sliced(Transform parent, string name, Sprite s, Color c, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var img = UIKit.Block(parent, name, c, aMin, aMax, oMin, oMax);
            img.sprite = s; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f;
            return img;
        }

        public static Image Picture(Transform parent, string name, Sprite s, Color c, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var img = UIKit.Block(parent, name, c, aMin, aMax, oMin, oMax);
            img.sprite = s; img.preserveAspect = true;
            return img;
        }

        /// <summary>Glass panel: gradient fill, neon outline and a soft outer glow.</summary>
        public static Image GlassPanel(Transform parent, Color fill, Color neon, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var glowImg = Sliced(parent, "Glow", Panel, new Color(neon.r, neon.g, neon.b, 0.16f), aMin, aMax, oMin - new Vector2(10, 10), oMax + new Vector2(10, 10));
            glowImg.transform.SetAsFirstSibling();
            var bg = Sliced(parent, "Fill", Panel, fill, aMin, aMax, oMin, oMax);
            Sliced(bg.transform, "Edge", Outline, new Color(neon.r, neon.g, neon.b, 0.75f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return bg;
        }
    }

    /// <summary>Animated sine ribbon drawn as UI geometry: the game's motif.</summary>
    public sealed class WaveLineGraphic : MaskableGraphic
    {
        public float Amplitude = 14f, Frequency = 3.2f, Speed = 1.6f, Thickness = 3.5f;
        public Color Left = new Color(0.36f, 1f, 0.94f, 1f), Right = new Color(1f, 0.31f, 0.85f, 1f);
        const int Segs = 120;

        void Update() { SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect; float t = Time.unscaledTime * Speed;
            UIVertex v = UIVertex.simpleVert;
            for (int i = 0; i <= Segs; i++)
            {
                float k = i / (float)Segs;
                float env = Mathf.Sin(k * Mathf.PI);
                float y = r.center.y + Amplitude * env * (Mathf.Sin(k * Frequency * Mathf.PI * 2f - t * 2.2f) * 0.7f + Mathf.Sin(k * Frequency * 1.9f * Mathf.PI * 2f + t * 1.3f) * 0.3f);
                float x = r.xMin + r.width * k;
                Color c = Color.Lerp(Left, Right, k) * color; c.a *= Mathf.Pow(env, 0.6f);
                float th = Thickness * (0.4f + 0.6f * env);
                v.color = c; v.position = new Vector3(x, y - th, 0); vh.AddVert(v);
                v.position = new Vector3(x, y + th, 0); vh.AddVert(v);
                if (i > 0) { int b = i * 2; vh.AddTriangle(b - 2, b - 1, b); vh.AddTriangle(b - 1, b + 1, b); }
            }
        }
    }

    /// <summary>Hover / selection feedback: scale + outline brighten, works for mouse and gamepad focus.</summary>
    public sealed class UiHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public Image Edge; public float Grow = 1.045f;
        bool on; float k;
        public void OnPointerEnter(PointerEventData e) { on = true; }
        public void OnPointerExit(PointerEventData e) { on = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject; }
        public void OnSelect(BaseEventData e) { on = true; }
        public void OnDeselect(BaseEventData e) { on = false; }
        void OnEnable() { k = 0; transform.localScale = Vector3.one; }
        void Update()
        {
            k = Mathf.MoveTowards(k, on ? 1f : 0f, Time.unscaledDeltaTime * 9f);
            transform.localScale = Vector3.one * Mathf.Lerp(1f, Grow, k);
            if (Edge != null) { var c = Edge.color; c.a = Mathf.Lerp(0.45f, 1f, k); Edge.color = c; }
        }
    }

    /// <summary>Slow breathing pulse for glows and key prompts.</summary>
    public sealed class UiPulse : MonoBehaviour
    {
        public float Speed = 2f, Min = 0.6f, Max = 1f; Graphic g; Color baseColor;
        void Awake() { g = GetComponent<Graphic>(); if (g != null) baseColor = g.color; }
        void Update() { if (g == null) return; var c = baseColor; c.a = baseColor.a * Mathf.Lerp(Min, Max, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Speed)); g.color = c; }
    }

    /// <summary>Full-screen fade used on scene entry.</summary>
    public sealed class UiFade : MonoBehaviour
    {
        Image img; float a = 1f;
        public static void Create(Transform canvas)
        {
            var i = UIKit.Block(canvas, "Fade", Color.black, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            i.transform.SetAsLastSibling(); i.gameObject.AddComponent<UiFade>().img = i;
        }
        void Update() { a = Mathf.MoveTowards(a, 0f, Time.unscaledDeltaTime * 1.8f); img.color = new Color(0.02f, 0.03f, 0.08f, a); if (a <= 0f) Destroy(gameObject); }
    }
}
