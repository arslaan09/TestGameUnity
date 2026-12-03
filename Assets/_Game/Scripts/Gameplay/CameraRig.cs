using StandingWave.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StandingWave.Gameplay
{
    /// <summary>
    /// Tactical chase camera: pitch ~48 deg, ~15 m back, yaw from Q/E, middle-mouse drag or right stick, look-ahead along velocity,
    /// zoom-out with enemy count, trauma shake and FOV punch. (Hand-rolled instead of a Cinemachine rig: one component, no asset setup.)
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public float Yaw;
        public float Pitch = 48f;
        public float Distance = 15f;
        public bool Free;                 // photo mode
        public Camera Cam;

        GameServices s;
        Vector3 focus;
        float zoom;
        Vector3 freePos;
        Vector2 freeLook;

        public void Init(GameServices services, Camera cam)
        {
            s = services; Cam = cam;
            focus = s.Tuner != null ? s.Tuner.Pos : Vector3.zero;
        }

        public Vector3 PlanarForward => Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
        public Vector3 PlanarRight => Quaternion.Euler(0, Yaw, 0) * Vector3.right;

        void LateUpdate()
        {
            if (s == null || Cam == null) return;
            float dt = Time.unscaledDeltaTime;
            if (Free) { FreeFly(dt); return; }

            var set = s.Settings;
            float yawIn = 0f;
            var kb = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
            if (kb != null) { if (kb.qKey.isPressed) yawIn -= 1f; if (kb.eKey.isPressed) yawIn += 1f; }
            if (pad != null) yawIn += Dead(pad.rightStick.ReadValue().x, set.deadzone);
            Yaw += yawIn * 110f * dt * set.sensitivity;
            if (mouse != null && mouse.middleButton.isPressed) Yaw += mouse.delta.ReadValue().x * 0.15f * set.sensitivity;

            Vector3 target = s.Tuner.Pos;
            target += new Vector3(s.Tuner.Vel.x, 0, s.Tuner.Vel.z) * 0.18f;        // look-ahead
            focus = Vector3.Lerp(focus, target, 1f - Mathf.Exp(-9f * dt));
            float wantZoom = Mathf.Min(6f, s.Enemies.Count * 0.08f);
            zoom = Mathf.Lerp(zoom, wantZoom, 1f - Mathf.Exp(-2f * dt));

            Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 pos = focus + rot * new Vector3(0, 0, -(Distance + zoom));
            float sh = s.Feel.Shake;
            if (sh > 0.0001f)
            {
                float t = Time.unscaledTime * 38f;
                pos += (rot * new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0)) * sh * 1.6f;
                rot *= Quaternion.Euler((Mathf.PerlinNoise(t, 9f) - 0.5f) * sh * 4f, (Mathf.PerlinNoise(9f, t) - 0.5f) * sh * 4f, (Mathf.PerlinNoise(t, 5f) - 0.5f) * sh * 6f);
            }
            transform.SetPositionAndRotation(pos, rot);
            float surf = s.Tuner.Surfing ? 7f : 0f;
            Cam.fieldOfView = Mathf.Lerp(Cam.fieldOfView, set.fov + surf + s.Feel.FovPunch, 1f - Mathf.Exp(-10f * dt));
        }

        void FreeFly(float dt)
        {
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (freePos == Vector3.zero) { freePos = transform.position; freeLook = new Vector2(Yaw, Pitch); }
            if (mouse != null && mouse.rightButton.isPressed) { var d = mouse.delta.ReadValue(); freeLook += new Vector2(d.x, -d.y) * 0.15f; }
            Quaternion rot = Quaternion.Euler(freeLook.y, freeLook.x, 0);
            Vector3 mv = Vector3.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed) mv += Vector3.forward; if (kb.sKey.isPressed) mv += Vector3.back;
                if (kb.aKey.isPressed) mv += Vector3.left; if (kb.dKey.isPressed) mv += Vector3.right;
                if (kb.spaceKey.isPressed) mv += Vector3.up; if (kb.leftCtrlKey.isPressed) mv += Vector3.down;
            }
            freePos += rot * mv * (kb != null && kb.leftShiftKey.isPressed ? 30f : 10f) * dt;
            transform.SetPositionAndRotation(freePos, rot);
        }

        public void EndFree() { Free = false; freePos = Vector3.zero; }

        static float Dead(float v, float dz) => Mathf.Abs(v) < dz ? 0f : v;
    }
}
