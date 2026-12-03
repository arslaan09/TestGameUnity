using System.Diagnostics;
using StandingWave.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StandingWave.Gameplay
{
    /// <summary>Debug harness: click to fire emitters, sliders for c / damping / resolution, CPU readout. Uses IMGUI (debug only).</summary>
    public sealed class WaveLabController : MonoBehaviour
    {
        enum Tool { Gaussian, Ring, Directional, Mute, Driver, Wall }

        [SerializeField] WaveConfig config;
        [SerializeField] WaveSurfaceView view;
        [SerializeField] Camera cam;

        WaveField field;
        Tool tool = Tool.Ring;
        float c, damping;
        int cellsChoice = 96;
        float cpuMs;
        readonly Stopwatch sw = new Stopwatch();
        static readonly int[] Tiers = { 64, 96, 128 };

        void Start()
        {
            var p = config != null ? config.ToParams() : WaveParams.Default;
            c = p.WaveSpeed; damping = p.Damping; cellsChoice = p.Cells;
            Rebuild(p);
        }

        void Rebuild(WaveParams p)
        {
            p.Cells = cellsChoice; p.WaveSpeed = c; p.Damping = damping;
            field = new WaveField(p);
            view.Bind(field);
        }

        void Update()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) tool = Tool.Gaussian;
                if (kb.digit2Key.wasPressedThisFrame) tool = Tool.Ring;
                if (kb.digit3Key.wasPressedThisFrame) tool = Tool.Directional;
                if (kb.digit4Key.wasPressedThisFrame) tool = Tool.Mute;
                if (kb.digit5Key.wasPressedThisFrame) tool = Tool.Driver;
                if (kb.digit6Key.wasPressedThisFrame) tool = Tool.Wall;
                if (kb.rKey.wasPressedThisFrame) field.Clear();
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !OverUi(mouse.position.ReadValue()) && TryGround(mouse.position.ReadValue(), out var pt))
                Fire(pt);

            sw.Restart();
            field.Advance(Time.deltaTime);
            view.Refresh();
            sw.Stop();
            cpuMs = Mathf.Lerp(cpuMs, (float)sw.Elapsed.TotalMilliseconds, 0.05f);
        }

        void Fire(Vector3 pt)
        {
            Vector3 dir = new Vector3(-pt.x, 0, -pt.z);
            if (dir.sqrMagnitude < 1e-3f) dir = Vector3.forward;
            switch (tool)
            {
                case Tool.Gaussian: field.AddGaussian(pt.x, pt.z, 1.2f, 1.5f); break;
                case Tool.Ring: field.AddRing(pt.x, pt.z, 2f, 0.7f, 1.2f); break;
                case Tool.Directional: field.AddDirectional(pt.x, pt.z, dir.x, dir.z, 6f, 5f, 1.0f); break;
                case Tool.Mute: field.AddMute(pt.x, pt.z, 5f, 40f, 4f); break;
                case Tool.Driver: field.AddDriver(pt.x, pt.z, 1.6f, 1f, 6f); break;
                case Tool.Wall: PlaceWall(pt); break;
            }
        }

        void PlaceWall(Vector3 pt)
        {
            int ci = Mathf.RoundToInt((pt.x + field.Half) / field.CellSize - 0.5f);
            int cj = Mathf.RoundToInt((pt.z + field.Half) / field.CellSize - 0.5f);
            for (int j = -3; j <= 3; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int x = ci + i, z = cj + j;
                    if (x >= 0 && z >= 0 && x < field.Cells && z < field.Cells) field.SetSolid(x, z, true);
                }
        }

        bool TryGround(Vector2 screen, out Vector3 point)
        {
            var ray = cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (plane.Raycast(ray, out float t)) { point = ray.GetPoint(t); return true; }
            point = default; return false;
        }

        static bool OverUi(Vector2 s) => s.x < 280f && Screen.height - s.y < 330f;

        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(8, 8, 270, 320), GUI.skin.box);
            GUILayout.Label("WaveLab  [1]gauss [2]ring [3]directional [4]mute [5]driver [6]wall  [R]eset");
            GUILayout.Label($"Tool: {tool}   cells {field.Cells}   steps/frame<= {WaveField.MaxStepsPerFrame}");
            GUILayout.Label($"c = {c:F1} m/s   (Courant {c * WaveField.FixedDt / field.CellSize:F2})");
            float nc = GUILayout.HorizontalSlider(c, 2f, 18f);
            GUILayout.Label($"damping = {damping:F2} /s");
            float nd = GUILayout.HorizontalSlider(damping, 0f, 2f);
            GUILayout.Label("Resolution");
            GUILayout.BeginHorizontal();
            foreach (int t in Tiers)
                if (GUILayout.Button(t.ToString()) && t != cellsChoice) { cellsChoice = t; Rebuild(WaveParams.Default); }
            GUILayout.EndHorizontal();
            GUILayout.Label($"sim+mesh CPU: {cpuMs:F2} ms  (budget 1.0 @96)");
            GUILayout.Label($"Energy: {field.TotalEnergy():F1}");
            GUILayout.EndArea();

            if (!Mathf.Approximately(nc, c) || !Mathf.Approximately(nd, damping))
            {
                float cl = Mathf.Min(nc, 0.49f * field.CellSize / WaveField.FixedDt);
                c = cl; damping = nd;
                field.SetParams(c, damping);
            }
        }
    }
}
