using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// All transient combat effects, rendered with three shared, pooled particle systems
    /// (shards, glows, rings). Emitting is allocation free and keeps draw calls constant
    /// no matter how many effects are active.
    /// </summary>
    public sealed class EffectsController : MonoBehaviour
    {
        private ParticleSystem _shards, _glows, _rings;
        private ParticleSystem.EmitParams _p;

        public void Init()
        {
            _shards = CreateSystem("Shards", MaterialLibrary.ParticleShard, 1200, true);
            _glows = CreateSystem("Glows", MaterialLibrary.ParticleDot, 600, false);
            _rings = CreateSystem("Rings", MaterialLibrary.ParticleRing, 200, false, growing: true);
            _p = new ParticleSystem.EmitParams();
        }

        private ParticleSystem CreateSystem(string name, Material mat, int max, bool stretch, bool growing = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 10f;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = 0.5f;
            main.startSize = 0.2f;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = false;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = growing
                ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.15f, 1f, 1f))
                : new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.sortingOrder = SortOrder.Particles;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (stretch)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.06f;
                r.lengthScale = 1.5f;
            }
            else r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            return ps;
        }

        private void Emit(ParticleSystem ps, Vector3 pos, Vector3 vel, float size, float life, Color color)
        {
            _p.position = pos;
            _p.velocity = vel;
            _p.startSize = size;
            _p.startLifetime = life;
            _p.startColor = color;
            _p.applyShapeToPosition = false;
            ps.Emit(_p, 1);
        }

        /// <summary>Geometric disintegration: shards fly out, a glow flash and an expanding ring.</summary>
        public void EnemyDeath(Vec2 at, Color color, float radius, int shardCount)
        {
            Vector3 p = at.ToV3();
            for (int i = 0; i < shardCount; i++)
            {
                float a = (i + Random.value * 0.6f) * Mathf.PI * 2f / shardCount;
                float speed = Random.Range(1.2f, 3.2f) * (0.6f + radius);
                Emit(_shards, p, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * speed, Random.Range(0.06f, 0.12f) * (1f + radius), Random.Range(0.3f, 0.55f), color.Whiten(Random.value * 0.4f));
            }
            Emit(_glows, p, Vector3.zero, radius * 5f, 0.25f, color.WithAlpha(0.9f));
            Emit(_rings, p, Vector3.zero, radius * 4.5f, 0.35f, color.WithAlpha(0.8f));
        }

        public void Impact(Vec2 at, Color color, float aoeRadius)
        {
            Vector3 p = at.ToV3();
            if (aoeRadius > 0f)
            {
                Emit(_rings, p, Vector3.zero, aoeRadius * 2f / 0.86f, 0.3f, color);
                Emit(_glows, p, Vector3.zero, aoeRadius * 2.2f, 0.22f, color.WithAlpha(0.7f));
                for (int i = 0; i < 6; i++)
                {
                    Vector2 d = Random.insideUnitCircle.normalized * Random.Range(1.5f, 3f);
                    Emit(_shards, p, new Vector3(d.x, d.y, 0f), 0.06f, 0.25f, color.Whiten(0.3f));
                }
            }
            else
            {
                Emit(_glows, p, Vector3.zero, 0.35f, 0.12f, color.WithAlpha(0.8f));
                Vector2 d = Random.insideUnitCircle * 1.5f;
                Emit(_shards, p, new Vector3(d.x, d.y, 0f), 0.05f, 0.15f, color.Whiten(0.5f));
            }
        }

        public void Pulse(Vec2 at, Color color, float radius)
        {
            Emit(_rings, at.ToV3(), Vector3.zero, radius * 2f / 0.86f, 0.4f, color.WithAlpha(0.9f));
            Emit(_glows, at.ToV3(), Vector3.zero, radius * 1.2f, 0.2f, color.WithAlpha(0.35f));
        }

        public void Muzzle(Vec2 at, Color color, float size)
        {
            Emit(_glows, at.ToV3(), Vector3.zero, size, 0.08f, color.Whiten(0.3f).WithAlpha(0.9f));
        }

        public void Build(Vec2 at, Color color, float radius)
        {
            Emit(_rings, at.ToV3(), Vector3.zero, radius * 5f, 0.45f, color);
            Emit(_glows, at.ToV3(), Vector3.zero, radius * 3f, 0.3f, color.WithAlpha(0.6f));
        }

        public void Upgrade(Vec2 at, Color color, float radius)
        {
            for (int i = 0; i < 3; i++)
                Emit(_rings, at.ToV3(), Vector3.zero, radius * (3f + i * 1.6f), 0.35f + i * 0.12f, color.Whiten(0.3f * i));
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                Emit(_shards, at.ToV3(), new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 1.8f, 0.07f, 0.45f, color.Whiten(0.5f));
            }
        }

        public void Escape(Vec2 at)
        {
            Color c = Palette.Lives.ToColor();
            Emit(_rings, at.ToV3(), Vector3.zero, 2.4f, 0.5f, c);
            Emit(_glows, at.ToV3(), Vector3.zero, 2f, 0.35f, c.WithAlpha(0.7f));
        }

        public void WaveStart(Vec2 at)
        {
            Color c = Palette.Wave.ToColor();
            for (int i = 0; i < 3; i++) Emit(_rings, at.ToV3(), Vector3.zero, 2f + i * 1.5f, 0.5f + i * 0.15f, c.WithAlpha(0.8f - i * 0.2f));
        }

        public void ClearAll()
        {
            _shards.Clear();
            _glows.Clear();
            _rings.Clear();
        }
    }
}
