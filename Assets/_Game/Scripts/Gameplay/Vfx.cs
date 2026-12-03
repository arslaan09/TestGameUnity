using StandingWave.Core;
using UnityEngine;

namespace StandingWave.Gameplay
{
    /// <summary>One shared world-space ParticleSystem driven with Emit(): sparks, glints, dust and motes without per-effect objects.</summary>
    public sealed class Vfx : MonoBehaviour
    {
        ParticleSystem ps;
        ParticleSystem motes;
        ParticleSystem.EmitParams ep;

        public void Init(PaletteDef palette)
        {
            ps = Make("Vfx", 3000, false);
            motes = Make("Motes", 400, true);
            var em = motes.emission; em.enabled = true; em.rateOverTime = 14f;
            var sh = motes.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60, 8, 60); sh.position = new Vector3(0, 6, 0);
            var m = motes.main; m.startLifetime = 9f; m.startSpeed = 0.25f; m.startSize = 0.18f;
            m.startColor = new Color(palette.Tuner.r / 255f, palette.Tuner.g / 255f, palette.Tuner.b / 255f, 0.18f); m.loop = true; m.prewarm = true;
            motes.Play();
        }

        ParticleSystem Make(string name, int max, bool play)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var p = go.AddComponent<ParticleSystem>();
            var main = p.main; main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = false; main.loop = false;
            main.gravityModifier = 0.35f;
            var em = p.emission; em.enabled = false;
            var sh = p.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MaterialLib.Additive(); r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingFudge = 3f;
            if (!play) p.Play();
            return p;
        }

        public void Burst(Vector3 pos, Color c, int count, float speed, float size = 0.3f, float life = 0.6f, float up = 0.4f)
        {
            if (ps == null) return;
            for (int i = 0; i < count; i++)
            {
                Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * (1f + up);
                ep.position = pos; ep.velocity = d * speed * Random.Range(0.4f, 1f);
                ep.startColor = c; ep.startSize = size * Random.Range(0.6f, 1.2f); ep.startLifetime = life * Random.Range(0.6f, 1f);
                ps.Emit(ep, 1);
            }
        }

        public void Ring(Vector3 pos, Color c, int count, float radius, float speed = 4f, float size = 0.35f)
        {
            if (ps == null) return;
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2f / count;
                Vector3 d = new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a));
                ep.position = pos + d * radius; ep.velocity = d * speed;
                ep.startColor = c; ep.startSize = size; ep.startLifetime = 0.55f;
                ps.Emit(ep, 1);
            }
        }

        public void Trail(Vector3 pos, Color c)
        {
            if (ps == null) return;
            ep.position = pos + Random.insideUnitSphere * 0.2f; ep.velocity = Random.insideUnitSphere * 0.4f;
            ep.startColor = c; ep.startSize = 0.28f; ep.startLifetime = 0.45f;
            ps.Emit(ep, 1);
        }
    }
}
