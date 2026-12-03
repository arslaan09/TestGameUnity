using System;
using System.Collections.Generic;
using StandingWave.Audio;
using StandingWave.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StandingWave.Gameplay
{
    /// <summary>Per-frame input snapshot, filled from keyboard/mouse/gamepad (or by a test bot).</summary>
    public struct TunerInput
    {
        public Vector2 Move;          // camera-relative
        public bool JumpOrSlam, GroundSlam, Chime, CounterHeld, Dash;
        public Vector3 AimPoint;      // world point to aim at (xz used)
        public bool HasAim;
    }

    /// <summary>
    /// The Tuner: kinematic controller (no Rigidbody) that walks on the wave surface so ripples affect it deterministically.
    /// </summary>
    public sealed class Tuner : MonoBehaviour
    {
        public const float Hover = 0.4f, Gravity = -28f;
        GameServices s;
        public Vector3 Pos, Vel;
        public bool Grounded = true, Surfing, Dashing;
        public int Health = 5, MaxHealth = 5;
        public float Energy = 100f;
        public int DashCharges = 2;
        public Vector3 Aim = Vector3.forward;
        public bool Alive => Health > 0;
        public Func<TunerInput> InputOverride;   // tests / bot

        float invuln, coyote, jumpBuf, slamCd, chimeCd, dashT, dashRecharge, stepTimer, peakY, autoChime, counterTick, counterRelease;
        bool slamDive, counterWas;
        Vector3 dashDir;
        int perfectSinceHeal, streakForTotem;
        readonly float[] sourceTime = new float[3];   // chime, slam, dash/other: Counterpoint approximation
        readonly List<(float t, Action a)> timers = new List<(float, Action)>();

        Transform visual;
        Transform suit, leftLeg, rightLeg, leftArm, rightArm;
        Renderer[] rends;
        MaterialPropertyBlock mpb;
        LineRenderer beatRing;
        TrailRenderer trail;

        public void Init(GameServices services)
        {
            s = services;
            BuildVisual();
        }

        void BuildVisual()
        {
            visual = new GameObject("Visual").transform; visual.SetParent(transform, false);
            suit = new GameObject("FieldSuit").transform; suit.SetParent(visual, false);
            var fabric = MaterialLib.Lit(Color.Lerp(s.Palette.Trough, s.Palette.Mid, 0.45f), 0.18f, 0.3f);
            var ceramic = MaterialLib.Lit(Color.Lerp(s.Palette.White, s.Palette.Mid, 0.16f), 0.28f, 0.42f);
            var alloy = MaterialLib.Lit(Color.Lerp(s.Palette.Mid, s.Palette.White, 0.08f), 0.78f, 0.52f);
            var visor = MaterialLib.Lit(s.TunerColor, 0.62f, 0.72f, s.TunerColor * 0.12f);
            var signal = MaterialLib.Glow(s.Palette.Crest, 0.72f, s.Palette.White);
            Transform Part(string name, Mesh m, Material material, Vector3 pos, Vector3 scale, Quaternion rot)
            {
                var g = new GameObject(name); g.transform.SetParent(suit, false);
                g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localRotation = rot;
                g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = material;
                return g.transform;
            }
            Part("PressureSuit", MeshFactory.Capsule(), fabric, new Vector3(0, 1.05f, 0), new Vector3(0.55f, 0.52f, 0.38f), Quaternion.identity);
            Part("ChestArmor", MeshFactory.Cube(), ceramic, new Vector3(0, 1.17f, 0.28f), new Vector3(0.44f, 0.38f, 0.16f), Quaternion.identity);
            Part("ChestSeal", MeshFactory.Cube(), alloy, new Vector3(0, 1.06f, 0.37f), new Vector3(0.16f, 0.12f, 0.045f), Quaternion.identity);
            Part("Belt", MeshFactory.Cylinder(), alloy, new Vector3(0, 0.72f, 0), new Vector3(0.4f, 0.1f, 0.33f), Quaternion.identity);
            Part("Helmet", MeshFactory.Sphere(), ceramic, new Vector3(0, 1.8f, 0.015f), new Vector3(0.43f, 0.46f, 0.39f), Quaternion.identity);
            Part("Visor", MeshFactory.Sphere(), visor, new Vector3(0, 1.84f, 0.276f), new Vector3(0.32f, 0.19f, 0.13f), Quaternion.Euler(7f, 0, 0));
            Part("HelmetRim", MeshFactory.Cylinder(), alloy, new Vector3(0, 1.59f, 0.01f), new Vector3(0.45f, 0.045f, 0.41f), Quaternion.identity);
            Part("HelmetBeacon", MeshFactory.Sphere(), signal, new Vector3(0, 2.23f, -0.02f), new Vector3(0.1f, 0.08f, 0.1f), Quaternion.identity);
            Part("Backpack", MeshFactory.Cube(), fabric, new Vector3(0, 1.2f, -0.37f), new Vector3(0.48f, 0.62f, 0.28f), Quaternion.identity);
            Part("PackShell", MeshFactory.Cube(), alloy, new Vector3(0, 1.27f, -0.535f), new Vector3(0.38f, 0.4f, 0.08f), Quaternion.identity);
            for (int side = -1; side <= 1; side += 2)
            {
                Part("PackCanister", MeshFactory.Cylinder(), ceramic, new Vector3(side * 0.22f, 1.15f, -0.34f), new Vector3(0.11f, 0.36f, 0.11f), Quaternion.identity);
                Part("ShoulderGuard", MeshFactory.Sphere(), alloy, new Vector3(side * 0.39f, 1.39f, 0), new Vector3(0.23f, 0.18f, 0.25f), Quaternion.identity);
                Part("Glove", MeshFactory.Sphere(), ceramic, new Vector3(side * 0.47f, 0.54f, 0.04f), new Vector3(0.15f, 0.16f, 0.15f), Quaternion.identity);
                Part("KneeGuard", MeshFactory.Cube(), alloy, new Vector3(side * 0.19f, 0.32f, 0.19f), new Vector3(0.2f, 0.17f, 0.1f), Quaternion.identity);
                Part("Boot", MeshFactory.Cube(), fabric, new Vector3(side * 0.2f, 0.08f, 0.08f), new Vector3(0.25f, 0.15f, 0.38f), Quaternion.identity);
            }
            leftArm = Part("LeftArm", MeshFactory.Capsule(), fabric, new Vector3(-0.4f, 0.96f, 0), new Vector3(0.18f, 0.39f, 0.19f), Quaternion.Euler(0, 0, -8f));
            rightArm = Part("RightArm", MeshFactory.Capsule(), fabric, new Vector3(0.4f, 0.96f, 0), new Vector3(0.18f, 0.39f, 0.19f), Quaternion.Euler(0, 0, 8f));
            leftLeg = Part("LeftLeg", MeshFactory.Capsule(), fabric, new Vector3(-0.19f, 0.35f, 0), new Vector3(0.18f, 0.37f, 0.2f), Quaternion.identity);
            rightLeg = Part("RightLeg", MeshFactory.Capsule(), fabric, new Vector3(0.19f, 0.35f, 0), new Vector3(0.18f, 0.37f, 0.2f), Quaternion.identity);
            Part("ShoulderInsignia", MeshFactory.Cube(), signal, new Vector3(0, 1.39f, 0.2f), new Vector3(0.14f, 0.07f, 0.06f), Quaternion.identity);
            rends = visual.GetComponentsInChildren<Renderer>();
            mpb = new MaterialPropertyBlock();

            var ring = new GameObject("BeatRing"); ring.transform.SetParent(transform, false);
            beatRing = ring.AddComponent<LineRenderer>();
            beatRing.useWorldSpace = false; beatRing.loop = true; beatRing.positionCount = 40; beatRing.widthMultiplier = 0.08f;
            beatRing.sharedMaterial = MaterialLib.Additive();
            for (int i = 0; i < 40; i++) { float a = i * Mathf.PI * 2f / 40f; beatRing.SetPosition(i, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))); }

            trail = visual.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.35f; trail.widthMultiplier = 0.5f; trail.sharedMaterial = MaterialLib.Additive(); trail.emitting = false;
        }

        public void ResetForMovement(Vector3 pos)
        {
            Pos = pos; Vel = Vector3.zero; Grounded = true; Dashing = false; slamDive = false;
            Energy = 100f; invuln = 1.5f; timers.Clear();
            DashCharges = 2;
            trail.Clear();
        }

        public void ApplyTunings()
        {
            int newMax = 5 + s.Mods.ExtraHealth;
            if (newMax > MaxHealth) Health += newMax - MaxHealth;
            MaxHealth = newMax;
        }

        // ---------- input ----------

        TunerInput ReadInput()
        {
            if (InputOverride != null) return InputOverride();
            var kb = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
            var inp = new TunerInput();
            Vector2 mv = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mv.y += 1; if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mv.y -= 1;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mv.x -= 1; if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mv.x += 1;
                inp.JumpOrSlam = kb.spaceKey.wasPressedThisFrame; inp.GroundSlam = kb.leftCtrlKey.wasPressedThisFrame;
                inp.Dash = kb.leftShiftKey.wasPressedThisFrame;
            }
            if (pad != null)
            {
                var ls = pad.leftStick.ReadValue(); float dz = s.Settings.deadzone;
                if (ls.magnitude > dz) mv += ls;
                inp.JumpOrSlam |= pad.buttonSouth.wasPressedThisFrame; inp.GroundSlam |= pad.buttonWest.wasPressedThisFrame;
                inp.Dash |= pad.buttonEast.wasPressedThisFrame;
                inp.Chime |= pad.rightTrigger.wasPressedThisFrame; inp.CounterHeld |= pad.leftTrigger.isPressed;
            }
            if (mouse != null)
            {
                inp.Chime |= mouse.leftButton.wasPressedThisFrame; inp.CounterHeld |= mouse.rightButton.isPressed;
                var ray = s.Cam.Cam.ScreenPointToRay(mouse.position.ReadValue());
                var plane = new Plane(Vector3.up, new Vector3(0, Pos.y - Hover, 0));
                if (plane.Raycast(ray, out float t)) { inp.AimPoint = ray.GetPoint(t); inp.HasAim = true; }
            }
            if (mv.sqrMagnitude > 1f) mv.Normalize();
            inp.Move = mv;
            return inp;
        }

        // ---------- simulation ----------

        public void Tick(float dt, bool canAct)
        {
            if (!Alive) return;
            var f = s.Field; var m = s.Mods;
            var inp = ReadInput();
            if (!canAct) { inp.JumpOrSlam = inp.GroundSlam = inp.Chime = inp.Dash = inp.CounterHeld = false; }

            invuln -= dt; slamCd -= dt; chimeCd -= dt; coyote -= dt; jumpBuf -= dt;
            Energy = Mathf.Min(100f, Energy + 12f * dt);
            if (DashCharges < 2) { dashRecharge -= dt; if (dashRecharge <= 0f) { DashCharges++; dashRecharge = 2.5f; } }
            for (int i = timers.Count - 1; i >= 0; i--) { if (Time.time >= timers[i].t) { var a = timers[i].a; timers.RemoveAt(i); a(); } }

            // aim
            Vector3 camF = s.Cam.PlanarForward, camR = s.Cam.PlanarRight;
            Vector3 wish = camR * inp.Move.x + camF * inp.Move.y;
            if (inp.HasAim) { Vector3 d = inp.AimPoint - Pos; d.y = 0; if (d.sqrMagnitude > 0.25f) Aim = d.normalized; }
            else if (wish.sqrMagnitude > 0.01f) Aim = wish.normalized;

            float surfY = f.Height(Pos.x, Pos.z);
            float surfV = f.Velocity(Pos.x, Pos.z);
            float groundY = surfY + Hover;
            f.Gradient(Pos.x, Pos.z, out float gx, out float gz);
            float slope = Mathf.Sqrt(gx * gx + gz * gz);

            // jump / slam
            if (inp.Move.sqrMagnitude > 0.1f) s.DidMove = true;
            if (inp.JumpOrSlam) jumpBuf = 0.12f;
            if (Grounded) coyote = 0.1f;
            if (jumpBuf > 0f && coyote > 0f && !Dashing)
            {
                Vel.y = 9f; Grounded = false; jumpBuf = 0f; coyote = 0f; peakY = Pos.y; s.DidJump = true;
            }
            else if (inp.JumpOrSlam && !Grounded && !slamDive && slamCd <= 0f) { slamDive = true; Vel.y = -26f; jumpBuf = 0f; }
            if (inp.GroundSlam && Grounded && slamCd <= 0f) { FireSlam(0f); }

            // chime
            if (inp.Chime && chimeCd <= 0f && Energy >= 12f) { Energy -= 12f; chimeCd = 0.5f; FireChime(Aim); }

            // counterpulse
            if (inp.CounterHeld && Energy > 1f)
            {
                Energy -= 18f * dt; counterTick -= dt; counterWas = true;
                if (counterTick <= 0f) { counterTick = 0.08f; f.AddMute(Pos.x, Pos.z, 5f, 50f, 0.2f); }
            }
            else if (counterWas)
            {
                counterWas = false;
                if (m.AntiPhase > 0) { f.AddRing(Pos.x, Pos.z, 2.5f, 0.9f, -1.0f * m.AntiPhase * m.AmpMul); s.Impact(Pos.x, Pos.z, 0.8f); s.Feel.AddTrauma(0.3f); }
            }

            // dash
            if (inp.Dash && DashCharges > 0 && !Dashing)
            {
                DashCharges--; if (DashCharges == 1) dashRecharge = 2.5f;
                Dashing = true; dashT = 0.2f; dashDir = wish.sqrMagnitude > 0.01f ? wish.normalized : Aim;
                invuln = Mathf.Max(invuln, 0.2f);
                float mul = BeatAction(out bool perfect);
                s.Audio.PlaySfx(Sfx.Dash, 0.8f);
                if (m.SonicBoom > 0) { f.AddDirectional(Pos.x, Pos.z, -dashDir.x, -dashDir.z, 7f, 5f, 0.6f * mul * m.AmpMul * m.SonicBoom); s.Impact(Pos.x, Pos.z, 0.6f); }
                sourceTime[2] = Time.time;
                s.Feel.PunchFov(4f);
            }

            // horizontal
            Vector3 hv = new Vector3(Vel.x, 0, Vel.z);
            Surfing = false;
            if (Dashing)
            {
                hv = dashDir * 60f; dashT -= dt;
                if (dashT <= 0f) { Dashing = false; hv = dashDir * 9f; f.AddRing(Pos.x, Pos.z, 1.2f, 0.6f, 0.4f * m.AmpMul); s.Impact(Pos.x, Pos.z, 0.3f); }
                s.Vfx.Trail(Pos, s.TunerColor);
            }
            else
            {
                float accel = Grounded ? 40f : 24f;
                Vector3 target = wish * 9f;
                bool surfing = Grounded && slope > 0.12f;
                if (surfing)
                {
                    Surfing = true;
                    hv += new Vector3(-gx, 0, -gz) * 10f * m.SurfAccelMul * dt;
                    accel *= 0.25f; // reduced friction while riding a slope
                }
                hv = Vector3.MoveTowards(hv, target, accel * dt);
            }
            Vel.x = hv.x; Vel.z = hv.z;

            // vertical
            if (Grounded)
            {
                Pos.y = groundY;
                if (surfV > 2.5f && !Dashing)
                {
                    Vel.y = Mathf.Min(1.1f * surfV, 16f); Grounded = false; peakY = Pos.y;
                    s.Vfx.Burst(Pos, s.TunerColor, 8, 3f);
                }
                else Vel.y = 0f;
            }
            else
            {
                Vel.y += Gravity * dt;
                Pos.y += Vel.y * dt;
                if (Pos.y > peakY) peakY = Pos.y;
                if (Pos.y <= groundY && Vel.y <= surfV)
                {
                    Pos.y = groundY; Grounded = true; Vel.y = 0f;
                    if (slamDive) { slamDive = false; FireSlam(Mathf.Max(0f, peakY - groundY)); }
                }
            }

            // move with solid / wall collision
            Vector3 p = Pos;
            p.x += Vel.x * dt;
            if (Blocked(p.x + Mathf.Sign(Vel.x) * 0.45f, Pos.z)) { p.x = Pos.x; Vel.x = 0; }
            p.z += Vel.z * dt;
            if (Blocked(p.x, p.z + Mathf.Sign(Vel.z) * 0.45f)) { p.z = Pos.z; Vel.z = 0; }
            Pos = p;

            // footsteps (Tremor Step)
            if (Grounded && m.Tremor > 0 && hv.sqrMagnitude > 4f)
            {
                stepTimer -= dt;
                if (stepTimer <= 0f) { stepTimer = 0.32f; f.AddGaussian(Pos.x, Pos.z, 0.7f, 0.12f * m.Tremor * m.AmpMul); }
            }

            // Grand Chord: auto chime at Harmony x4
            if (m.GrandChord && s.Harmony.Multiplier >= 4 && canAct)
            {
                autoChime -= dt;
                if (autoChime <= 0f) { autoChime = 4f; var e = s.Enemies.Nearest(Pos); FireChime(e != null ? (e.Pos - Pos).normalized : Aim, true); }
            }

            // surf trail + FOV handled by camera
            trail.emitting = Surfing || Dashing;
            if (Surfing) s.Vfx.Trail(Pos - Vector3.up * 0.2f, s.TunerColor);

            UpdateVisual(dt);
        }

        bool Blocked(float x, float z)
        {
            float lim = s.Field.Half - 0.6f;
            return Mathf.Abs(x) > lim || Mathf.Abs(z) > lim || s.Field.IsSolid(x, z);
        }

        // ---------- beat-synced actions ----------

        /// <summary>Evaluates the action against the metronome; returns the amplitude multiplier (>1 on a Perfect).</summary>
        float BeatAction(out bool perfect)
        {
            perfect = false;
            if (!s.Audio.Ready) return 1f;
            double win = 0.070 + s.Mods.PerfectWindowBonus;
            if (s.Settings.beatAssist) win = Math.Max(win, 0.120);
            perfect = s.Audio.Beat.IsPerfect(s.Now, win);
            if (perfect)
            {
                bool up = s.Harmony.Perfect();
                Energy = Mathf.Min(100f, Energy + 8f);
                s.PerfectCount++; perfectSinceHeal++; streakForTotem++;
                EventBus.Raise(new PerfectHit { Streak = s.Harmony.Streak, Multiplier = s.Harmony.Multiplier });
                s.Audio.PlaySfx(up ? Sfx.HarmonyUp : Sfx.Perfect, 0.7f);
                s.Popup(Pos + Vector3.up * 2.2f, up ? "HARMONY x" + s.Harmony.Multiplier : "Perfect!", up ? s.Palette.Crest : s.TunerColor);
                s.Feel.ChromaPulse(0.35f);
                if (s.Mods.Totem > 0 && streakForTotem >= 3) { streakForTotem = 0; s.Field.AddDriver(Pos.x, Pos.z, 1.4f, 1.0f, 6f); s.Popup(Pos + Vector3.up * 3f, "Totem!", s.TunerColor); }
                if (s.Mods.ExtraHealth > 0 && perfectSinceHeal >= 25) { perfectSinceHeal = 0; Heal(1); }
                return s.Mods.PerfectMul;
            }
            s.Harmony.Miss(); streakForTotem = 0;
            return 1f;
        }

        void FireSlam(float fallen)
        {
            var f = s.Field; var m = s.Mods;
            slamCd = 0.35f; s.DidSlam = true;
            float mul = BeatAction(out bool perfect);
            float amp = (0.9f + Mathf.Min(1.2f, 0.08f * fallen)) * mul * m.AmpMul;
            f.AddRing(Pos.x, Pos.z, 1.4f, 0.6f, amp);
            sourceTime[1] = Time.time;
            s.Impact(Pos.x, Pos.z, Mathf.Clamp01(amp / 2.5f));
            s.Audio.PlaySfx(Sfx.Slam, 0.9f, perfect ? 1.1f : 1f);
            s.Feel.AddTrauma(0.35f + 0.1f * Mathf.Min(fallen, 5f)); s.Feel.PunchFov(5f); s.Feel.Rumble(0.12f);
            s.Vfx.Ring(Pos - Vector3.up * 0.3f, s.TunerColor, 28, 1.2f);
            if (m.Overtone > 0) { float x = Pos.x, z = Pos.z; Schedule(0.35f, () => { s.Field.AddRing(x, z, 2.2f, 1.0f, amp * 0.5f); s.Impact(x, z, 0.4f); }); }
            if (m.TuningFork)
            {
                float h = f.Half - 3f;
                foreach (var c in new[] { new Vector2(-h, -h), new Vector2(h, -h), new Vector2(-h, h), new Vector2(h, h) })
                { var cc = c; Schedule(0.5f, () => { s.Field.AddRing(cc.x, cc.y, 1.5f, 1.0f, amp * 0.6f); s.Impact(cc.x, cc.y, 0.5f); }); }
            }
        }

        void FireChime(Vector3 dir, bool free = false)
        {
            var f = s.Field; var m = s.Mods;
            s.DidChime = true;
            float mul = free ? 1f : BeatAction(out _);
            float amp = 0.7f * mul * m.AmpMul;
            Vector3 o = Pos + dir * 1.2f;
            f.AddDirectional(o.x, o.z, dir.x, dir.z, 6f, 5f, amp);
            sourceTime[0] = Time.time;
            if (m.Spiral > 0)
            {
                foreach (float a in new[] { -28f, 28f })
                { Vector3 d2 = Quaternion.Euler(0, a, 0) * dir; f.AddDirectional(o.x, o.z, d2.x, d2.z, 4f, 4f, amp * 0.6f); }
            }
            s.Impact(o.x, o.z, Mathf.Clamp01(amp / 1.6f));
            s.Audio.PlaySfx(Sfx.Chime, 0.8f);
            s.Feel.AddTrauma(0.12f);
            s.Vfx.Burst(o, s.TunerColor, 10, 5f, 0.25f, 0.4f);
        }

        void Schedule(float delay, Action a) { timers.Add((Time.time + delay, a)); }

        /// <summary>True when two different wave sources hit within 0.5 s (Counterpoint approximation).</summary>
        public bool CounterpointActive()
        {
            if (s.Mods.Counterpoint <= 0) return false;
            int recent = 0; float now = Time.time;
            for (int i = 0; i < sourceTime.Length; i++) if (now - sourceTime[i] < 0.5f) recent++;
            return recent >= 2;
        }

        // ---------- health ----------

        public bool Hurt(int amount)
        {
            if (!Alive || invuln > 0f || Dashing) return false;
            Health = Mathf.Max(0, Health - amount); invuln = 1.0f;
            s.Harmony.Reset();
            s.Audio.PlaySfx(Sfx.Hurt, 1f);
            s.Feel.AddTrauma(0.7f); s.Feel.HitStop(0.08f); s.Feel.Rumble(0.3f); s.Feel.ChromaPulse(0.6f);
            s.Vfx.Burst(Pos, s.Palette.White, 24, 6f);
            s.Popup(Pos + Vector3.up * 2f, "-1", s.Palette.Enemy);
            return true;
        }

        public void Heal(int n) { Health = Mathf.Min(MaxHealth, Health + n); s.Popup(Pos + Vector3.up * 2.6f, "+Heal", s.Palette.Tuner); }

        // ---------- visuals ----------

        void UpdateVisual(float dt)
        {
            transform.position = Pos;
            // squash and stretch from vertical speed; face the aim
            float st = Mathf.Clamp(Vel.y * 0.03f, -0.3f, 0.35f);
            visual.localScale = new Vector3(1f - st * 0.5f, 1f + st, 1f - st * 0.5f);
            visual.localRotation = Quaternion.Slerp(visual.localRotation, Quaternion.LookRotation(Aim, Vector3.up), 1f - Mathf.Exp(-14f * dt));
            float speed = Mathf.Clamp01(new Vector2(Vel.x, Vel.z).magnitude / 6f);
            float stride = Mathf.Sin(Time.time * 10f) * speed;
            leftLeg.localRotation = Quaternion.Euler(stride * 34f, 0, -5f);
            rightLeg.localRotation = Quaternion.Euler(-stride * 34f, 0, 5f);
            leftArm.localRotation = Quaternion.Euler(-stride * 24f, 0, -8f);
            rightArm.localRotation = Quaternion.Euler(stride * 24f, 0, 8f);
            suit.localPosition = new Vector3(0, Grounded ? Mathf.Sin(Time.time * 2.2f) * 0.018f : 0f, 0);
            bool blink = invuln > 0f && Health > 0 && !Dashing && Mathf.FloorToInt(Time.time * 18f) % 2 == 0;
            mpb.SetFloat("_Flash", blink ? 0.6f : (Dashing ? 0.3f : 0f));
            foreach (var r in rends) r.SetPropertyBlock(mpb);

            double now = s.Now;
            float phase = s.Audio.Ready ? (float)s.Audio.Beat.Phase(now) : 0f;
            float pulse = 1f - phase;                           // contracts onto the beat
            float rad = 1.1f + 1.0f * pulse * pulse;
            beatRing.transform.localScale = new Vector3(rad, 1, rad);
            beatRing.transform.position = Pos - Vector3.up * (Hover - 0.05f);
            var c = Color.Lerp(s.TunerColor, s.Palette.White, pulse * pulse);
            c.a = 0.25f + 0.6f * pulse * pulse;
            beatRing.startColor = beatRing.endColor = c;
        }
    }
}
