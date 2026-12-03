using System;
using UnityEngine;

namespace StandingWave.Gameplay
{
    /// <summary>
    /// Scripted player used by tests and balance probes: keeps distance, jumps and slams when enemies are near,
    /// chimes toward the closest threat and counterpulses when overwhelmed. Not an AI showpiece: a floor for "is this clearable".
    /// </summary>
    public sealed class TunerBot
    {
        readonly GameServices s;
        float airT, nextJump;
        bool wantSlam;
        public float Skill = 1f;              // 0..1: scales reaction (fewer slams when low)
        System.Random rng = new System.Random(1);

        public TunerBot(GameServices services, float skill = 1f) { s = services; Skill = skill; }

        public static void Attach(GameServices s, float skill = 1f) { var b = new TunerBot(s, skill); s.Tuner.InputOverride = b.Next; }

        public TunerInput Next()
        {
            var t = s.Tuner; var inp = new TunerInput();
            var near = s.Enemies.Nearest(t.Pos);
            Vector3 want = Vector3.zero;
            float dist = near != null ? (near.Pos - t.Pos).magnitude : 99f;
            if (near != null)
            {
                Vector3 away = t.Pos - near.Pos; away.y = 0;
                if (dist < 4f) want = away.normalized;
                else if (dist > 10f) want = -away.normalized * 0.6f;
                else want = Vector3.Cross(Vector3.up, away).normalized * 0.5f;
            }
            Vector3 toCenter = -t.Pos; toCenter.y = 0;
            if (toCenter.magnitude > 15f) want += toCenter.normalized;
            if (want.sqrMagnitude > 1f) want.Normalize();
            var cam = s.Cam;
            inp.Move = new Vector2(Vector3.Dot(want, cam.PlanarRight), Vector3.Dot(want, cam.PlanarForward));

            airT += Time.deltaTime;
            if (t.Grounded)
            {
                wantSlam = false;
                if (near != null && dist < 9f && Time.time >= nextJump && rng.NextDouble() < Skill) { inp.JumpOrSlam = true; nextJump = Time.time + 0.9f; airT = 0f; wantSlam = true; }
            }
            else if (wantSlam && airT > 0.28f) { inp.JumpOrSlam = true; wantSlam = false; }

            if (near != null && dist < 14f && Time.time % 0.7f < Time.deltaTime) { inp.Chime = true; inp.AimPoint = near.Pos; inp.HasAim = true; }
            else if (near != null) { inp.AimPoint = near.Pos; inp.HasAim = true; }
            return inp;
        }
    }
}
