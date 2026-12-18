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

        static Sprite _softShadow;
        static readonly Dictionary<string, Sprite> ItemIconCache = new Dictionary<string, Sprite>();

        /// <summary>道具图标底部裁掉的比例：AI 出图右下角带不透明水印（约第 1450~1505 行 / 1536），加载时裁掉。</summary>
        public const float ItemIconBottomCut = 0.06f;

        /// <summary>按 ItemConfig.PhotoPath 加载 Resources/UI 下的道具图标，裁掉底部水印区域。找不到返回 null。</summary>
        public static Sprite LoadItemIcon(string photoPath)
        {
            if (string.IsNullOrEmpty(photoPath))
            {
                return null;
            }

            string key = photoPath.Trim();
            Sprite cached;
            if (ItemIconCache.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            string path = "UI/" + key;
            Texture2D texture = Resources.Load<Texture2D>(path);
            if (texture == null)
            {
                Sprite imported = Resources.Load<Sprite>(path);
                if (imported != null)
                {
                    texture = imported.texture;
                }
            }

            if (texture == null)
            {
                Debug.LogWarning("[Visual] 未找到道具图标 Resources/" + path);
                return null;
            }

            float cut = Mathf.Round(texture.height * ItemIconBottomCut);
            var rect = new Rect(0f, cut, texture.width, texture.height - cut);
            Sprite sprite = Sprite.Create(texture, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = key;
            ItemIconCache[key] = sprite;
            return sprite;
        }

        /// <summary>棋子影子：白色柔边圆（中心不透明、边缘渐隐），颜色和透明度由 SpriteRenderer.color 控制。</summary>
        public static Sprite SoftShadow
        {
            get
            {
                if (_softShadow == null)
                {
                    const int size = 64;
                    var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                    {
                        name = "SoftShadow",
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear,
                    };
                    var pixels = new Color32[size * size];
                    float half = (size - 1) * 0.5f;
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            float dx = (x - half) / half;
                            float dy = (y - half) / half;
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            float t = Mathf.Clamp01((d - 0.45f) / 0.55f);
                            float a = 1f - t * t * (3f - 2f * t);
                            pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                        }
                    }

                    texture.SetPixels32(pixels);
                    texture.Apply(false, true);
                    _softShadow = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                }

                return _softShadow;
            }
        }

        // ------------------------------------------------------------------ 台子出图规范
        // 所有台子贴图（含金色台子）统一按项目根目录《台子出图规范.md》出图，
        // 代码不再为单张图登记数据。检查脚本：项目根目录 python check_platform_art.py。
        // 修改以下规范值时，要同步修改 check_platform_art.py 和《台子出图规范.md》。
        /// <summary>规范画布宽度（像素）。</summary>
        public const float ArtCanvasWidth = 1152f;
        /// <summary>规范画布高度（像素）。</summary>
        public const float ArtCanvasHeight = 2048f;
        /// <summary>顶面中心横坐标占画布宽度的比例（从左往右）。</summary>
        public const float ArtAnchorX = 0.5f;
        /// <summary>顶面中心纵坐标占画布高度的比例（从上往下），即第 900 行。</summary>
        public const float ArtAnchorY = 900f / 2048f;
        /// <summary>顶面在屏幕水平方向的宽度占画布宽度的比例（691 像素）。</summary>
        public const float ArtTopWidthRatio = 0.6f;
        /// <summary>底部留空区域占画布高度的比例（约 100 像素），加载时裁掉，用于去除水印。</summary>
        public const float ArtBottomCut = 0.045f;

        struct PlatformSpriteMeta
        {
            // 顶面中心在原始图片中的归一化位置：AnchorX 从左向右，AnchorY 从上向下。
            public float AnchorX;
            public float AnchorY;
            // 顶面在屏幕水平方向的宽度占整张贴图宽度的比例。
            public float WidthRatio;
            // 从底部裁掉的贴图比例。
            public float BottomCut;
            // 不透明内容的包围盒（归一化，从左 / 从上计）。HasCrop 时只用这块区域生成 Sprite，透明部分不参与渲染。
            public bool HasCrop;
            public float CropLeft;
            public float CropTop;
            public float CropRight;
            public float CropBottom;
        }

        static readonly PlatformSpriteMeta SpecMeta = new PlatformSpriteMeta
        {
            AnchorX = ArtAnchorX,
            AnchorY = ArtAnchorY,
            WidthRatio = ArtTopWidthRatio,
            BottomCut = ArtBottomCut,
        };

        // 【过渡期兼容】以下旧贴图不符合出图规范，暂时保留实测数据，保证替换前显示与判定一致。
        // 美术按规范重新出图并通过 check_platform_art.py 检查后，删除对应行即可；全部删完后可删除整个表。
        // 新资源不要再往这里加。
        static readonly Dictionary<string, PlatformSpriteMeta> LegacyMeta = BuildLegacyMeta();

        static Dictionary<string, PlatformSpriteMeta> BuildLegacyMeta()
        {
            // 2026-12-17：旧图已全部按规范重出，表已清空。仅在临时引入不合规贴图时使用，例如：
            // AddLegacy(map, "pf_x_x", 顶面中心行号, 顶面宽度占比, 顶面中心横向占比);
            var map = new Dictionary<string, PlatformSpriteMeta>();
            return map;
        }

        static void AddLegacy(Dictionary<string, PlatformSpriteMeta> map, string photoPath,
            float anchorRow, float widthRatio, float anchorX = 0.5f)
        {
            map[photoPath] = new PlatformSpriteMeta
            {
                AnchorX = anchorX,
                AnchorY = anchorRow / ArtCanvasHeight,
                WidthRatio = widthRatio,
                BottomCut = ArtBottomCut,
            };
        }

        static PlatformSpriteMeta GetMeta(string photoPath)
        {
            PlatformSpriteMeta meta;
            if (!string.IsNullOrEmpty(photoPath) && LegacyMeta.TryGetValue(photoPath, out meta))
            {
                return meta;
            }

            if (!string.IsNullOrEmpty(photoPath) && MeasuredMeta.TryGetValue(photoPath.Trim(), out meta))
            {
                return meta;
            }

            return SpecMeta;
        }

        // ------------------------------------------------------------------ 实测对齐
        // 出图允许 ±15 像素的中心误差和 ±3% 的宽度误差，直接按规范值放置时落点中心会和贴图顶面中心差几个像素。
        // check_platform_art.py --write-meta 会把每张图实测的顶面中心和宽度写进 Resources/Config/PlatformArtMeta.json，
        // 这里按实测值设置轴心和缩放，让逻辑中心（落点判定圆心、棋子站立点）正好落在贴图顶面中心。没有记录的图按规范值。

        [System.Serializable]
        class ArtMetaItem
        {
            public string PhotoPath;
            public float AnchorX;
            public float AnchorY;
            public float WidthRatio;
            public float CropLeft;
            public float CropTop;
            public float CropRight;
            public float CropBottom;
        }

        [System.Serializable]
        class ArtMetaList
        {
            public ArtMetaItem[] items;
        }

        static Dictionary<string, PlatformSpriteMeta> _measuredMeta;

        static Dictionary<string, PlatformSpriteMeta> MeasuredMeta
        {
            get
            {
                if (_measuredMeta == null)
                {
                    _measuredMeta = LoadMeasuredMeta();
                }

                return _measuredMeta;
            }
        }

        static Dictionary<string, PlatformSpriteMeta> LoadMeasuredMeta()
        {
            var map = new Dictionary<string, PlatformSpriteMeta>();
            var asset = Resources.Load<TextAsset>("Config/PlatformArtMeta");
            if (asset == null)
            {
                return map;
            }

            ArtMetaList list = null;
            try
            {
                list = JsonUtility.FromJson<ArtMetaList>(asset.text);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Visual] PlatformArtMeta.json 解析失败，台子按规范值对齐：" + e.Message);
            }

            if (list == null || list.items == null)
            {
                return map;
            }

            foreach (ArtMetaItem item in list.items)
            {
                if (item == null || string.IsNullOrEmpty(item.PhotoPath))
                {
                    continue;
                }

                // 实测值明显异常（识别失败）时忽略，按规范值。
                bool sane = item.AnchorX > 0.3f && item.AnchorX < 0.7f
                            && item.AnchorY > 0.25f && item.AnchorY < 0.6f
                            && item.WidthRatio > 0.3f && item.WidthRatio < 0.9f;
                if (!sane)
                {
                    Debug.LogWarning("[Visual] PlatformArtMeta 中 " + item.PhotoPath + " 的实测值异常，按规范值对齐。");
                    continue;
                }

                map[item.PhotoPath.Trim()] = new PlatformSpriteMeta
                {
                    AnchorX = item.AnchorX,
                    AnchorY = item.AnchorY,
                    WidthRatio = item.WidthRatio,
                    BottomCut = ArtBottomCut,
                    HasCrop = item.CropRight > item.CropLeft && item.CropBottom > item.CropTop
                              && item.CropLeft <= item.AnchorX && item.AnchorX <= item.CropRight
                              && item.CropTop <= item.AnchorY && item.AnchorY <= item.CropBottom,
                    CropLeft = item.CropLeft,
                    CropTop = item.CropTop,
                    CropRight = item.CropRight,
                    CropBottom = Mathf.Min(item.CropBottom, 1f - ArtBottomCut),
                };
            }

            return map;
        }

        /// <summary>按 Resources/UI 下的配置名字加载台子图：轴心放在规范规定的顶面中心，并裁掉底部留空区域。</summary>
        public static Sprite LoadPlatformSprite(string photoPath, PlatformType type)
        {
            if (string.IsNullOrEmpty(photoPath))
            {
                return null;
            }

            string cacheKey = photoPath;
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

            if (!Mathf.Approximately(texture.width * ArtCanvasHeight, texture.height * ArtCanvasWidth))
            {
                Debug.LogWarning("[Visual] 台子贴图 " + photoPath + " 尺寸 " + texture.width + "x" + texture.height
                                 + " 不符合出图规范的 " + ArtCanvasWidth + "x" + ArtCanvasHeight + " 比例，显示位置可能偏移。");
            }

            PlatformSpriteMeta meta = GetMeta(photoPath);
            if (meta.HasCrop)
            {
                // 只取不透明内容的包围盒（约为整张图的 1/4），轴心仍是顶面中心。纹理坐标从左下角起算。
                float w = texture.width;
                float h = texture.height;
                float x0 = meta.CropLeft * w;
                float x1 = meta.CropRight * w;
                float y0 = (1f - meta.CropBottom) * h;
                float y1 = (1f - meta.CropTop) * h;
                var cropRect = new Rect(x0, y0, x1 - x0, y1 - y0);
                var cropPivot = new Vector2((meta.AnchorX * w - x0) / cropRect.width,
                    ((1f - meta.AnchorY) * h - y0) / cropRect.height);
                Sprite cropped = Sprite.Create(texture, cropRect, cropPivot, 100f, 0, SpriteMeshType.FullRect);
                PlatformCache[cacheKey] = cropped;
                return cropped;
            }

            float cut = Mathf.Clamp(meta.BottomCut, 0f, 0.4f);
            float kept = Mathf.Max(0.05f, 1f - cut);
            float pivotX = Mathf.Clamp(meta.AnchorX, 0.01f, 0.99f);
            float pivotY = Mathf.Clamp((kept - meta.AnchorY) / kept, 0.05f, 0.95f);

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
        /// 加载棋子贴图资源（ConstConfig.pawnResourcePath）。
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

        /// <summary>台子贴图中顶面水平宽度占整张贴图宽度的比例（规范值 0.6，过渡期旧图用实测值）。</summary>
        /// <summary>顶面宽度占 Sprite 宽度的比例（Sprite 按包围盒裁剪过时，按裁剪后的宽度算）。</summary>
        public static float GetPlatformSpriteWidthRatio(string photoPath, PlatformType type)
        {
            PlatformSpriteMeta meta = GetMeta(photoPath);
            return meta.HasCrop ? meta.WidthRatio / (meta.CropRight - meta.CropLeft) : meta.WidthRatio;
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
