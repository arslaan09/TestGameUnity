using StandingWave.Audio;
using StandingWave.Core;
using UnityEngine;

namespace StandingWave.Gameplay
{
    /// <summary>
    /// The Discord: a floating prism whose core is shielded. The shield drops for 3 s whenever the surface velocity under it
    /// exceeds 4 m/s, so the player must converge waves on it. Three phases (pillars at 66%, tempo + sweeping waves at 33%).
    /// </summary>
    public sealed class BossDiscord : MonoBehaviour
    {
        const int ShardCount = 6;
        GameServices s;
        public float Hp = 600f, MaxHp = 600f;
        public bool ShieldUp = true, Dead;
        public int PhaseNo = 1;
        public Vector3 Pos;
        float shieldDown, t, spawnTimer, lastBeat = -1, flash;
        Transform[] shards = new Transform[ShardCount];
        Transform core, shield;
        Renderer[] rends;
        [System.NonSerialized] MaterialPropertyBlock mpb;
        bool p2Done, p3Done;

        public static BossDiscord Create(GameServices svc, Transform parent)
        {
            var go = new GameObject("TheDiscord"); go.transform.SetParent(parent, false);
            var b = go.AddComponent<BossDiscord>(); b.s = svc; b.Build();
            return b;
        }

        void Build()
        {
            Color c = s.EnemyColor;
            var mat = MaterialLib.Lit(Color.Lerp(s.Palette.Mid, s.Palette.Trough, 0.34f), 0.78f, 0.4f);
            core = new GameObject("Core").transform; core.SetParent(transform, false);
            core.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Octahedron();
            core.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mat;
            core.localScale = new Vector3(2.6f, 3.4f, 2.6f);
            var coreLight = new GameObject("ResonanceCore").transform; coreLight.SetParent(core, false);
            coreLight.localScale = new Vector3(0.36f, 0.36f, 0.36f);
            coreLight.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Sphere();
            coreLight.gameObject.AddComponent<MeshRenderer>().sharedMaterial = MaterialLib.Glow(c, 0.82f, s.Palette.White);
            shield = new GameObject("Shield").transform; shield.SetParent(transform, false);
            shield.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Torus(2.6f, 0.12f, 36, 6);
            shield.gameObject.AddComponent<MeshRenderer>().sharedMaterial = MaterialLib.Glow(s.TunerColor, 0.9f, s.Palette.White);
            var shMat = MaterialLib.Lit(Color.Lerp(s.Palette.Mid, c, 0.28f), 0.72f, 0.38f, c * 0.08f);
            for (int i = 0; i < ShardCount; i++)
            {
                var g = new GameObject("Shard" + i); g.transform.SetParent(transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Spike();
                g.AddComponent<MeshRenderer>().sharedMaterial = shMat;
                g.transform.localScale = new Vector3(0.8f, 2f, 0.8f);
                shards[i] = g.transform;
            }
            rends = core.GetComponentsInChildren<Renderer>();
        }

        public void Begin()
        {
            Hp = MaxHp = 600f * (1f + 0.1f * s.Heat);
            Dead = false; ShieldUp = true; PhaseNo = 1; p2Done = p3Done = false; shieldDown = 0; spawnTimer = 6f;
            Pos = new Vector3(0, 3.5f, 0);
            gameObject.SetActive(true);
            s.Audio.PlaySfx(Sfx.Boss, 1f);
        }

        public void Tick(float dt)
        {
            if (Dead) return;
            var f = s.Field; var tun = s.Tuner;
            t += dt; flash -= dt;
            float ratio = Hp / MaxHp;
            PhaseNo = ratio > 0.66f ? 1 : ratio > 0.33f ? 2 : 3;
            if (PhaseNo >= 2 && !p2Done) EnterPhase2();
            if (PhaseNo >= 3 && !p3Done) EnterPhase3();

            // drift slowly in later phases
            float orbit = PhaseNo >= 2 ? 5f : 0f;
            Pos.x = Mathf.Cos(t * 0.25f) * orbit; Pos.z = Mathf.Sin(t * 0.25f) * orbit;
            Pos.y = 3.5f + Mathf.Sin(t * 1.3f) * 0.4f;

            // shield: drops while the surface under the boss moves fast enough
            float v = Mathf.Abs(f.Velocity(Pos.x, Pos.z));
            if (v > 4f) { if (shieldDown <= 0f) { s.Audio.PlaySfx(Sfx.Shatter, 0.8f, 0.7f); s.Feel.AddTrauma(0.4f); s.Feel.HitStop(0.06f); } shieldDown = 3f; }
            shieldDown -= dt;
            ShieldUp = shieldDown <= 0f;
            if (!ShieldUp)
            {
                float dmg = (18f + 6f * v) * dt * (tun.CounterpointActive() ? 2f : 1f);
                Hp -= dmg; flash = 0.05f;
                if (Random.value < 0.3f) s.Vfx.Burst(Pos, s.EnemyColor, 2, 5f, 0.4f);
                if (Hp <= 0f) { Die(); return; }
            }

            // metronome ripples on the beat (faster each phase)
            if (s.Audio.Ready)
            {
                long beat = s.Audio.Beat.BeatIndex(s.Now);
                int every = PhaseNo == 1 ? 4 : 2;
                if (beat != (long)lastBeat && beat % every == 0)
                {
                    lastBeat = beat;
                    f.AddRing(Pos.x, Pos.z, 2.5f, 1.0f, 0.8f + 0.2f * PhaseNo);
                    s.Impact(Pos.x, Pos.z, 0.5f);
                }
            }
            // adds
            spawnTimer -= dt;
            if (spawnTimer <= 0f)
            {
                spawnTimer = PhaseNo == 1 ? 11f : 9f;
                int n = PhaseNo == 1 ? 2 : 3;
                for (int i = 0; i < n; i++)
                {
                    var kind = PhaseNo >= 2 && i == 0 ? EnemyKind.Siren : EnemyKind.Skitter;
                    s.Enemies.SpawnAt(kind, false, 0, s.Controller.RandomSpawnPoint(8f));
                }
            }
            // orbiting shards hurt on contact
            for (int i = 0; i < ShardCount; i++)
            {
                float a = t * (1.2f + 0.2f * PhaseNo) + i * Mathf.PI * 2f / ShardCount;
                Vector3 p = Pos + new Vector3(Mathf.Cos(a) * 3.6f, Mathf.Sin(a * 2f) * 0.8f, Mathf.Sin(a) * 3.6f);
                shards[i].position = p; shards[i].rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 25f);
                Vector3 d = tun.Pos - p;
                if (d.magnitude < 1.4f) tun.Hurt(1);
            }
            transform.position = Pos;
            core.Rotate(0, 40f * dt, 0, Space.Self);
            shield.gameObject.SetActive(ShieldUp);
            shield.localRotation = Quaternion.Euler(70f, t * 60f, 0);
            mpb ??= new MaterialPropertyBlock();
            mpb.SetFloat("_Flash", flash > 0 ? 0.7f : (ShieldUp ? 0f : 0.25f));
            foreach (var r in core.GetComponents<Renderer>()) r.SetPropertyBlock(mpb);
        }

