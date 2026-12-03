using System.Collections;
using StandingWave.Audio;
using StandingWave.Core;
using StandingWave.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace StandingWave.UI
{
    /// <summary>Boot scene: load the save, apply settings, synthesize audio (spread across frames), then open the Menu.</summary>
    public sealed class BootLoader : MonoBehaviour
    {
        IEnumerator Start()
        {
            var canvas = UIKit.MakeCanvas("Boot", 5, transform);
            var label = UIKit.Label(canvas.transform, "STANDING WAVE\n<size=26>tuning the instrument...</size>", 64, UIKit.Ink, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            label.supportRichText = true;
            AppServices.Load();
            SettingsApplier.Apply(AppServices.Save.settings);
            if (AudioService.Instance == null) AudioService.Create();
            AudioService.Instance.ApplySettings(AppServices.Save.settings);
            if (!AudioService.Instance.Ready) yield return AudioService.Instance.Build();
            SceneManager.LoadScene(SceneNames.Menu);
        }
    }

    /// <summary>Shared scene plumbing for post-processing and surface colours.</summary>
    public static class WorldSetup
    {
        public static VolumeProfile MakeProfile()
        {
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = p.Add<Bloom>(true); bloom.threshold.Override(1f); bloom.intensity.Override(0.8f); bloom.scatter.Override(0.65f);
            var tm = p.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
            var v = p.Add<Vignette>(true); v.intensity.Override(0.25f); v.smoothness.Override(0.4f);
            var ca = p.Add<ChromaticAberration>(true); ca.intensity.Override(0f);
            var ad = p.Add<ColorAdjustments>(true); ad.colorFilter.Override(Color.white); ad.saturation.Override(5f); ad.contrast.Override(8f);
            var go = new GameObject("PostFX"); var vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = p; vol.priority = 1;
            return p;
        }

        public static void SetupCamera(Camera cam, PaletteDef pal)
        {
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = pal.Background;
            cam.allowHDR = true; cam.nearClipPlane = 0.3f; cam.farClipPlane = 300f; cam.fieldOfView = AppServices.Save.settings.fov;
            var d = cam.GetUniversalAdditionalCameraData();
            d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var sky = MaterialLib.Sky();
            if (sky != null)
            {
                sky.SetColor("_SkyTint", Color.Lerp(pal.Background, new Color(0.5f, 0.35f, 0.9f), 0.5f));
                sky.SetColor("_GroundColor", pal.Background);
                RenderSettings.skybox = sky; cam.clearFlags = CameraClearFlags.Skybox;
            }
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = Color.Lerp(pal.Background, new Color(0.18f, 0.1f, 0.4f), 0.35f); RenderSettings.fogDensity = 0.011f;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.Lerp(pal.Background, Color.white, 0.25f);
        }

        public static void Lights()
        {
            var rim = new GameObject("RimLight").AddComponent<Light>();
            rim.type = LightType.Directional; rim.color = new Color(1f, 0.72f, 0.5f); rim.intensity = 1.0f; rim.transform.rotation = Quaternion.Euler(35, -140, 0);
            var fill = new GameObject("FillLight").AddComponent<Light>();
            fill.type = LightType.Directional; fill.color = new Color(0.4f, 0.5f, 1f); fill.intensity = 0.6f; fill.shadows = LightShadows.None; fill.transform.rotation = Quaternion.Euler(50, 30, 0);
        }

        public static WaveSurfaceView Surface(Transform parent, WaveField f, PaletteDef pal)
        {
            var go = new GameObject("WaveSurface"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>();
            var mat = MaterialLib.WaveSurface();
            mat.SetColor("_Trough", pal.Trough); mat.SetColor("_Mid", pal.Mid); mat.SetColor("_Crest", pal.Crest); mat.SetColor("_White", pal.White);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var v = go.AddComponent<WaveSurfaceView>(); v.Bind(f);
            return v;
        }
    }

    /// <summary>Game scene composition root: builds the arena, Tuner, systems and UI from code.</summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        IEnumerator Start()
        {
            if (AudioService.Instance == null || !AudioService.Instance.Ready)
            {   // launched straight into Game from the editor: do Boot's work here
                AppServices.Load();
                if (AudioService.Instance == null) AudioService.Create();
                yield return AudioService.Instance.Build();
            }
            var save = AppServices.Save; var set = save.settings;
            SettingsApplier.Apply(set);
            var audio = AudioService.Instance; audio.ApplySettings(set);

            var req = RunRequest.Pending;
            if (req.Seed == 0) req.Seed = SeedUtil.Parse(null);
            RunRequest.Pending = default;

            var S = new GameServices
            {
                Audio = audio, Settings = set, Seed = req.Seed, Daily = req.Daily, Heat = req.Heat,
                Palette = PaletteDef.All[Mathf.Clamp(save.palette, 0, PaletteDef.All.Length - 1)],
                Rng = new RunRandom(req.Seed),
            };
            var cam = Camera.main != null ? Camera.main : new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            WorldSetup.SetupCamera(cam, S.Palette);
            WorldSetup.Lights();
            var profile = WorldSetup.MakeProfile();

            var root = new GameObject("World").transform;
            var p = WaveParams.Default; p.Cells = SettingsApplier.WaveCells(set);
            S.Field = new WaveField(p);
            S.View = WorldSetup.Surface(root, S.Field, S.Palette);
            S.Arena = new ArenaBuilder(S.Field, root, Color.Lerp(S.Palette.Trough, Color.white, 0.12f));
            S.Flow = new FlowField(S.Field);

            var vfx = new GameObject("Vfx").AddComponent<Vfx>(); vfx.transform.SetParent(root, false); vfx.Init(); S.Vfx = vfx;
            var feel = new GameObject("Feel").AddComponent<Feel>(); feel.Init(set, profile); S.Feel = feel;
            S.Enemies = new EnemyManager(S, root); S.Shards = new ShardManager(S, root); S.Orbs = new OrbManager(S, root);
            var rig = cam.gameObject.GetComponent<CameraRig>() ?? cam.gameObject.AddComponent<CameraRig>(); S.Cam = rig;
            var tuner = new GameObject("Tuner").AddComponent<Tuner>(); S.Tuner = tuner; tuner.Init(S);
            rig.Init(S, cam);
            var ctl = new GameObject("GameController").AddComponent<GameController>(); ctl.Init(S);
            var ui = new GameObject("GameUi").AddComponent<GameUi>(); ui.Init(S, ctl);
            Cursor.visible = true;
            ctl.StartRun();
        }
    }
}
