using System;
using System.Collections.Generic;
using StandingWave.Audio;
using StandingWave.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace StandingWave.Gameplay
{
    /// <summary>Shared health pool for The Chorus (three Bulwarks).</summary>
    public sealed class ChorusGroup
    {
        public float Hp = 420f, MaxHp = 420f;
        public readonly List<Dissonant> Members = new List<Dissonant>();
        public long lastChargeBeat = -1;
        public bool Charge;
        public bool Dead;
    }

    /// <summary>A Dissonant: stands on the wave surface, is launched by it, and is hurt by the floor's stress.</summary>
    public sealed class Dissonant : MonoBehaviour
    {
        public const int ModFast = 0, ModHeavy = 1, ModSplitting = 2, ModShielded = 3;
        GameServices s;
        public EnemyKind Kind;
        public bool Elite, Alive;
        public int Mod;
        public Vector3 Pos, Vel;
        public float Hp, MaxHp, Tolerance, Speed, Radius, Hover;
        [NonSerialized] public ChorusGroup Chorus;
        float vy, stun, cd, flash, windup, chargeT, dmgAcc, noteCd, scale = 1f;
        bool grounded = true, launched; float strafe = 1f;
        Vector3 chargeDir;
        Renderer[] rends;
        MaterialPropertyBlock mpb;
        GameObject halo;

        public static Dissonant Create(GameServices svc, EnemyKind kind)
        {
            var go = new GameObject(kind.ToString());
            var d = go.AddComponent<Dissonant>();
            d.s = svc; d.Kind = kind; d.BuildVisual();
            go.SetActive(false);
            return d;
        }

        void BuildVisual()
        {
            Color c = s.EnemyColor;
            var shell = MaterialLib.Lit(Color.Lerp(s.Palette.Mid, s.Palette.Trough, 0.42f), 0.76f, 0.34f);
            var plate = MaterialLib.Lit(s.Palette.Mid, 0.82f, 0.42f);
            var dark = MaterialLib.Lit(s.Palette.Trough, 0.44f, 0.24f);
            var signal = MaterialLib.Lit(c, 0.24f, 0.55f, c * 0.1f);
            void Part(Mesh m, Material mt, Vector3 pos, Vector3 sc, Vector3 eul)
            {
                var g = new GameObject("p"); g.transform.SetParent(transform, false);
                g.transform.localPosition = pos; g.transform.localScale = sc; g.transform.localRotation = Quaternion.Euler(eul);
                g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mt;
            }
            switch (Kind)
            {
                case EnemyKind.Skitter:
                    Part(MeshFactory.Capsule(), shell, new Vector3(0, 0.55f, 0), new Vector3(0.64f, 0.54f, 0.58f), Vector3.zero);
                    Part(MeshFactory.Sphere(), plate, new Vector3(0, 0.68f, 0.38f), new Vector3(0.44f, 0.32f, 0.28f), Vector3.zero);
                    Part(MeshFactory.Sphere(), signal, new Vector3(0, 0.76f, 0.62f), new Vector3(0.16f, 0.1f, 0.08f), Vector3.zero);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                        Part(MeshFactory.Capsule(), dark, new Vector3(Mathf.Cos(a) * 0.43f, 0.22f, Mathf.Sin(a) * 0.43f), new Vector3(0.13f, 0.38f, 0.13f), new Vector3(Mathf.Sin(a) * 32f, 0, -Mathf.Cos(a) * 32f));
                    }
                    Radius = 0.8f; Hp = 20; Tolerance = 2f; Speed = 5.5f; Hover = 0.45f; break;
                case EnemyKind.Bulwark:
                    Part(MeshFactory.Cube(), dark, new Vector3(0, 0.6f, 0), new Vector3(1.7f, 1.2f, 1.1f), Vector3.zero);
                    Part(MeshFactory.Cube(), plate, new Vector3(0, 1.3f, 0), new Vector3(2.0f, 0.35f, 1.3f), Vector3.zero);
                    Part(MeshFactory.Sphere(), signal, new Vector3(0, 0.72f, 0.62f), new Vector3(0.38f, 0.27f, 0.12f), Vector3.zero);
                    Radius = 1.3f; Hp = 120; Tolerance = 5.5f; Speed = 2.5f; Hover = 0.6f; break;
                default:
                    Part(MeshFactory.Sphere(), shell, new Vector3(0, 0.2f, 0), new Vector3(0.65f, 0.82f, 0.65f), Vector3.zero);
                    Part(MeshFactory.Torus(0.7f, 0.07f), plate, new Vector3(0, 0.2f, 0), Vector3.one, new Vector3(20, 0, 0));
                    Part(MeshFactory.Torus(0.55f, 0.06f), signal, new Vector3(0, 0.2f, 0), Vector3.one, new Vector3(-30, 0, 40));
                    Radius = 0.9f; Hp = 40; Tolerance = 3f; Speed = 3.5f; Hover = 1.3f; break;
            }
            halo = new GameObject("Halo"); halo.transform.SetParent(transform, false);
            halo.transform.localPosition = new Vector3(0, 1.9f, 0);
            halo.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Torus(0.45f, 0.07f);
            halo.AddComponent<MeshRenderer>().sharedMaterial = MaterialLib.Glow(s.Palette.Crest, 0.85f, s.Palette.White);
            halo.SetActive(false);
            rends = GetComponentsInChildren<Renderer>(true);
            mpb = new MaterialPropertyBlock();
        }

        public void Spawn(bool elite, int mod, Vector3 pos, float hpMul, float speedMul, ChorusGroup group)
        {
            Elite = elite; Mod = mod; Alive = true; Chorus = group;
            float baseHp = Kind == EnemyKind.Skitter ? 20 : Kind == EnemyKind.Bulwark ? 120 : 40;
            float baseTol = Kind == EnemyKind.Skitter ? 2f : Kind == EnemyKind.Bulwark ? 5.5f : 3f;
            float baseSpeed = Kind == EnemyKind.Skitter ? 5.5f : Kind == EnemyKind.Bulwark ? 2.5f : 3.5f;
            Hp = baseHp * hpMul * (elite ? 1.6f : 1f);
            Tolerance = baseTol; Speed = baseSpeed * speedMul; scale = 1f;
            if (elite && mod == ModHeavy) { Hp *= 1.5f; Tolerance += 1f; scale = 1.3f; }
            if (elite && mod == ModFast) Speed *= 1.5f;
            if (elite && mod == ModShielded) Tolerance += 1.5f;
            MaxHp = Hp;
            Pos = pos; Vel = Vector3.zero; vy = 0; grounded = true; launched = false;
            stun = 0; cd = Random.Range(0.5f, 2f); windup = 0; chargeT = 0; flash = 0.3f; dmgAcc = 0;
            transform.localScale = Vector3.one * scale;
            halo.SetActive(elite || s.Settings.highContrast);
            halo.transform.localPosition = new Vector3(0, 1.9f * (Kind == EnemyKind.Siren ? 1.1f : 1f), 0);
            gameObject.SetActive(true);
            transform.position = Pos;
        }

        // ---------- damage ----------

        public void Damage(float amount, bool silent = false)
        {
            if (!Alive || amount <= 0f) return;
            if (Elite && Mod == ModShielded) amount *= 0.7f;
            flash = 0.12f;
            if (Chorus != null) { Chorus.Hp -= amount; if (Chorus.Hp <= 0f && !Chorus.Dead) KillGroup(Chorus); return; }
            Hp -= amount; dmgAcc += amount;
            if (dmgAcc >= 8f && !silent)
            {
                dmgAcc = 0f;
                s.Vfx.Burst(Pos + Vector3.up, s.EnemyColor, 4, 3f, 0.2f, 0.3f);
                if (noteCd <= 0f) { noteCd = 0.1f; s.Impact(Pos.x, Pos.z, Mathf.Clamp01(amount / 30f)); }
            }
            if (Hp <= 0f) Kill();
        }

        static void KillGroup(ChorusGroup g)
        {
            g.Dead = true;
            foreach (var m in g.Members.ToArray()) if (m.Alive) m.Kill(true);
        }

        public void Kill(bool groupKill = false)
        {
            if (!Alive) return;
            Alive = false;
            int shards = (Kind == EnemyKind.Skitter ? 1 : Kind == EnemyKind.Siren ? 2 : 3) * (Elite ? 2 : 1);
            if (Chorus != null) shards = Chorus.Members.Count > 0 && Chorus.Members[0] == this ? 12 : 0;
            for (int i = 0; i < shards; i++) s.Shards.Spawn(Pos + new Vector3(Random.Range(-0.6f, 0.6f), 0, Random.Range(-0.6f, 0.6f)), 1);
            s.Kills++;
            s.Score += (Elite ? 25 : 10) * (Kind == EnemyKind.Bulwark ? 3 : 1) * s.Harmony.Multiplier;
            EventBus.Raise(new EnemyKilled { Kind = Kind, Elite = Elite, X = Pos.x, Z = Pos.z });
            s.Audio.PlaySfx(Sfx.Kill, 0.9f, Random.Range(0.9f, 1.15f));
            s.Impact(Pos.x, Pos.z, 0.7f);
            s.Vfx.Burst(Pos + Vector3.up * 0.8f, s.EnemyColor, Elite ? 40 : 22, 7f, 0.4f, 0.8f);
            s.Feel.HitStop(Elite ? 0.08f : 0.04f); s.Feel.AddTrauma(Elite ? 0.4f : 0.15f);
            s.Popup(Pos + Vector3.up * 1.6f, "+" + ((Elite ? 25 : 10) * s.Harmony.Multiplier), s.Palette.Crest);
            if (Elite && Mod == ModSplitting && !groupKill) { s.Enemies.SpawnAt(EnemyKind.Skitter, false, 0, Pos + Vector3.left); s.Enemies.SpawnAt(EnemyKind.Skitter, false, 0, Pos + Vector3.right); }
            if (Chorus != null) Chorus.Members.Remove(this);
            Chorus = null;
            s.Enemies.Release(this);
        }

        // ---------- simulation ----------

        public void Tick(float dt)
        {
            if (!Alive) return;
            var f = s.Field; var tun = s.Tuner;
            noteCd -= dt; flash -= dt; stun -= dt; cd -= dt;
            float surfY = f.Height(Pos.x, Pos.z), surfV = f.Velocity(Pos.x, Pos.z);
            float groundY = surfY + Hover * scale;

            // vertical: ride the surface, get launched by it, take landing damage
            float launchV = Kind == EnemyKind.Bulwark ? 6f : 3f;
            if (grounded)
            {
                Pos.y = groundY;
                if (surfV > launchV) { vy = Mathf.Min(surfV, 14f); grounded = false; launched = true; if (Kind == EnemyKind.Siren) stun = 1f; }
            }
            else
            {
                vy -= 28f * dt; Pos.y += vy * dt;
                if (Pos.y <= groundY && vy <= surfV)
                {
                    float impact = -vy + surfV;
                    if (launched && impact > 4f) { Damage((impact - 4f) * 9f); if (!Alive) return; s.Audio.PlaySfx(Sfx.Thud, 0.35f); }
                    Pos.y = groundY; vy = 0; grounded = true; launched = false;
                }
            }

            // stress damage: |surface vertical velocity| above tolerance
            float stress = Mathf.Abs(surfV);
            if (tun.Surfing && s.Mods.Surfboard > 0 && (Pos - tun.Pos).sqrMagnitude < 36f) stress += 3f * s.Mods.Surfboard;
            float dps = Mathf.Max(0f, stress - Tolerance) * 14f;
            if (dps > 0f)
            {
                if (tun.CounterpointActive()) dps *= 2f;
                Damage(dps * dt);
                if (!Alive) return;
            }

            // horizontal AI
            Vector3 toP = tun.Pos - Pos; toP.y = 0; float dist = toP.magnitude;
            Vector3 dir = s.Flow.Direction(Pos, tun.Pos);
            Vector3 desired = Vector3.zero;
            if (stun <= 0f)
            {
                switch (Kind)
                {
                    case EnemyKind.Skitter:
                        desired = dir * Speed;
                        if (grounded && cd <= 0f && dist < 7f && dist > 2.5f)
                        { Vel = dir * 11f; vy = 8f; grounded = false; cd = Random.Range(2.2f, 3.4f); }
                        break;
                    case EnemyKind.Bulwark:
                        desired = TickBulwark(dt, dir, dist);
                        break;
                    default:
                        desired = TickSiren(dt, dir, toP, dist);
                        break;
                }
            }
            if (grounded) Vel = Vector3.MoveTowards(Vel, desired, (Kind == EnemyKind.Bulwark && chargeT > 0f ? 40f : 24f) * dt);
            else Vel *= 1f - 0.4f * dt;
            Vel.y = 0;
            MoveCollide(dt);

            // contact damage to the Tuner
            if (dist < Radius * 0.7f + 0.45f && Mathf.Abs(tun.Pos.y - Pos.y) < 1.6f && stun <= 0f) tun.Hurt(1);

            transform.position = Pos;
            if (Vel.sqrMagnitude > 0.5f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(Vel.normalized), 1f - Mathf.Exp(-8f * dt));
            float sq = Mathf.Clamp(vy * 0.02f, -0.25f, 0.3f);
            transform.localScale = new Vector3(1f - sq * 0.5f, 1f + sq, 1f - sq * 0.5f) * scale;
            mpb.SetFloat("_Flash", flash > 0f ? 0.8f : (stun > 0f ? 0.25f : 0f));
            foreach (var r in rends) r.SetPropertyBlock(mpb);
        }

        Vector3 TickBulwark(float dt, Vector3 dir, float dist)
        {
            if (Chorus != null)
            {
                // The Chorus charges together, locked to the beat
                if (chargeT > 0f) { chargeT -= dt; return chargeDir * 9.5f; }
                if (Chorus.Charge) { chargeDir = dir; chargeT = 0.9f; return chargeDir * 9.5f; }
                return dir * Speed;
            }
            if (chargeT > 0f) { chargeT -= dt; return chargeDir * 9f; }
            if (windup > 0f) { windup -= dt; if (windup <= 0f) { chargeDir = dir; chargeT = 0.8f; } return Vector3.zero; }
            if (cd <= 0f && dist < 11f && dist > 3f) { windup = 0.8f; cd = 4.5f; chargeDir = dir; return Vector3.zero; }
            return dir * Speed;
        }

        Vector3 TickSiren(float dt, Vector3 dir, Vector3 toP, float dist)
        {
            Vector3 want;
            if (dist < 12f) want = -dir * Speed;
            else if (dist > 16f) want = dir * Speed;
            else { Vector3 side = Vector3.Cross(Vector3.up, toP.normalized); want = side * Speed * 0.6f * strafe; }
            if (cd <= 0f && dist < 24f) { cd = 3f; s.Orbs.Spawn(Pos + Vector3.up * 0.5f, toP.normalized); s.Audio.PlaySfx(Sfx.Boss, 0.15f, 2f); }
            return want;
        }

        void MoveCollide(float dt)
        {
            var f = s.Field; float lim = f.Half - 0.8f;
            Vector3 p = Pos;
            float nx = p.x + Vel.x * dt;
            if (Mathf.Abs(nx) > lim || f.IsSolid(nx + Mathf.Sign(Vel.x) * Radius * 0.6f, p.z)) Vel.x = 0; else p.x = nx;
            float nz = p.z + Vel.z * dt;
            if (Mathf.Abs(nz) > lim || f.IsSolid(p.x, nz + Mathf.Sign(Vel.z) * Radius * 0.6f)) Vel.z = 0; else p.z = nz;
            Pos = p;
        }
    }

    public sealed class EnemyManager
    {
        readonly GameServices s;
        public readonly List<Dissonant> Active = new List<Dissonant>(96);
        readonly Stack<Dissonant>[] pools = { new Stack<Dissonant>(), new Stack<Dissonant>(), new Stack<Dissonant>() };
        readonly Transform root;
        public ChorusGroup Group;
        public int Count => Active.Count;

        public EnemyManager(GameServices svc, Transform parent) { s = svc; root = new GameObject("Enemies").transform; root.SetParent(parent, false); }

        public Dissonant SpawnAt(EnemyKind kind, bool elite, int mod, Vector3 pos, ChorusGroup g = null)
        {
            var pool = pools[(int)kind];
            var d = pool.Count > 0 ? pool.Pop() : Dissonant.Create(s, kind);
            d.transform.SetParent(root, false);
            float heatHp = 1f + 0.1f * s.Heat, heatSpeed = (1f + 0.05f * s.Heat) * (s.Movement != null && s.Movement.Tutorial ? 0.75f : 1f);
            d.Spawn(elite, mod, pos, heatHp, heatSpeed, g);
            Active.Add(d);
            s.Vfx.Burst(pos + Vector3.up, s.EnemyColor, 10, 3f);
            return d;
        }

        public void Release(Dissonant d)
        {
            Active.Remove(d); d.gameObject.SetActive(false);
            pools[(int)d.Kind].Push(d);
        }

        public Dissonant Nearest(Vector3 p)
        {
            Dissonant best = null; float bd = float.MaxValue;
            for (int i = 0; i < Active.Count; i++) { float d = (Active[i].Pos - p).sqrMagnitude; if (d < bd) { bd = d; best = Active[i]; } }
            return best;
        }

        public void BeginChorus(Vector3 center)
        {
            Group = new ChorusGroup { Hp = 420f * (1f + 0.1f * s.Heat) };
            Group.MaxHp = Group.Hp;
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.4f;
                var d = SpawnAt(EnemyKind.Bulwark, false, 0, center + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 14f, Group);
                Group.Members.Add(d);
            }
        }

        public void Tick(float dt)
        {
            if (Group != null && !Group.Dead && s.Audio.Ready)
            {
                long beat = s.Audio.Beat.BeatIndex(s.Now);
                Group.Charge = false;
                if (beat % 8 == 0 && beat != Group.lastChargeBeat) { Group.lastChargeBeat = beat; Group.Charge = true; }
            }
            for (int i = Active.Count - 1; i >= 0; i--) if (i < Active.Count) Active[i].Tick(dt);
            // separation
            for (int i = 0; i < Active.Count; i++)
            for (int j = i + 1; j < Active.Count; j++)
            {
                Vector3 d = Active[i].Pos - Active[j].Pos; d.y = 0;
                float min = (Active[i].Radius + Active[j].Radius) * 0.8f;
                float sq = d.sqrMagnitude;
                if (sq < min * min && sq > 1e-4f)
                {
                    float m = Mathf.Sqrt(sq); Vector3 push = d / m * ((min - m) * 0.5f);
                    Active[i].Pos += push; Active[j].Pos -= push;
                }
            }
        }

        public void ClearAll()
        {
            for (int i = Active.Count - 1; i >= 0; i--) { var d = Active[i]; d.Alive = false; d.Chorus = null; Release(d); }
            Group = null;
        }
    }

    // ---------- Shards ----------

    public sealed class ShardManager
    {
        sealed class Shard { public Transform T; public Vector3 Pos; public int Value; public float Age; }
        readonly GameServices s;
        readonly List<Shard> active = new List<Shard>();
        readonly Stack<Shard> pool = new Stack<Shard>();
        readonly Transform root;
        public int Count => active.Count;

        public ShardManager(GameServices svc, Transform parent) { s = svc; root = new GameObject("Shards").transform; root.SetParent(parent, false); }

        public void Spawn(Vector3 pos, int value)
        {
            Shard sh = pool.Count > 0 ? pool.Pop() : Make();
            sh.Pos = pos; sh.Value = value; sh.Age = Random.value * 6f; sh.T.gameObject.SetActive(true); active.Add(sh);
        }

        Shard Make()
        {
            var g = new GameObject("Shard"); g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Octahedron();
            g.AddComponent<MeshRenderer>().sharedMaterial = MaterialLib.Glow(s.Palette.Crest, 1.2f, s.Palette.White);
            g.transform.localScale = new Vector3(0.35f, 0.5f, 0.35f);
            return new Shard { T = g.transform };
        }

        public void Tick(float dt)
        {
            var f = s.Field; var tun = s.Tuner;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var sh = active[i]; sh.Age += dt;
                f.Gradient(sh.Pos.x, sh.Pos.z, out float gx, out float gz);
                sh.Pos.x += -gx * 6f * dt; sh.Pos.z += -gz * 6f * dt;      // slide downhill: ripples can pull shards
                float lim = f.Half - 1f;
                sh.Pos.x = Mathf.Clamp(sh.Pos.x, -lim, lim); sh.Pos.z = Mathf.Clamp(sh.Pos.z, -lim, lim);
                if (f.IsSolid(sh.Pos.x, sh.Pos.z)) { sh.Pos.x -= -gx * 6f * dt; sh.Pos.z -= -gz * 6f * dt; }
                Vector3 to = tun.Pos - sh.Pos; to.y = 0; float d = to.magnitude;
                float magnet = 2.5f + 4f * s.Mods.Magnet;
                if (s.Mods.Magnet > 0 && d < magnet) sh.Pos += to.normalized * (7f + 4f * s.Mods.Magnet) * dt;
                else if (d < 2.2f) sh.Pos += to.normalized * 9f * dt;
                sh.Pos.y = f.Height(sh.Pos.x, sh.Pos.z) + 0.6f + Mathf.Sin(sh.Age * 3f) * 0.12f;
                sh.T.position = sh.Pos; sh.T.rotation = Quaternion.Euler(0, sh.Age * 140f, 0);
                if (d < 1.2f && Mathf.Abs(tun.Pos.y - sh.Pos.y) < 2.5f)
                {
                    s.RunShards += sh.Value; s.Score += 5 * sh.Value;
                    s.Audio.PlaySfx(Sfx.Shard, 0.5f, 1f + Mathf.Min(0.6f, active.Count * 0.01f));
                    s.Vfx.Burst(sh.Pos, s.Palette.Crest, 5, 2f, 0.2f, 0.3f);
                    Release(i);
                }
            }
        }

        void Release(int i) { var sh = active[i]; sh.T.gameObject.SetActive(false); active.RemoveAt(i); pool.Push(sh); }
        public void ClearAll() { for (int i = active.Count - 1; i >= 0; i--) Release(i); }
    }

    // ---------- Discord Orbs ----------

    public sealed class OrbManager
    {
        sealed class Orb { public Transform T; public Vector3 Pos, Dir; public float Life; }
        readonly GameServices s;
        readonly List<Orb> active = new List<Orb>();
        readonly Stack<Orb> pool = new Stack<Orb>();
        readonly Transform root;

        public OrbManager(GameServices svc, Transform parent) { s = svc; root = new GameObject("Orbs").transform; root.SetParent(parent, false); }

        public void Spawn(Vector3 pos, Vector3 dir)
        {
            Orb o;
            if (pool.Count > 0) o = pool.Pop();
            else
            {
                var g = new GameObject("Orb"); g.transform.SetParent(root, false);
                g.AddComponent<MeshFilter>().sharedMesh = MeshFactory.Octahedron();
                g.AddComponent<MeshRenderer>().sharedMaterial = MaterialLib.Glow(s.EnemyColor, 1f, s.Palette.White);
                g.transform.localScale = Vector3.one * 0.7f;
                o = new Orb { T = g.transform };
            }
            o.Pos = pos; o.Dir = dir; o.Life = 9f; o.T.gameObject.SetActive(true); active.Add(o);
        }

        public void Tick(float dt)
        {
            var f = s.Field; var tun = s.Tuner;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var o = active[i]; o.Life -= dt;
                Vector3 to = (tun.Pos + Vector3.up * 0.3f) - o.Pos; float d = to.magnitude;
                o.Dir = Vector3.RotateTowards(o.Dir, to / Mathf.Max(d, 0.01f), 1.4f * dt, 0f).normalized;
                o.Pos += o.Dir * 4.5f * dt;
                float surf = f.Height(o.Pos.x, o.Pos.z);
                o.Pos.y = Mathf.Lerp(o.Pos.y, surf + 1.2f, 4f * dt);
                o.T.position = o.Pos; o.T.Rotate(0, 300f * dt, 0);
                float v = Mathf.Abs(f.Velocity(o.Pos.x, o.Pos.z));
                bool shatter = v >= 3f || (tun.Dashing && d < 2f) || o.Life <= 0f || f.IsSolid(o.Pos.x, o.Pos.z);
                if (shatter)
                {
                    s.Audio.PlaySfx(Sfx.Shatter, 0.4f, 1.3f);
                    s.Vfx.Burst(o.Pos, s.EnemyColor, 14, 5f);
                    s.Score += o.Life > 0 ? 3 : 0;
                    Release(i); continue;
                }
                if (d < 0.9f) { tun.Hurt(1); s.Vfx.Burst(o.Pos, s.EnemyColor, 14, 5f); Release(i); }
            }
        }

        void Release(int i) { var o = active[i]; o.T.gameObject.SetActive(false); active.RemoveAt(i); pool.Push(o); }
        public void ClearAll() { for (int i = active.Count - 1; i >= 0; i--) Release(i); }
    }
}