        void EnterPhase2()
        {
            p2Done = true;
            s.Audio.PlaySfx(Sfx.Boss, 0.8f, 1.2f); s.Feel.AddTrauma(0.8f);
            s.Popup(Pos + Vector3.up * 3f, "PHASE II", s.Palette.Crest);
            foreach (var sx in new[] { -13f, 13f }) foreach (var sz in new[] { -13f, 13f }) s.Arena.AddPillar(sx, sz, 2f);
            s.Flow.Invalidate();
        }

        void EnterPhase3()
        {
            p3Done = true;
            s.Audio.PlaySfx(Sfx.Boss, 0.8f, 1.5f); s.Feel.AddTrauma(1f);
            s.Popup(Pos + Vector3.up * 3f, "PHASE III", s.Palette.Enemy);
            s.Controller.SetTempo(MovementTable.Bpm(MovementTable.All[9]) * 1.15);
            float h = s.Field.Half - 4f;
            s.Field.AddDriver(-h, -h, 0.8f, 0.9f, 600f); s.Field.AddDriver(h, h, 0.95f, 0.9f, 600f);
            s.Field.AddDriver(-h, h, 1.1f, 0.9f, 600f); s.Field.AddDriver(h, -h, 1.25f, 0.9f, 600f);
        }

        void Die()
        {
            Dead = true;
            s.Score += 2000;
            s.Feel.SlowMo(2.4f, 0.22f); s.Feel.AddTrauma(1f); s.Feel.ChromaPulse(1f);
            s.Audio.PlaySfx(Sfx.Win, 1f);
            s.Field.AddRing(Pos.x, Pos.z, 3f, 1.4f, 3f);
            s.Vfx.Burst(Pos, s.EnemyColor, 160, 14f, 0.6f, 1.4f);
            s.Vfx.Burst(Pos, s.Palette.White, 80, 9f, 0.5f, 1.2f);
            s.Enemies.ClearAll(); s.Orbs.ClearAll();
            gameObject.SetActive(false);
        }
    }
}
