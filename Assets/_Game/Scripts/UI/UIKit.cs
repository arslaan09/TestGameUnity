using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StandingWave.UI
{
    /// <summary>Tiny code-built uGUI helpers (built-in font only, no external assets).</summary>
    public static class UIKit
    {
        public static readonly Color Ink = new Color32(0xEA, 0xF0, 0xFF, 255);
        public static readonly Color Panel = new Color32(0x0B, 0x0F, 0x2A, 230);
        public static readonly Color Button = new Color32(0x1B, 0x2A, 0x6B, 235);
        public static readonly Color Accent = new Color32(0x5C, 0xFF, 0xF0, 255);
        static Font font;
        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static Canvas MakeCanvas(string name, int order, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var sc = go.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            var m = go.AddComponent<InputSystemUIInputModule>();
            m.AssignDefaultActions();
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = oMin; r.offsetMax = oMax;
            return r;
        }

        public static Image Block(Transform parent, string name, Color c, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var r = Rect(parent, name, aMin, aMax, oMin, oMax);
            var img = r.gameObject.AddComponent<Image>(); img.color = c; img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color c, TextAnchor anchor, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var r = Rect(parent, "Text", aMin, aMax, oMin, oMax);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Font; t.text = text; t.fontSize = size; t.color = c; t.alignment = anchor; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (size >= 22) t.fontStyle = FontStyle.Bold;
            var sh = r.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.55f); sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        public static RectTransform Column(Transform parent, string name, Vector2 anchor, Vector2 size, float spacing = 12f, Color? bg = null)
        {
            var r = Rect(parent, name, anchor, anchor, -size / 2f, size / 2f);
            if (bg.HasValue)
            {
                UISkin.GlassPanel(r, new Color(0.05f, 0.07f, 0.2f, 0.92f), Accent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                foreach (Transform ch in r) { var rt = (RectTransform)ch; }   // decorations are siblings; layout ignores them below
                foreach (var img in r.GetComponentsInChildren<Image>(true)) { var le = img.gameObject.AddComponent<LayoutElement>(); le.ignoreLayout = true; }
            }
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing; v.padding = new RectOffset(24, 24, 20, 20); v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return r;
        }

        static void SetH(GameObject go, float h) { var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>(); le.preferredHeight = h; le.minHeight = h; }

        public static Text Line(Transform parent, string text, int size = 28, Color? c = null, TextAnchor a = TextAnchor.MiddleCenter, float h = 0)
        {
            var t = Label(parent, text, size, c ?? Ink, a, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            SetH(t.gameObject, h > 0 ? h : size * 1.5f);
            return t;
        }

        public static Button Btn(Transform parent, string text, Action onClick, float h = 56f, int size = 28)
        {
            var r = Rect(parent, "Btn_" + text, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = r.gameObject.AddComponent<Image>(); img.sprite = UISkin.Panel; img.type = Image.Type.Sliced; img.color = new Color(0.13f, 0.2f, 0.52f, 0.96f);
            var edge = UISkin.Sliced(r, "Edge", UISkin.Outline, new Color(Accent.r, Accent.g, Accent.b, 0.45f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.normalColor = Color.white; cb.highlightedColor = new Color(1.25f, 1.3f, 1.4f); cb.selectedColor = new Color(1.25f, 1.3f, 1.4f); cb.pressedColor = new Color(0.7f, 0.8f, 0.9f); cb.fadeDuration = 0.08f; b.colors = cb;
            var hv = r.gameObject.AddComponent<UiHover>(); hv.Edge = edge;
            var t = Label(r, text, size, Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-8, 0));
            t.name = "Label";
            b.onClick.AddListener(() => onClick());
            SetH(r.gameObject, h);
            return b;
        }

        public static void SetText(Button b, string s) { var t = b.transform.Find("Label")?.GetComponent<Text>(); if (t != null) t.text = s; }

        public static Slider Slide(Transform parent, string label, float min, float max, float value, Action<float> onChange, string fmt = "0.00")
        {
            var row = Rect(parent, "Row_" + label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            SetH(row.gameObject, 40f);
            var lab = Label(row, label, 24, Ink, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero);
            var s = MakeSlider(row, new Vector2(0.47f, 0.2f), new Vector2(0.86f, 0.8f), min, max, value);
            var val = Label(row, value.ToString(fmt), 22, Accent, TextAnchor.MiddleRight, new Vector2(0.87f, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            s.onValueChanged.AddListener(v => { val.text = v.ToString(fmt); onChange(v); });
            return s;
        }

        static Slider MakeSlider(Transform parent, Vector2 aMin, Vector2 aMax, float min, float max, float value)
        {
            var root = Rect(parent, "Slider", aMin, aMax, Vector2.zero, Vector2.zero);
            var bg = root.gameObject.AddComponent<Image>(); bg.sprite = UISkin.Panel; bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 3f; bg.color = new Color(0.06f, 0.08f, 0.22f, 1f);
            var fillArea = Rect(root, "Fill Area", Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-14, -4));
            var fill = Rect(fillArea, "Fill", Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(10, 0));
            var fi = fill.gameObject.AddComponent<Image>(); fi.sprite = UISkin.Panel; fi.type = Image.Type.Sliced; fi.pixelsPerUnitMultiplier = 3f; fi.color = Accent;
            var handleArea = Rect(root, "Handle Slide Area", Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
            var handle = Rect(handleArea, "Handle", new Vector2(0, 0), new Vector2(0, 1), new Vector2(-10, -4), new Vector2(10, 4));
            var hi = handle.gameObject.AddComponent<Image>(); hi.sprite = UISkin.Circle; hi.color = Color.white;
            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = hi; s.minValue = min; s.maxValue = max; s.value = value;
            return s;
        }

        public static Toggle Check(Transform parent, string label, bool value, Action<bool> onChange)
        {
            var row = Rect(parent, "Row_" + label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            SetH(row.gameObject, 38f);
            var box = Rect(row, "Box", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -15), new Vector2(30, 15));
            var bi = box.gameObject.AddComponent<Image>(); bi.sprite = UISkin.Panel; bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = 3f; bi.color = new Color(0.06f, 0.08f, 0.22f, 1f);
            var mark = Rect(box, "Mark", Vector2.zero, Vector2.one, new Vector2(5, 5), new Vector2(-5, -5));
            var mi = mark.gameObject.AddComponent<Image>(); mi.sprite = UISkin.Diamond; mi.color = Accent;
            var t = row.gameObject.AddComponent<Toggle>(); t.targetGraphic = bi; t.graphic = mi; t.isOn = value;
            Label(row, label, 24, Ink, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(44, 0), Vector2.zero);
            t.onValueChanged.AddListener(v => onChange(v));
            return t;
        }

        public static InputField Input(Transform parent, string placeholder, float h = 50f)
        {
            var r = Rect(parent, "Input", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = r.gameObject.AddComponent<Image>(); img.sprite = UISkin.Panel; img.type = Image.Type.Sliced; img.color = new Color(0.06f, 0.08f, 0.22f, 1f);
            UISkin.Sliced(r, "Edge", UISkin.Outline, new Color(Accent.r, Accent.g, Accent.b, 0.35f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var text = Label(r, "", 26, Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0)); text.raycastTarget = true;
            var ph = Label(r, placeholder, 24, new Color(1, 1, 1, 0.4f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0));
            var f = r.gameObject.AddComponent<InputField>(); f.targetGraphic = img; f.textComponent = text; f.placeholder = ph;
            SetH(r.gameObject, h);
            return f;
        }

        public static void Select(GameObject go) { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(go); }
    }
}
