using StandingWave.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StandingWave.Gameplay
{
    /// <summary>Hit-stop, trauma shake, FOV punch, chromatic pulse, slow motion and haptics.</summary>
    public sealed class Feel : MonoBehaviour
    {
        SettingsData settings;
        ChromaticAberration ca;
        Bloom bloom;
        ColorAdjustments grade;
        float trauma, fovPunch, caPulse, hitStopLeft, slowLeft, slowScale = 1f, rumbleLeft;
        public float DebugScale = 1f;   // balance probes / tests only
        public bool Frozen; // pause or menus own the timescale

        public float Shake => trauma * trauma * (settings.reduceShake ? 0.25f : 1f);
        public float FovPunch => fovPunch * (settings.reduceShake ? 0.4f : 1f);

        public void Init(SettingsData s, VolumeProfile profile)
        {
            settings = s;
            profile.TryGet(out ca); profile.TryGet(out bloom); profile.TryGet(out grade);
        }

        public void AddTrauma(float t) { trauma = Mathf.Min(1f, trauma + t); }
        public void PunchFov(float deg) { fovPunch = Mathf.Max(fovPunch, deg); }
        public void ChromaPulse(float v) { if (!settings.reduceFlash) caPulse = Mathf.Max(caPulse, v); }
        public void HitStop(float seconds) { hitStopLeft = Mathf.Max(hitStopLeft, seconds); }
        public void SlowMo(float seconds, float scale) { slowLeft = seconds; slowScale = scale; }
        public void Rumble(float seconds) { rumbleLeft = seconds; var g = Gamepad.current; if (g != null) g.SetMotorSpeeds(0.35f, 0.6f); }

        public void SetGrade(Color filter, float saturation)
        {
            if (grade == null) return;
            grade.colorFilter.Override(filter); grade.saturation.Override(saturation);
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            trauma = Mathf.MoveTowards(trauma, 0f, udt * 1.4f);
            fovPunch = Mathf.MoveTowards(fovPunch, 0f, udt * 28f);
            caPulse = Mathf.MoveTowards(caPulse, 0f, udt * 3f);
            if (ca != null) ca.intensity.Override(caPulse);
            if (rumbleLeft > 0f) { rumbleLeft -= udt; if (rumbleLeft <= 0f && Gamepad.current != null) Gamepad.current.SetMotorSpeeds(0, 0); }
            if (Frozen) return;
            if (hitStopLeft > 0f) { hitStopLeft -= udt; Time.timeScale = 0.04f; return; }
            if (slowLeft > 0f) { slowLeft -= udt; Time.timeScale = slowScale; return; }
            Time.timeScale = DebugScale;
        }

        void OnDisable() { Time.timeScale = 1f; if (Gamepad.current != null) Gamepad.current.SetMotorSpeeds(0, 0); }
    }
}
