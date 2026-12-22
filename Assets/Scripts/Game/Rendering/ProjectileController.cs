using Technomancer.Core;
using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Presentation of a projectile in flight (pooled).</summary>
    public sealed class ProjectileController : MonoBehaviour
    {
        private MeshRenderer _r;
        private Projectile _p;

        public static ProjectileController Create(Transform parent)
        {
            var go = new GameObject("Projectile");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<ProjectileController>();
            c._r = MeshObject.Create("Mesh", go.transform, null, MaterialLibrary.Additive, SortOrder.Projectile);
            return c;
        }

        public void Bind(Projectile p)
        {
            _p = p;
            Color color = Palette.ForTower(p.SourceType).ToColor();
            float scale;
            switch (p.SourceType)
            {
                case TowerType.Railgun: scale = 0.21f; break;
                case TowerType.Sniper: scale = 0.2f; break;
                case TowerType.Burst: scale = 0.3f + p.AoeRadius * 0.13f; break;
                default: scale = 0.15f; break;
            }
            if (p.SourceSpecialization != Specialization.None) scale *= 1.15f;
            MeshObject.SetMesh(_r, ShapeMeshCache.Get(ShapeLibrary.ProjectileFor(p.SourceType), color, scale, 0.034f, 0.054f, 0.5f, 0.6f));
            gameObject.SetActive(true);
            Sync();
        }

        public void Unbind()
        {
            _p = null;
            gameObject.SetActive(false);
        }

        public void Sync()
        {
            if (_p == null) return;
            transform.position = _p.Position.ToV3();
            transform.rotation = Quaternion.Euler(0f, 0f, _p.Velocity.AngleDegrees);
        }
    }
}
