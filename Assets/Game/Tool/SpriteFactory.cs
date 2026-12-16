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
        static readonly Dictionary<string, Sprite> PawnCache = new Dictionary<string, Sprite>();

        /// <summary>棋子贴图归一化高度（世界单位），与内置 3D 棋子的视觉高度一致，再乘以 pawnScale。</summary>
        public const float PawnReferenceHeight = 0.6f;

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

        // 未登记贴图的兜底底部裁剪比例（去掉底部水印）；已登记贴图使用各自的裁剪比例。
        const float PlatformSpriteBottomCut = 0.045f;

        struct PlatformSpriteMeta
        {
            // 顶面中心在原始图片中的归一化位置：AnchorX 从左向右，AnchorY 从上向下。
            public float AnchorX;
            public float AnchorY;
            // 有效台面最大宽度占整张贴图宽度的比例，用于把配置外半径换算成实际显示尺寸。
            public float WidthRatio;
            // 从底部裁掉的贴图比例（用于去掉底部水印，不能裁到平台本体）。
            public float BottomCut;
        }

        // 不同资源图的台面位置/宽度不一致（例如 pf_1_4、pf_2_2 是高底座造型，顶面在图片较上方），
        // 这里为每张台子图记录实际的顶面中心与有效宽度，保证棋子落在逻辑中心时视觉上正好站在台面中心。
        static readonly Dictionary<string, PlatformSpriteMeta> PlatformMeta = BuildPlatformMeta();

        static Dictionary<string, PlatformSpriteMeta> BuildPlatformMeta()
        {
            var map = new Dictionary<string, PlatformSpriteMeta>();
            AddPlatformMeta(map, "pf_1_1", 780f, 2048f, 0.767f, 0.045f);
            AddPlatformMeta(map, "pf_1_2", 840f, 2048f, 0.819f, 0.045f);
            AddPlatformMeta(map, "pf_1_3", 890f, 2048f, 0.740f, 0.045f);
            // 高底座造型：本体延伸到图片最底部，不能做底部裁剪，否则会切掉台子底部。
            AddPlatformMeta(map, "pf_1_4", 360f, 2048f, 0.931f, 0f);
            AddPlatformMeta(map, "pf_2_1", 840f, 2048f, 0.747f, 0.045f);
            AddPlatformMeta(map, "pf_2_2", 700f, 2048f, 0.944f, 0f);
            AddPlatformMeta(map, "pf_2_3", 748f, 2048f, 0.819f, 0.045f);
            AddPlatformMeta(map, "pf_2_4", 671f, 2048f, 0.830f, 0.045f);
            // 三角形顶面比整体轮廓略窄，宽度比例适当放大，让顶面在画面中略小于/贴合等边三角形判定区。
            // 三角形资源图的顶面中心在图片中并不居中，按实际顶面重心设置 AnchorX / AnchorY。
            AddPlatformMeta(map, "pf_3_1", 661f, 2048f, 0.700f, 0.045f, 0.4503f);
            AddPlatformMeta(map, "pf_3_2", 773f, 2048f, 0.724f, 0.045f, 0.4846f);
            AddPlatformMeta(map, "pf_3_3", 708f, 2048f, 0.818f, 0.045f, 0.5497f);
            AddPlatformMeta(map, "pf_gold", 580f, 1536f, 0.831f, 0.065f);
            return map;
        }

        static void AddPlatformMeta(Dictionary<string, PlatformSpriteMeta> map, string photoPath,
            float anchorRow, float imageHeight, float widthRatio, float bottomCut, float anchorX = 0.5f)
        {
            map[photoPath] = new PlatformSpriteMeta
            {
                AnchorX = anchorX,
                AnchorY = anchorRow / Mathf.Max(1f, imageHeight),
                WidthRatio = widthRatio,
                BottomCut = bottomCut,
            };
        }

        /// <summary>按 Resources/UI 下的配置名字加载台子图，按该资源图的实际顶面位置设置轴心并裁掉底部水印。</summary>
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
                Debug.LogWarning("[Visual] 未找到台子贴图 Resources/" + path + "，使用程序化贴图兜底。");
                return null;
            }

            float cut;
            float pivotX = 0.5f;
            float pivotY;
            PlatformSpriteMeta meta;
            if (PlatformMeta.TryGetValue(photoPath, out meta))
            {
                cut = meta.BottomCut;
                float kept = Mathf.Max(0.05f, 1f - cut);
                pivotX = Mathf.Clamp(meta.AnchorX, 0.01f, 0.99f);
                pivotY = Mathf.Clamp((kept - meta.AnchorY) / kept, 0.05f, 0.95f);
            }
            else
            {
                cut = PlatformSpriteBottomCut;
                pivotY = GetPlatformSpritePivotY(type);
            }

            cut = Mathf.Clamp(cut, 0f, 0.4f);
            var rect = new Rect(0f, texture.height * cut, texture.width, texture.height * (1f - cut));
            Sprite sprite = Sprite.Create(
                texture,
                rect,
                new Vector2(pivotX, pivotY),
                100f,
                0,
                SpriteMeshType.FullRect);

            PlatformCache[cacheKey] = sprite;
            return sprite;
        }

        /// <summary>
        /// 加载棋子贴图资源（GlobalConfig.pawnResourcePath）。
        /// path 可以是 Resources 下的完整路径（如 "UI/pawn_1"），也可以只写资源名（自动补 "UI/"）。
        /// 返回 null 表示未配置或未找到，调用方应回退到内置 3D 棋子。
        /// 贴图按 PawnReferenceHeight 归一化高度，这样 pawnScale 对贴图棋子和 3D 棋子的大小倍率一致。
        /// </summary>
        public static Sprite LoadPawnSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                return null;
            }

            string raw = resourcePath.Trim().Replace("\\", "/");
            if (raw.Length == 0)
            {
                return null;
            }

            Sprite cached;
            if (PawnCache.TryGetValue(raw, out cached) && cached != null)
            {
                return cached;
            }

            string path = raw;
            if (path.StartsWith("Resources/"))
            {
                path = path.Substring("Resources/".Length);
            }
            else if (!path.Contains("/"))
            {
                path = "UI/" + path;
            }

            string ext = System.IO.Path.GetExtension(path);
            if (!string.IsNullOrEmpty(ext))
            {
                path = path.Substring(0, path.Length - ext.Length);
            }

            Texture2D texture = Resources.Load<Texture2D>(path);
            if (texture == null)
            {
                Sprite imported = Resources.Load<Sprite>(path);
                if (imported != null)
                {
                    texture = imported.texture;
                }
            }

            if (texture == null || texture.height <= 0)
            {
                Debug.LogWarning("[Visual] 未找到棋子贴图 Resources/" + path + "，使用内置 3D 棋子。");
                return null;
            }

            float pixelsPerUnit = texture.height / PawnReferenceHeight;
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);
            PawnCache[raw] = sprite;
            return sprite;
        }

        /// <summary>台子贴图中“有效台面”大约占整张贴图宽度的比例，用于把配置尺寸换算成实际显示尺寸。</summary>
        public static float GetPlatformSpriteWidthRatio(string photoPath, PlatformType type)
        {
            PlatformSpriteMeta meta;
            if (!string.IsNullOrEmpty(photoPath) && PlatformMeta.TryGetValue(photoPath, out meta))
            {
                return meta.WidthRatio;
            }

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
