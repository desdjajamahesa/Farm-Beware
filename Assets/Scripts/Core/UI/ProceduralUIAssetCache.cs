using UnityEngine;

namespace FarmBeware.Core.Runtime
{
    /// <summary>
    /// Shared cache for procedurally generated UI sprites (circle, ring, rounded bar, solid box)
    /// to eliminate duplicate per-pixel CPU texture allocations across UI components.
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
        private static void ResetStaticState()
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

        public static Sprite GetCircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;

            const int size = 128;
            float radius = (size - 2) * 0.5f;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    float alpha = Mathf.Clamp01((radius - dist) + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _circleSprite;
        }

        public static Sprite GetRingSprite()
        {
            if (_ringSprite != null) return _ringSprite;

            const int size = 128;
            float radius = (size - 2) * 0.5f;
            float innerRadius = radius * 0.72f;
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), center);
                    float outerAlpha = Mathf.Clamp01((radius - dist) + 0.5f);
                    float innerAlpha = Mathf.Clamp01((dist - innerRadius) + 0.5f);
                    float ringAlpha = Mathf.Min(outerAlpha, innerAlpha);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, ringAlpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _ringSprite;
        }

        public static Sprite GetRoundedBarSprite()
        {
            if (_roundedBarSprite != null) return _roundedBarSprite;

            const int w = 32;
            const int h = 16;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color solid = Color.white;
            Color clear = new Color(0f, 0f, 0f, 0f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isCorner = (x <= 1 && y <= 1) || (x <= 1 && y >= h - 2) || (x >= w - 2 && y <= 1) || (x >= w - 2 && y >= h - 2);
                    tex.SetPixel(x, y, isCorner ? clear : solid);
                }
            }

            tex.Apply();
            _roundedBarSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
            return _roundedBarSprite;
        }

        public static Sprite GetBoxSprite()
        {
            if (_boxSprite != null) return _boxSprite;

            const int w = 16;
            const int h = 16;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color solid = Color.white;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    tex.SetPixel(x, y, solid);
                }
            }

            tex.Apply();
            _boxSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(2, 2, 2, 2));
            return _boxSprite;
        }

        private static float RoundedBoxSdf(Vector2 p, Vector2 halfSize, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - halfSize + new Vector2(radius, radius);
            float outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(q.x, q.y), 0f);
            return outside + inside - radius;
        }

        /// <summary>
        /// 64x64 9-sliced beveled rounded panel with subtle top inner highlight and crisp dark outer rim.
        /// Tintable via Image.color.
        /// </summary>
        public static Sprite GetBeveledPanelSprite()
        {
            if (_beveledPanelSprite != null) return _beveledPanelSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            Vector2 halfSize = new Vector2(size * 0.5f - 1.5f, size * 0.5f - 1.5f);
            const float radius = 10f;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float normY = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y) - center;
                    float sdf = RoundedBoxSdf(p, halfSize, radius);
                    float alpha = Mathf.Clamp01(0.5f - sdf);

                    // Subtle top-down sheen + inner bevel near top edge
                    float shade = Mathf.Lerp(0.86f, 1.04f, normY);
                    if (sdf < -0.5f && sdf > -2.5f && p.y > 0f)
                        shade += 0.10f;
                    else if (sdf >= -1.2f && sdf <= 0.5f)
                        shade *= 0.85f;

                    shade = Mathf.Clamp(shade, 0f, 1.15f);
                    pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _beveledPanelSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
            return _beveledPanelSprite;
        }

        /// <summary>
        /// 64x64 9-sliced recessed inventory/hotbar slot frame with subtle inner depth shadow and crisp rim.
        /// </summary>
        public static Sprite GetSlotFrameSprite()
        {
            if (_slotFrameSprite != null) return _slotFrameSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            Vector2 halfSize = new Vector2(size * 0.5f - 1.5f, size * 0.5f - 1.5f);
            const float radius = 8f;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float normY = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y) - center;
                    float sdf = RoundedBoxSdf(p, halfSize, radius);
                    float alpha = Mathf.Clamp01(0.5f - sdf);

                    // Recessed interior (darker near top-inner edge, lighter near bottom rim)
                    float shade = Mathf.Lerp(1.00f, 0.88f, normY);
                    if (sdf > -3.0f && sdf <= -1.0f)
                        shade = 1.08f; // crisp inner rim
                    else if (sdf > -1.0f)
                        shade = 0.72f; // dark outer contour

                    pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _slotFrameSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(11, 11, 11, 11));
            return _slotFrameSprite;
        }

        /// <summary>
        /// 16x32 vertical glassy highlight/shadow overlay for progress bars.
        /// </summary>
        public static Sprite GetBarGlossOverlaySprite()
        {
            if (_barGlossOverlaySprite != null) return _barGlossOverlaySprite;

            const int w = 16;
            const int h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1); // 0 bottom -> 1 top
                Color col;
                if (t >= 0.52f)
                {
                    float topT = (t - 0.52f) / 0.48f;
                    float a = Mathf.Lerp(0.06f, 0.28f, topT);
                    col = new Color(1f, 1f, 1f, a);
                }
                else
                {
                    float botT = 1f - (t / 0.52f);
                    float a = Mathf.Lerp(0.0f, 0.22f, botT);
                    col = new Color(0f, 0f, 0f, a);
                }
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _barGlossOverlaySprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(2, 4, 2, 4));
            return _barGlossOverlaySprite;
        }

        /// <summary>
        /// 64x64 crisp anti-aliased water droplet icon (tintable).
        /// </summary>
        public static Sprite GetDropletIconSprite()
        {
            if (_dropletIconSprite != null) return _dropletIconSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f; // -1 bottom, +1 top
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    // Teardrop profile: rounded bulb below, tapered tip at top (+0.85)
                    float yCenter = -0.18f;
                    float halfWidth;
                    float alpha = 0f;
                    if (ny <= 0.84f && ny >= -0.82f)
                    {
                        if (ny < yCenter)
                        {
                            float dy = (ny - yCenter) / 0.64f;
                            halfWidth = 0.58f * Mathf.Sqrt(Mathf.Max(0f, 1f - dy * dy));
                        }
                        else
                        {
                            float t = (ny - yCenter) / (0.84f - yCenter);
                            halfWidth = 0.58f * Mathf.Pow(1f - t, 0.72f);
                        }

                        float dist = halfWidth - Mathf.Abs(nx);
                        alpha = Mathf.Clamp01(dist * (size * 0.38f));
                    }

                    // Specular highlight on upper-left bulb
                    float specDist = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.18f, -0.10f));
                    float spec = Mathf.Clamp01(1f - specDist / 0.22f) * 0.45f;
                    float val = Mathf.Clamp01(0.88f + spec);
                    pixels[y * size + x] = new Color(val, val, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _dropletIconSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _dropletIconSprite;
        }

        /// <summary>
        /// 64x64 crisp gold coin icon silhouette with outer rim and stamped center detail.
        /// </summary>
        public static Sprite GetCoinIconSprite()
        {
            if (_coinIconSprite != null) return _coinIconSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            const float outerR = 27f;
            const float innerR = 20f;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y) - center;
                    float d = p.magnitude;
                    float alpha = Mathf.Clamp01((outerR - d) + 0.5f);

                    float shade = 1f;
                    if (d > innerR && d < innerR + 2.2f)
                        shade = 0.76f; // inner engraved ring
                    else if (Mathf.Abs(p.x) < 2.5f && Mathf.Abs(p.y) < 10f)
                        shade = 0.78f; // vertical coin emblem bar
                    else if (p.y > 4f && p.x < -2f)
                        shade = 1.08f;

                    pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _coinIconSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _coinIconSprite;
        }

        /// <summary>
        /// 64x64 crisp sun icon (center disk + 8 rays) for Day phase HUD badge.
        /// </summary>
        public static Sprite GetSunIconSprite()
        {
            if (_sunIconSprite != null) return _sunIconSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            const float coreR = 12.5f;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y) - center;
                    float d = p.magnitude;
                    float alpha = Mathf.Clamp01((coreR - d) + 0.5f);

                    // 8 radial rays between radius 16.5 and 26.5
                    if (d >= 16f && d <= 27.5f)
                    {
                        float angle = Mathf.Atan2(p.y, p.x);
                        float sector = Mathf.Repeat(angle + Mathf.PI / 8f, Mathf.PI / 4f) - Mathf.PI / 8f;
                        float perpDist = Mathf.Abs(Mathf.Sin(sector)) * d;
                        float rayAlpha = Mathf.Clamp01(2.2f - perpDist) * Mathf.Clamp01(d - 16f) * Mathf.Clamp01(27.5f - d);
                        alpha = Mathf.Max(alpha, rayAlpha);
                    }

                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _sunIconSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _sunIconSprite;
        }

        /// <summary>
        /// 64x64 crisp crescent moon icon for Night phase HUD badge.
        /// </summary>
        public static Sprite GetMoonIconSprite()
        {
            if (_moonIconSprite != null) return _moonIconSprite;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Vector2 center = new Vector2((size - 1) * 0.5f - 2f, (size - 1) * 0.5f);
            Vector2 cutCenter = center + new Vector2(9f, 6f);
            const float outerR = 21f;
            const float cutR = 17.5f;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float dOuter = Vector2.Distance(p, center);
                    float dCut = Vector2.Distance(p, cutCenter);
                    float aOuter = Mathf.Clamp01((outerR - dOuter) + 0.5f);
                    float aCut = Mathf.Clamp01((dCut - cutR) + 0.5f);
                    float alpha = Mathf.Min(aOuter, aCut);

                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            _moonIconSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _moonIconSprite;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _litShader = null;
            _unlitShader = null;
            _spritesDefaultShader = null;
            _particleUnlitShader = null;
        }

        public static Shader ResolveLitShader()
        {
            if (_litShader != null) return _litShader;
            _litShader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Standard");
            return _litShader;
        }

        public static Shader ResolveUnlitShader()
        {
            if (_unlitShader != null) return _unlitShader;
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default")
                        ?? Shader.Find("Hidden/Internal-Colored");
            return _unlitShader;
        }

        public static Shader ResolveSpritesDefaultShader()
        {
            if (_spritesDefaultShader != null) return _spritesDefaultShader;
            _spritesDefaultShader = Shader.Find("Sprites/Default")
                                 ?? Shader.Find("Universal Render Pipeline/Unlit")
                                 ?? Shader.Find("Hidden/Internal-Colored");
            return _spritesDefaultShader;
        }

        public static Shader ResolveParticleUnlitShader()
        {
            if (_particleUnlitShader != null) return _particleUnlitShader;
            _particleUnlitShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                ?? Shader.Find("Sprites/Default");
            return _particleUnlitShader;
        }
    }
}
