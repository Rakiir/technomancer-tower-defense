using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>
    /// Presentation of one enemy: geometric silhouette per type, idle/move animation,
    /// damage flash, health bar and slow indicator. Pooled by <see cref="BattlefieldView"/>.
    /// </summary>
    public sealed class EnemyController : MonoBehaviour
    {
        private MeshRenderer _body, _barBack, _barFill, _slowRing;
        private Mesh _normalMesh, _flashMesh;
        private Enemy _enemy;
        private float _baseScale;
        private float _spin;
        private const float BarWidth = 0.37f;
        private const float BarHeight = 0.05f;

        public Enemy Enemy => _enemy;

        public static EnemyController Create(Transform parent)
        {
            var go = new GameObject("Enemy");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<EnemyController>();
            c._body = MeshObject.Create("Body", go.transform, null, MaterialLibrary.Additive, SortOrder.Enemy);
            c._barBack = MeshObject.Create("BarBack", go.transform, QuadMeshes.Get(new Color(1f, 1f, 1f, 0.18f)), MaterialLibrary.Alpha, SortOrder.EnemyBar);
            c._barFill = MeshObject.Create("BarFill", go.transform, null, MaterialLibrary.Additive, SortOrder.EnemyBar + 1);
            c._slowRing = MeshObject.Create("Slow", go.transform, ShapeMeshCache.Get(ShapeId.RingThin, Palette.Thumper.ToColor().WithAlpha(0.7f), 1f, 0.03f, 0.06f), MaterialLibrary.Additive, SortOrder.Enemy - 1);
            return c;
        }

        public void Bind(Enemy e)
        {
            _enemy = e;
            Color color = Palette.ForEnemy(e.Type).ToColor();
            float r = e.Radius;
            ShapeId shape = ShapeLibrary.ForEnemy(e.Type);
            _normalMesh = ShapeMeshCache.Get(shape, color, r, 0.03f, 0.067f);
            _flashMesh = ShapeMeshCache.Get(shape, Color.white, r * 1.05f, 0.04f, 0.094f, 0.8f, 0.8f);
            MeshObject.SetMesh(_body, _normalMesh);
            MeshObject.SetMesh(_barFill, QuadMeshes.Get(color.WithAlpha(0.95f)));
            _baseScale = 1f;
            _spin = Random.value * 360f;
            float barY = r + 0.1f;
            _barBack.transform.localPosition = new Vector3(-BarWidth * 0.5f, barY, 0f);
            _barBack.transform.localScale = new Vector3(BarWidth, BarHeight, 1f);
            _barFill.transform.localPosition = new Vector3(-BarWidth * 0.5f, barY, 0f);
            _slowRing.transform.localScale = new Vector3(r * 1.5f, r * 1.5f, 1f);
            gameObject.SetActive(true);
            Sync(Time.time);
        }

        public void Unbind()
        {
            _enemy = null;
            gameObject.SetActive(false);
        }

        public void Sync(float time)
        {
            var e = _enemy;
            if (e == null) return;
            transform.position = e.Position.ToV3();

            float heading = e.Direction.AngleDegrees;
            float rot;
            float wobble = Mathf.Sin(time * 7f + e.Id * 1.3f);
            switch (e.Type)
            {
                case EnemyType.Scout:
                    rot = heading + wobble * 6f;
                    break;
                case EnemyType.Tank:
                    _spin += Time.deltaTime * 25f;
                    rot = _spin;
                    break;
                case EnemyType.Armored:
                    rot = heading + 22.5f + wobble * 3f;
                    break;
                default:
                    _spin += Time.deltaTime * 60f;
                    rot = _spin;
                    break;
            }
            _body.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
            float pulse = _baseScale * (1f + 0.06f * wobble);
            bool flash = e.TimeSinceHit < 0.06f;
            if (flash) pulse *= 1.08f;
            _body.transform.localScale = new Vector3(pulse, pulse, 1f);
            MeshObject.SetMesh(_body, flash ? _flashMesh : _normalMesh);

            bool damaged = e.Health < e.MaxHealth;
            if (_barBack.enabled != damaged) { _barBack.enabled = damaged; _barFill.enabled = damaged; }
            if (damaged) _barFill.transform.localScale = new Vector3(BarWidth * Mathf.Clamp01(e.HealthFraction), BarHeight, 1f);

            bool slowed = e.IsSlowed;
            if (_slowRing.enabled != slowed) _slowRing.enabled = slowed;
            if (slowed) _slowRing.transform.localRotation = Quaternion.Euler(0f, 0f, -time * 120f);
        }
    }
}
