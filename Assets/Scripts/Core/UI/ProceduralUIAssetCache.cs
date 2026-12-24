using System;
using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Shared cache for procedurally generated UI sprites (circle, ring, rounded bar, solid box, beveled frames, HUD icons)
    /// eliminating duplicate per-pixel CPU texture allocations across UI components.
    /// </summary>
    public static class ProceduralUIAssetCache
    {
        private static Sprite _circleSprite;
        private static Sprite _ringSprite;
        private static Sprite _roundedBarSprite;
        private static Sprite _boxSprite;
        private static Sprite _beveledPanelSprite;
        private static Sprite _slotFrameSprite;
        private static Sprite _barGlossOverlaySprite;
        private static Sprite _dropletIconSprite;
        private static Sprite _coinIconSprite;
        private static Sprite _sunIconSprite;
        private static Sprite _moonIconSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStaticState()
        {
            _circleSprite = null;
            _ringSprite = null;
            _roundedBarSprite = null;
            _boxSprite = null;
            _beveledPanelSprite = null;
            _slotFrameSprite = null;
            _barGlossOverlaySprite = null;
            _dropletIconSprite = null;
            _coinIconSprite = null;
            _sunIconSprite = null;
            _moonIconSprite = null;
        }

        private static Sprite CreateCachedSprite(
            ref Sprite target, int width, int height, Func<int, int, Color> pixelShader, Vector4 border = default)
        {
            if (target != null) return target;

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    pixels[rowOffset + x] = pixelShader(x, y);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            target = Sprite.Create(
                tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            return target;
        }

        private static float RoundedBoxSdf(Vector2 p, Vector2 halfSize, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - halfSize + new Vector2(radius, radius);
            float outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(q.x, q.y), 0f);
            return outside + inside - radius;
        }

        private static Sprite CreateRoundedBoxSprite(
            ref Sprite target, int size, float radius, Vector4 border, Func<float, float, float, float> shadeFn)
        {
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            Vector2 halfSize = new Vector2(size * 0.5f - 1.5f, size * 0.5f - 1.5f);
            return CreateCachedSprite(ref target, size, size, (x, y) =>
            {
                Vector2 p = new Vector2(x, y) - center;
                float sdf = RoundedBoxSdf(p, halfSize, radius);
                float alpha = Mathf.Clamp01(0.5f - sdf);
                float normY = y / (float)(size - 1);
                float shade = shadeFn(sdf, p.y, normY);
                return new Color(shade, shade, shade, alpha);
            }, border);
        }

        public static Sprite GetCircleSprite()
        {
            const int size = 128;
            float radius = (size - 2) * 0.5f;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            return CreateCachedSprite(ref _circleSprite, size, size, (x, y) =>
            {
                float alpha = Mathf.Clamp01((radius - Vector2.Distance(new Vector2(x, y), center)) + 0.5f);
                return new Color(1f, 1f, 1f, alpha);
            });
        }

        public static Sprite GetRingSprite()
        {
            const int size = 128;
            float radius = (size - 2) * 0.5f;
            float innerRadius = radius * 0.72f;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            return CreateCachedSprite(ref _ringSprite, size, size, (x, y) =>
            {
                float dist = Vector2.Distance(new Vector2(x, y), center);
                float alpha = Mathf.Min(Mathf.Clamp01((radius - dist) + 0.5f), Mathf.Clamp01((dist - innerRadius) + 0.5f));
                return new Color(1f, 1f, 1f, alpha);
            });
        }

        public static Sprite GetRoundedBarSprite()
        {
            const int w = 32;
            const int h = 16;
            Color clear = new Color(0f, 0f, 0f, 0f);
            return CreateCachedSprite(ref _roundedBarSprite, w, h, (x, y) =>
            {
                bool isCorner = (x <= 1 || x >= w - 2) && (y <= 1 || y >= h - 2);
                return isCorner ? clear : Color.white;
            }, new Vector4(3, 3, 3, 3));
        }

        public static Sprite GetBoxSprite() =>
            CreateCachedSprite(ref _boxSprite, 16, 16, (_, _) => Color.white, new Vector4(2, 2, 2, 2));

        /// <summary>64x64 9-sliced beveled rounded panel with subtle top inner highlight and crisp dark outer rim.</summary>
        public static Sprite GetBeveledPanelSprite() =>
            CreateRoundedBoxSprite(ref _beveledPanelSprite, 64, 10f, new Vector4(14, 14, 14, 14), (sdf, py, normY) =>
            {
                float shade = Mathf.Lerp(0.86f, 1.04f, normY);
                if (sdf < -0.5f && sdf > -2.5f && py > 0f) shade += 0.10f;
                else if (sdf >= -1.2f && sdf <= 0.5f) shade *= 0.85f;
                return Mathf.Clamp(shade, 0f, 1.15f);
            });

        /// <summary>64x64 9-sliced recessed inventory/hotbar slot frame with subtle inner depth shadow and crisp rim.</summary>
        public static Sprite GetSlotFrameSprite() =>
            CreateRoundedBoxSprite(ref _slotFrameSprite, 64, 8f, new Vector4(11, 11, 11, 11), (sdf, _, normY) =>
            {
                if (sdf > -1.0f) return 0.72f;
                if (sdf > -3.0f) return 1.08f;
                return Mathf.Lerp(1.00f, 0.88f, normY);
            });

        /// <summary>16x32 vertical glassy highlight/shadow overlay for progress bars.</summary>
        public static Sprite GetBarGlossOverlaySprite()
        {
            const int w = 16;
            const int h = 32;
            return CreateCachedSprite(ref _barGlossOverlaySprite, w, h, (_, y) =>
            {
                float t = y / (float)(h - 1);
                if (t >= 0.52f)
                {
                    return new Color(1f, 1f, 1f, Mathf.Lerp(0.06f, 0.28f, (t - 0.52f) / 0.48f));
                }
                return new Color(0f, 0f, 0f, Mathf.Lerp(0.0f, 0.22f, 1f - (t / 0.52f)));
            }, new Vector4(2, 4, 2, 4));
        }

        /// <summary>64x64 crisp anti-aliased water droplet icon (tintable).</summary>
        public static Sprite GetDropletIconSprite()
        {
            const int size = 64;
            return CreateCachedSprite(ref _dropletIconSprite, size, size, (x, y) =>
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                const float yCenter = -0.18f;
                float alpha = 0f;
                if (ny <= 0.84f && ny >= -0.82f)
                {
                    float halfWidth;
                    if (ny < yCenter)
                    {
                        float dy = (ny - yCenter) / 0.64f;
                        halfWidth = 0.58f * Mathf.Sqrt(Mathf.Max(0f, 1f - dy * dy));
                    }
                    else
                    {
                        halfWidth = 0.58f * Mathf.Pow(1f - ((ny - yCenter) / (0.84f - yCenter)), 0.72f);
                    }
                    alpha = Mathf.Clamp01((halfWidth - Mathf.Abs(nx)) * (size * 0.38f));
                }

                float specDist = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.18f, -0.10f));
                float val = Mathf.Clamp01(0.88f + Mathf.Clamp01(1f - specDist / 0.22f) * 0.45f);
                return new Color(val, val, 1f, alpha);
            });
        }

        /// <summary>64x64 crisp gold coin icon silhouette with outer rim and stamped center detail.</summary>
        public static Sprite GetCoinIconSprite()
        {
            const int size = 64;
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            return CreateCachedSprite(ref _coinIconSprite, size, size, (x, y) =>
            {
                Vector2 p = new Vector2(x, y) - center;
                float d = p.magnitude;
                float alpha = Mathf.Clamp01((27f - d) + 0.5f);
                float shade = 1f;
                if (d > 20f && d < 22.2f) shade = 0.76f;
                else if (Mathf.Abs(p.x) < 2.5f && Mathf.Abs(p.y) < 10f) shade = 0.78f;
                else if (p.y > 4f && p.x < -2f) shade = 1.08f;
                return new Color(shade, shade, shade, alpha);
            });
        }

        /// <summary>64x64 crisp sun icon (center disk + 8 rays) for Day phase HUD badge.</summary>
        public static Sprite GetSunIconSprite()
        {
            const int size = 64;
            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            return CreateCachedSprite(ref _sunIconSprite, size, size, (x, y) =>
            {
                Vector2 p = new Vector2(x, y) - center;
                float d = p.magnitude;
                float alpha = Mathf.Clamp01((12.5f - d) + 0.5f);
                if (d >= 16f && d <= 27.5f)
                {
                    float sector = Mathf.Repeat(Mathf.Atan2(p.y, p.x) + Mathf.PI / 8f, Mathf.PI / 4f) - Mathf.PI / 8f;
                    float rayAlpha = Mathf.Clamp01(2.2f - Mathf.Abs(Mathf.Sin(sector)) * d) *
                                     Mathf.Clamp01(d - 16f) * Mathf.Clamp01(27.5f - d);
                    alpha = Mathf.Max(alpha, rayAlpha);
                }
                return new Color(1f, 1f, 1f, alpha);
            });
        }

        /// <summary>64x64 crisp crescent moon icon for Night phase HUD badge.</summary>
        public static Sprite GetMoonIconSprite()
        {
            const int size = 64;
            Vector2 center = new Vector2((size - 1) * 0.5f - 2f, (size - 1) * 0.5f);
            Vector2 cutCenter = center + new Vector2(9f, 6f);
            return CreateCachedSprite(ref _moonIconSprite, size, size, (x, y) =>
            {
                Vector2 p = new Vector2(x, y);
                float alpha = Mathf.Min(
                    Mathf.Clamp01((21f - Vector2.Distance(p, center)) + 0.5f),
                    Mathf.Clamp01((Vector2.Distance(p, cutCenter) - 17.5f) + 0.5f));
                return new Color(1f, 1f, 1f, alpha);
            });
        }
    }

    /// <summary>
    /// Centralized URP/Built-in fallback shader resolver caching common runtime Shader.Find lookups.
    /// </summary>
    public static class ShaderFallbackResolver
    {
        private static Shader _litShader;
        private static Shader _unlitShader;
        private static Shader _spritesDefaultShader;
        private static Shader _particleUnlitShader;
        private static readonly System.Collections.Generic.Dictionary<string, Shader> _namedShaderCache =
            new System.Collections.Generic.Dictionary<string, Shader>(StringComparer.Ordinal);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStaticState()
        {
            _litShader = null;
            _unlitShader = null;
            _spritesDefaultShader = null;
            _particleUnlitShader = null;
            _namedShaderCache.Clear();
        }

        private static Shader ResolveFirst(ref Shader cache, params string[] names)
        {
            if (cache != null) return cache;
            for (int i = 0; i < names.Length; i++)
            {
                Shader found = Shader.Find(names[i]);
                if (found != null)
                {
                    cache = found;
                    return cache;
                }
            }
            return null;
        }

        public static Shader ResolveLitShader() =>
            ResolveFirst(ref _litShader, "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Standard");

        public static Shader ResolveUnlitShader() =>
            ResolveFirst(ref _unlitShader, "Universal Render Pipeline/Unlit", "Sprites/Default", "Hidden/Internal-Colored");

        public static Shader ResolveSpritesDefaultShader() =>
            ResolveFirst(ref _spritesDefaultShader, "Sprites/Default", "Universal Render Pipeline/Unlit", "Hidden/Internal-Colored");

        public static Shader ResolveParticleUnlitShader() =>
            ResolveFirst(ref _particleUnlitShader, "Universal Render Pipeline/Particles/Unlit", "Particles/Standard Unlit", "Sprites/Default");

        public static Shader ResolveCustomShader(string shaderName, Shader fallback = null)
        {
            if (string.IsNullOrEmpty(shaderName))
                return fallback;

            if (_namedShaderCache.TryGetValue(shaderName, out Shader cached) && cached != null)
                return cached;

            Shader found = Shader.Find(shaderName);
            if (found != null)
            {
                _namedShaderCache[shaderName] = found;
                return found;
            }
            return fallback;
        }
    }
}
