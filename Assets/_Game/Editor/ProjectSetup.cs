using System.IO;
using StandingWave.Core;
using StandingWave.Gameplay;
using StandingWave.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace StandingWave.EditorTools
{
    /// <summary>Repeatable project setup: player settings, runtime materials and the four scenes.
    /// Run: -executeMethod StandingWave.EditorTools.ProjectSetup.Run (or Tools/StandingWave/Run Project Setup).</summary>
    public static class ProjectSetup
    {
        const string ScenesDir = "Assets/_Game/Scenes";
        const string ResDir = "Assets/_Game/Resources";

        [MenuItem("Tools/StandingWave/Run Project Setup")]
        public static void Run()
        {
            ConfigurePlayer();
            EnsureMaterials();
            Directory.CreateDirectory(ScenesDir);
            var boot = BuildScene(SceneNames.Boot, cam => new GameObject("BootLoader").AddComponent<BootLoader>());
            var menu = BuildScene(SceneNames.Menu, cam => new GameObject("MenuBootstrap").AddComponent<MenuBootstrap>());
            var game = BuildScene(SceneNames.Game, cam => new GameObject("GameBootstrap").AddComponent<GameBootstrap>());
            var lab = BuildScene(SceneNames.WaveLab, BuildWaveLab);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(boot, true), new EditorBuildSettingsScene(menu, true),
                new EditorBuildSettingsScene(game, true), new EditorBuildSettingsScene(lab, true),
            };
            AssetDatabase.SaveAssets();
            Debug.Log("StandingWave: project setup complete.");
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Standing Wave Studio";
            PlayerSettings.productName = "Standing Wave";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.runInBackground = true;
        }

        static Material Mat(string name, string shader)
        {
            string path = $"{ResDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogWarning("Shader not found: " + shader); return existing; }
            if (existing != null) { existing.shader = sh; return existing; }
            var m = new Material(sh) { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void EnsureMaterials()
        {
            Directory.CreateDirectory(ResDir);
            Mat("Glow", "StandingWave/Glow");
            Mat("Additive", "StandingWave/Additive");
            Mat("WaveSurface", "StandingWave/WaveSurface");
            var sky = Mat("Sky", "Skybox/Procedural");
            if (sky != null)
            {
                sky.SetFloat("_SunSize", 0f); sky.SetFloat("_SunSizeConvergence", 1f);
                sky.SetFloat("_AtmosphereThickness", 0.55f); sky.SetFloat("_Exposure", 0.9f);
                sky.SetColor("_SkyTint", new Color(0.35f, 0.25f, 0.65f)); sky.SetColor("_GroundColor", new Color32(0x0B, 0x0F, 0x2A, 255));
            }
            AssetDatabase.DeleteAsset("Assets/_Game/Materials/WaveSurface.mat");
            AssetDatabase.SaveAssets();
        }

        static WaveConfig EnsureWaveConfig()
        {
            const string path = "Assets/_Game/Settings/WaveConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<WaveConfig>(path);
            if (cfg != null) return cfg;
            Directory.CreateDirectory("Assets/_Game/Settings");
            cfg = ScriptableObject.CreateInstance<WaveConfig>();
            AssetDatabase.CreateAsset(cfg, path);
            return cfg;
        }

        static void BuildWaveLab(GameObject camGo)
        {
            camGo.transform.SetPositionAndRotation(new Vector3(0f, 30f, -26f), Quaternion.Euler(52f, 0f, 0f));
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var surface = new GameObject("WaveSurface");
            surface.AddComponent<MeshFilter>();
            surface.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{ResDir}/WaveSurface.mat");
            var view = surface.AddComponent<WaveSurfaceView>();
            var lab = new GameObject("WaveLab").AddComponent<WaveLabController>();
            var so = new SerializedObject(lab);
            so.FindProperty("config").objectReferenceValue = EnsureWaveConfig();
            so.FindProperty("view").objectReferenceValue = view;
            so.FindProperty("cam").objectReferenceValue = camGo.GetComponent<Camera>();
            so.ApplyModifiedPropertiesWithoutUndo();
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color32(0x0B, 0x0F, 0x2A, 0xFF); RenderSettings.fogDensity = 0.012f;
        }

        static string BuildScene(string name, System.Action<GameObject> populate)
        {
            string path = $"{ScenesDir}/{name}.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            var c = cam.AddComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color32(0x0B, 0x0F, 0x2A, 0xFF);
            cam.AddComponent<AudioListener>();
            populate?.Invoke(cam);
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }
    }
}
