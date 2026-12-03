using System.IO;
using StandingWave.Core;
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
            var lab = BuildScene(SceneNames.WaveLab, null);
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
