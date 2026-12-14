using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>运行时生成的基础贴图，避免依赖工程里没有的图片资源。</summary>
    public static class SpriteFactory
    {
        static Sprite _circle;
        static Sprite _goldPlatform;
        static Sprite _glow;
        static Sprite _ring;
        static Sprite _background;
        static readonly Dictionary<string, Sprite> PlatformCache = new Dictionary<string, Sprite>();

        public static Sprite Circle
        {
            get
            {
                if (_circle == null)
                {
                    _circle = CreateCircleSprite();
                }

                return _circle;
            }
        }

        /// <summary>金色台子专用贴图。普通台子贴图是冷色系，直接乘金色会发绿，所以单独生成暖金色圆台。</summary>
        public static Sprite GoldPlatform
        {
            get
            {
                if (_goldPlatform == null)
                {
                    _goldPlatform = CreateGoldPlatformSprite();
                }

                return _goldPlatform;
            }
        }

        public static Sprite Glow
        {
            get
            {
                if (_glow == null)
                {
                    _glow = CreateGlowSprite();
                }

                return _glow;
            }
        }

        public static Sprite Ring
        {
            get
            {
                if (_ring == null)
                {
                    _ring = CreateRingSprite();
                }

                return _ring;
            }
        }

        public static Sprite Background
        {
            get
            {
                if (_background == null)
                {
                    _background = CreateBackgroundSprite();
                }

                return _background;
            }
        }

        // 配置图底部带有阴影和“豆包AI生成”水印，裁掉底部 13% 后再作为台子显示。
        const float PlatformSpriteBottomCut = 0.13f;

        /// <summary>按 Resources/UI 下的配置名字加载台子图（pf_1/pf_2/pf_3），并裁掉底部水印。</summary>
        public static Sprite LoadPlatformSprite(string photoPath, PlatformType type)
        {
            if (string.IsNullOrEmpty(photoPath))
            {
                return null;
            }

            string cacheKey = photoPath + "|" + (int)type;
            Sprite cached;
            if (PlatformCache.TryGetValue(cacheKey, out cached) && cached != null)
            {
                return cached;
            }

            string path = "UI/" + photoPath;
            Texture2D texture = Resources.Load<Texture2D>(path);
            if (texture == null)
            {
                // 贴图被导入为 Sprite 时，Texture2D 可能取不到，再通过 Sprite 拿源纹理。
                Sprite imported = Resources.Load<Sprite>(path);
                if (imported != null)
                {
                    texture = imported.texture;
                }
            }

            if (texture == null)
            {
                Debug.LogWarning("[Visual] 未找到台子贴图 Resources/" + path + "，回退到 3D 台子。");
                return null;
            }

            float cut = Mathf.Clamp(PlatformSpriteBottomCut, 0f, 0.4f);
            var rect = new Rect(0f, texture.height * cut, texture.width, texture.height * (1f - cut));
            Sprite sprite = Sprite.Create(
                texture,
                rect,
                new Vector2(0.5f, GetPlatformSpritePivotY(type)),
                100f,
                0,
                SpriteMeshType.FullRect);

            PlatformCache[cacheKey] = sprite;
            return sprite;
        }

        /// <summary>台子贴图中“有效台面”大约占整张贴图宽度的比例，用于把配置尺寸换算成实际显示尺寸。</summary>
        public static float GetPlatformSpriteWidthRatio(string photoPath, PlatformType type)
        {
            switch (type)
            {
                case PlatformType.Square:
                    return 0.735f;
                case PlatformType.Triangle:
                    return 0.62f;
                default:
                    return 0.76f;
            }
        }

        /// <summary>
        /// 裁剪后贴图中“台面中心”的归一化高度（相对裁剪区域底边）。
        /// 让棋子的脚正好落在贴图顶面中心，而不是贴图中心。
        /// </summary>
        static float GetPlatformSpritePivotY(PlatformType type)
        {
            switch (type)
            {
                case PlatformType.Square:
                    return 0.57f;
                case PlatformType.Triangle:
                    return 0.55f;
                default:
                    return 0.54f;
            }
        }

        static Sprite CreateCircleSprite()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Generated_Circle";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float radius = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                    float alpha = Mathf.Clamp01((1f - dist) / 0.06f);
                    float shade = Mathf.Lerp(1f, 0.72f, Mathf.Clamp01(dist * dist));
                    byte value = (byte)(255f * shade);
                    pixels[y * size + x] = new Color32(value, value, value, (byte)(255f * alpha));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        static Sprite CreateGoldPlatformSprite()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Generated_GoldPlatform";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float radius = size * 0.5f;
            Color edge = new Color(0.86f, 0.55f, 0.08f, 1f);
            Color middle = new Color(1f, 0.78f, 0.22f, 1f);
            Color highlight = new Color(1f, 0.95f, 0.62f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                    float alpha = Mathf.Clamp01((1f - dist) / 0.06f);
                    Color color = dist < 0.55f
                        ? Color.Lerp(highlight, middle, dist / 0.55f)
                        : Color.Lerp(middle, edge, (dist - 0.55f) / 0.45f);

                    // 左上角高光，让平面圆台有点体积感
                    float light = Mathf.Clamp01(1f - Mathf.Sqrt((x - size * 0.36f) * (x - size * 0.36f)
                        + (y - size * 0.68f) * (y - size * 0.68f)) / (size * 0.46f));
                    color = Color.Lerp(color, Color.white, light * 0.22f);
                    color.a = alpha;
                    pixels[y * size + x] = color;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        static Sprite CreateGlowSprite()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Generated_Glow";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float radius = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / radius);
                    float alpha = Mathf.Pow(1f - dist, 2.4f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * alpha));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        static Sprite CreateRingSprite()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Generated_Ring";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float radius = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(dist - 0.88f) / 0.09f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * ring));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        static Sprite CreateBackgroundSprite()
        {
            const int height = 256;
            var texture = new Texture2D(2, height, TextureFormat.RGBA32, false);
            texture.name = "Generated_Background";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color top = new Color(0.09f, 0.14f, 0.27f, 1f);
            Color middle = new Color(0.06f, 0.10f, 0.20f, 1f);
            Color bottom = new Color(0.03f, 0.05f, 0.12f, 1f);

            for (int y = 0; y < height; y++)
            {
                float t = y / (float)(height - 1);
                Color color = t < 0.55f
                    ? Color.Lerp(bottom, middle, t / 0.55f)
                    : Color.Lerp(middle, top, (t - 0.55f) / 0.45f);
                texture.SetPixel(0, y, color);
                texture.SetPixel(1, y, color);
            }

            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, 2, height), new Vector2(0.5f, 0.5f), height, 0, SpriteMeshType.FullRect);
        }
    }
}
