using UnityEngine;

namespace Technomancer.Game
{
    /// <summary>Creates and caches the handful of materials used by the whole game.</summary>
    public static class MaterialLibrary
    {
        private static Material _additive, _alpha, _particleDot, _particleRing, _particleShard;
        private static Texture2D _dotTex, _ringTex, _shardTex;

        private static Shader FindShader(string name)
        {
            var s = Shader.Find(name);
            if (s == null)
            {
                Debug.LogWarning("[Technomancer] Shader '" + name + "' not found; falling back to Sprites/Default.");
                s = Shader.Find("Sprites/Default");
            }
            return s;
        }

        /// <summary>Additive blending: neon lines, glows, beams.</summary>
        public static Material Additive
        {
            get
            {
                if (_additive == null) _additive = new Material(FindShader("Technomancer/NeonAdditive")) { name = "NeonAdditive" };
                return _additive;
            }
        }

        /// <summary>Alpha blending: panels, fills, background gradient.</summary>
        public static Material Alpha
        {
            get
            {
                if (_alpha == null) _alpha = new Material(FindShader("Technomancer/NeonAlpha")) { name = "NeonAlpha" };
                return _alpha;
            }
        }

        public static Material ParticleDot
        {
            get
            {
                if (_particleDot == null)
                {
                    _particleDot = new Material(FindShader("Technomancer/NeonAdditive")) { name = "ParticleDot" };
                    _particleDot.mainTexture = DotTexture;
                }
                return _particleDot;
            }
        }

        public static Material ParticleRing
        {
            get
            {
                if (_particleRing == null)
                {
                    _particleRing = new Material(FindShader("Technomancer/NeonAdditive")) { name = "ParticleRing" };
                    _particleRing.mainTexture = RingTexture;
                }
                return _particleRing;
            }
        }

        public static Material ParticleShard
        {
            get
            {
                if (_particleShard == null)
                {
                    _particleShard = new Material(FindShader("Technomancer/NeonAdditive")) { name = "ParticleShard" };
                    _particleShard.mainTexture = ShardTexture;
                }
                return _particleShard;
            }
        }

        public static Texture2D DotTexture => _dotTex != null ? _dotTex : (_dotTex = MakeRadial(64, false));
        public static Texture2D RingTexture => _ringTex != null ? _ringTex : (_ringTex = MakeRadial(128, true));
        public static Texture2D ShardTexture => _shardTex != null ? _shardTex : (_shardTex = MakeShard(32));

        private static Texture2D MakeRadial(int size, bool ring)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = ring ? "Ring" : "Dot" };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c; // 0..1
                    float a;
                    if (ring)
                    {
                        float band = Mathf.Abs(d - 0.86f);
                        a = Mathf.Clamp01(1f - band / 0.06f);
                        a = a * a + Mathf.Clamp01(1f - band / 0.2f) * 0.25f;
                        if (d > 1f) a = 0f;
                    }
                    else
                    {
                        a = Mathf.Clamp01(1f - d);
                        a = a * a * (0.6f + 0.4f * a);
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D MakeShard(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Shard" };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // Diamond with a soft edge.
                    float d = (Mathf.Abs(x - c) + Mathf.Abs(y - c)) / c;
                    float a = Mathf.Clamp01((1f - d) * 3f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
