using System.IO;
using StandingWave.Core;
using StandingWave.Gameplay;
using StandingWave.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace StandingWave.EditorTools
{
    /// <summary>Repeatable project setup: player settings and the four scenes. Run: -executeMethod StandingWave.EditorTools.ProjectSetup.Run</summary>
    public static class ProjectSetup
    {
        const string ScenesDir = "Assets/_Game/Scenes";

        [MenuItem("Tools/StandingWave/Run Project Setup")]
        public static void Run()
        {
            ConfigurePlayer();
            Directory.CreateDirectory(ScenesDir);
            var boot = BuildScene(SceneNames.Boot, root =>
            {
                var go = new GameObject("GameBoot");
                go.AddComponent<GameBoot>();
            });
            var menu = BuildScene(SceneNames.Menu, root => root.AddComponent<MenuStub>());
            var game = BuildScene(SceneNames.Game, null);
            var lab = BuildScene(SceneNames.WaveLab, BuildWaveLab);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(boot, true),
                new EditorBuildSettingsScene(menu, true),
                new EditorBuildSettingsScene(game, true),
                new EditorBuildSettingsScene(lab, true),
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
        }

        static Material EnsureWaveMaterial()
        {
            const string path = "Assets/_Game/Materials/WaveSurface.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            Directory.CreateDirectory("Assets/_Game/Materials");
            var shader = Shader.Find("StandingWave/WaveSurface");
            if (shader == null)
            {
                Debug.LogWarning("WaveSurface shader missing; falling back to URP/Lit emissive.");
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }
            mat = new Material(shader) { name = "WaveSurface" };
            AssetDatabase.CreateAsset(mat, path);
            return mat;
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
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var surface = new GameObject("WaveSurface");
            surface.AddComponent<MeshFilter>();
            surface.AddComponent<MeshRenderer>().sharedMaterial = EnsureWaveMaterial();
            var view = surface.AddComponent<WaveSurfaceView>();
            var lab = new GameObject("WaveLab").AddComponent<WaveLabController>();
            var so = new SerializedObject(lab);
            so.FindProperty("config").objectReferenceValue = EnsureWaveConfig();
            so.FindProperty("view").objectReferenceValue = view;
            so.FindProperty("cam").objectReferenceValue = camGo.GetComponent<Camera>();
            so.ApplyModifiedPropertiesWithoutUndo();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color32(0x0B, 0x0F, 0x2A, 0xFF);
            RenderSettings.fogDensity = 0.012f;
        }

        static string BuildScene(string name, System.Action<GameObject> populate)
        {
            string path = $"{ScenesDir}/{name}.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera") { tag = "MainCamera" };
            var c = cam.AddComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color32(0x0B, 0x0F, 0x2A, 0xFF);
            cam.AddComponent<AudioListener>();
            populate?.Invoke(cam);
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }
    }
}
