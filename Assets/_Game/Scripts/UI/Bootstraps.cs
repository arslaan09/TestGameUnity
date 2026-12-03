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
            UIKit.ApplyPalette(PaletteDef.All[Mathf.Clamp(AppServices.Save.palette, 0, PaletteDef.All.Length - 1)]);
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
            var bloom = p.Add<Bloom>(true); bloom.threshold.Override(1.1f); bloom.intensity.Override(0.35f); bloom.scatter.Override(0.55f);
            var tm = p.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var v = p.Add<Vignette>(true); v.intensity.Override(0.22f); v.smoothness.Override(0.42f);
            var ca = p.Add<ChromaticAberration>(true); ca.intensity.Override(0f);
            var ad = p.Add<ColorAdjustments>(true); ad.colorFilter.Override(new Color(1f, 0.99f, 0.96f)); ad.saturation.Override(-5f); ad.contrast.Override(10f);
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
                sky.SetColor("_SkyTint", Color.Lerp(pal.Background, pal.Mid, 0.35f));
                sky.SetColor("_GroundColor", pal.Background);
                sky.SetFloat("_AtmosphereThickness", 0.7f);
                sky.SetFloat("_Exposure", 0.72f);
                RenderSettings.skybox = sky; cam.clearFlags = CameraClearFlags.Skybox;
            }
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = Color.Lerp(pal.Background, pal.Mid, 0.18f); RenderSettings.fogDensity = 0.0065f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(pal.Background, pal.Mid, 0.24f);
            RenderSettings.ambientEquatorColor = Color.Lerp(pal.Trough, pal.Mid, 0.3f);
            RenderSettings.ambientGroundColor = Color.Lerp(pal.Background, pal.Trough, 0.45f);
            RenderSettings.ambientIntensity = 1.2f;
        }

        public static void Lights(PaletteDef pal)
        {
            var key = new GameObject("WarmKeyLight").AddComponent<Light>();
            key.type = LightType.Directional; key.color = Color.Lerp(pal.White, pal.Crest, 0.16f); key.intensity = 1.35f;
            key.shadows = LightShadows.Soft; key.shadowStrength = 0.6f; key.shadowBias = 0.045f;
            key.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            var fill = new GameObject("CoolFillLight").AddComponent<Light>();
            fill.type = LightType.Directional; fill.color = Color.Lerp(pal.Tuner, pal.White, 0.5f); fill.intensity = 0.55f;
            fill.shadows = LightShadows.None; fill.transform.rotation = Quaternion.Euler(28f, 145f, 0f);

            var overhead = new GameObject("OverheadPractical").AddComponent<Light>();
            overhead.type = LightType.Point; overhead.color = Color.Lerp(pal.White, pal.Tuner, 0.28f);
            overhead.intensity = 4.5f; overhead.range = 22f; overhead.shadows = LightShadows.None;
            overhead.transform.position = new Vector3(0f, 8f, 0f);

            for (int i = 0; i < 4; i++)
            {
                var lamp = new GameObject("AmberPractical_" + i).AddComponent<Light>();
                lamp.type = LightType.Point; lamp.color = pal.Crest; lamp.intensity = 2.4f; lamp.range = 20f;
                lamp.shadows = LightShadows.None;
                lamp.transform.position = new Vector3(i % 2 == 0 ? -18f : 18f, 8f, i < 2 ? -17f : 17f);
            }
        }

        public static void BuildEnvironment(Transform parent, PaletteDef pal)
        {
            var room = new GameObject("ContainmentFacility").transform;
            room.SetParent(parent, false);
            var deck = MaterialLib.Lit(Color.Lerp(pal.Background, pal.Trough, 0.45f), 0.45f, 0.28f);
            var armor = MaterialLib.Lit(pal.Mid, 0.68f, 0.38f);
            var panel = MaterialLib.Lit(Color.Lerp(pal.Trough, pal.Background, 0.35f), 0.42f, 0.3f);
            var trim = MaterialLib.Lit(Color.Lerp(pal.White, pal.Mid, 0.22f), 0.72f, 0.48f);
            var warning = MaterialLib.Lit(pal.Crest, 0.22f, 0.42f, (Color)pal.Crest * 0.28f);

            void Box(string name, Vector3 position, Vector3 scale, Material material)
            {
                var go = new GameObject(name);
                go.transform.SetParent(room, false);
                go.transform.localPosition = position;
                go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Cube();
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
            }

            Box("Substructure", new Vector3(0f, -1.05f, 0f), new Vector3(66f, 1.4f, 66f), deck);
            Box("OuterDeck", new Vector3(0f, -0.31f, 0f), new Vector3(60f, 0.12f, 60f), armor);
            Box("CeilingCrossbeam", new Vector3(0f, 11.6f, 30.5f), new Vector3(62f, 0.8f, 0.8f), armor);
            Box("CeilingSideBeamL", new Vector3(-30.5f, 11.6f, 0f), new Vector3(0.8f, 0.8f, 62f), armor);
            Box("CeilingSideBeamR", new Vector3(30.5f, 11.6f, 0f), new Vector3(0.8f, 0.8f, 62f), armor);

            for (int i = -2; i <= 2; i++)
            {
                float p = i * 10f;
                foreach (float z in new[] { -30f, 30f })
                {
                    Box("EndWallPanel", new Vector3(p, 5.7f, z), new Vector3(9.4f, 8.8f, 0.7f), i % 2 == 0 ? panel : deck);
                    Box("EndWallRib", new Vector3(p - 4.7f, 5.7f, z - Mathf.Sign(z) * 0.48f), new Vector3(0.55f, 11.6f, 0.85f), armor);
                    Box("EndWallWarning", new Vector3(p, 2.2f, z - Mathf.Sign(z) * 0.52f), new Vector3(4.2f, 0.075f, 0.08f), warning);
                }
                foreach (float x in new[] { -30f, 30f })
                {
                    Box("SideWallPanel", new Vector3(x, 5.7f, p), new Vector3(0.7f, 8.8f, 9.4f), i % 2 == 0 ? panel : deck);
                    Box("SideWallRib", new Vector3(x - Mathf.Sign(x) * 0.48f, 5.7f, p - 4.7f), new Vector3(0.85f, 11.6f, 0.55f), armor);
                    Box("SideWallWarning", new Vector3(x - Mathf.Sign(x) * 0.52f, 2.2f, p), new Vector3(0.08f, 0.075f, 4.2f), warning);
                }
            }

            foreach (float x in new[] { -26.5f, 26.5f })
            foreach (float z in new[] { -26.5f, 26.5f })
            {
                Box("ContainmentPylon", new Vector3(x, 3.5f, z), new Vector3(1.25f, 7f, 1.25f), armor);
                Box("PylonCeramicBand", new Vector3(x, 4.1f, z), new Vector3(1.3f, 0.42f, 1.3f), trim);
                Box("PylonSignal", new Vector3(x, 5.1f, z), new Vector3(0.12f, 0.35f, 0.12f), warning);
            }

            for (int i = -2; i <= 2; i++)
            {
                float p = i * 10f;
                Box("DeckSeamNorth", new Vector3(p, -0.23f, 27f), new Vector3(0.06f, 0.018f, 5.7f), trim);
                Box("DeckSeamSouth", new Vector3(p, -0.23f, -27f), new Vector3(0.06f, 0.018f, 5.7f), trim);
                Box("DeckSeamEast", new Vector3(27f, -0.23f, p), new Vector3(5.7f, 0.018f, 0.06f), trim);
                Box("DeckSeamWest", new Vector3(-27f, -0.23f, p), new Vector3(5.7f, 0.018f, 0.06f), trim);
            }
        }

        public static WaveSurfaceView Surface(Transform parent, WaveField f, PaletteDef pal)
        {
            var go = new GameObject("WaveSurface"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>();
            var mat = MaterialLib.WaveSurface();
            mat.SetColor("_Trough", pal.Trough); mat.SetColor("_Mid", pal.Mid); mat.SetColor("_Crest", pal.Crest); mat.SetColor("_White", pal.White);
            mat.SetColor("_GridColor", pal.Tuner); mat.SetColor("_SkyTint", pal.Background);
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
            WorldSetup.Lights(S.Palette);
            var profile = WorldSetup.MakeProfile();

            var root = new GameObject("World").transform;
            WorldSetup.BuildEnvironment(root, S.Palette);
            var p = WaveParams.Default; p.Cells = SettingsApplier.WaveCells(set);
            S.Field = new WaveField(p);
            S.View = WorldSetup.Surface(root, S.Field, S.Palette);
            S.Arena = new ArenaBuilder(S.Field, root, Color.Lerp(S.Palette.Trough, S.Palette.White, 0.12f));
            S.Flow = new FlowField(S.Field);

            var vfx = new GameObject("Vfx").AddComponent<Vfx>(); vfx.transform.SetParent(root, false); vfx.Init(S.Palette); S.Vfx = vfx;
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
