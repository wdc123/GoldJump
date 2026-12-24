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

        /// <summary>按名字读取 Sticker 目录下的贴图（经 Resources/Config/AssetLibrary 索引）；找不到时回退旧 Resources/UI 路径。</summary>
        public static Sprite LoadStickerSprite(string key)
        {
            AssetLibrary library = AssetLibrary.Instance;
            if (library != null)
            {
                Sprite sprite = library.FindSticker(key);
                if (sprite != null)
                {
                    return sprite;
                }
            }

            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            string path = key.Trim().Replace("\\", "/");
            if (path.StartsWith("UI/"))
            {
                path = path.Substring(3);
            }

            return Resources.Load<Sprite>("UI/" + path);
        }

        /// <summary>河岸终点陆地（Sticker/land_up.png，上方陆地）。</summary>
        public static Sprite LandLush
        {
            get { return LoadStickerSprite("land_up"); }
        }

        /// <summary>河岸起点陆地（Sticker/land_down.png，下方陆地）。</summary>
        public static Sprite LandDry
        {
            get { return LoadStickerSprite("land_down"); }
        }

        /// <summary>河流条带（Sticker/river.png）。</summary>
        public static Sprite RiverSticker
        {
            get { return LoadStickerSprite("river"); }
        }

        static Sprite _whiteSprite;

        /// <summary>4x4 白色 Sprite：给岸线过渡层（ShoreTransition Shader）等按世界坐标程序化着色的 SpriteRenderer 当载体。</summary>
        public static Sprite WhiteSprite
        {
            get
            {
                if (_whiteSprite == null)
                {
                    var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false)
                    {
                        name = "Generated_White",
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear,
                    };
                    var pixels = new Color32[16];
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        pixels[i] = new Color32(255, 255, 255, 255);
                    }

                    texture.SetPixels32(pixels);
                    texture.Apply(false, false);
                    _whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f, 0,
                        SpriteMeshType.FullRect);
                }

                return _whiteSprite;
            }
        }

        static Sprite _shoreFoam;

        /// <summary>
        /// 岸线水陆过渡泡沫带（无 Shader 时的兜底）：一条带波浪起伏、边缘柔和渐隐、夹杂白色泡沫气泡的横向光带，
        /// 铺在岸边陆地与河水的交界处，配合岸边贴图的波浪形参差边缘，让陆地与河流的接触更柔和自然。
        /// </summary>
        public static Sprite ShoreFoam
        {
            get
            {
                if (_shoreFoam == null)
                {
                    _shoreFoam = CreateShoreFoamSprite();
                }

                return _shoreFoam;
            }
        }

        static Sprite CreateShoreFoamSprite()
        {
            const int width = 256;
            const int height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Generated_ShoreFoam",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float fy = y / (float)(height - 1) - 0.5f;
                for (int x = 0; x < width; x++)
                {
                    float fx = x / (float)(width - 1);
                    // 水岸线整体呈缓波起伏，叠加细碎波动。
                    float wave = Mathf.Sin(fx * Mathf.PI * 6f) * 0.07f
                                 + Mathf.Sin(fx * Mathf.PI * 14f + 1.3f) * 0.035f
                                 + Mathf.Sin(fx * Mathf.PI * 26f + 0.4f) * 0.018f;
                    float d = Mathf.Abs(fy - wave);
                    float soft = Mathf.Pow(Mathf.Clamp01(1f - d / 0.34f), 2f) * 0.5f;
                    float foam = Mathf.Pow(Mathf.Clamp01(1f - d / 0.14f), 1.6f) * 0.85f;
                    float bubbles = Mathf.Pow(Mathf.Max(0f,
                        Mathf.Sin(fx * 92f + fy * 35f) * Mathf.Sin(fx * 41f - fy * 27f + 1.7f)), 5f)
                        * Mathf.Clamp01(1f - d / 0.3f) * 0.85f;
                    // 边缘轻微羽化，避免出现一条笔直的色带。
                    float edgeFade = Mathf.Clamp01(fx * 14f) * Mathf.Clamp01((1f - fx) * 14f);
                    float alpha = Mathf.Clamp01(soft + foam + bubbles) * edgeFade;
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(214f, 255f, Mathf.Clamp01(foam + bubbles)));
                    byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(242f, 255f, Mathf.Clamp01(foam + bubbles)));
                    pixels[y * width + x] = new Color32(r, g, 255, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect);
        }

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
                AssetLibrary library = AssetLibrary.Instance;
                if (library != null && library.glowSprite != null)
                {
                    return library.glowSprite;
                }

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
                AssetLibrary library = AssetLibrary.Instance;
                if (library != null && library.ringSprite != null)
                {
                    return library.ringSprite;
                }

                if (_ring == null)
                {
                    _ring = CreateRingSprite();
                }

                return _ring;
            }
        }

        static Sprite _sparkle;

        /// <summary>四角星光：中心柔光 + 十字长星芒 + 对角短星芒，用于金色台子的闪烁星光和上升粒子。</summary>
        public static Sprite Sparkle
        {
            get
            {
                AssetLibrary library = AssetLibrary.Instance;
                if (library != null && library.sparkleSprite != null)
                {
                    return library.sparkleSprite;
                }

                if (_sparkle == null)
                {
                    _sparkle = CreateSparkleSprite();
                }

                return _sparkle;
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

        static Sprite _bankLandDry;
        static Sprite _bankLandLush;
        static Sprite _bankReeds;
        static Sprite _bankStone;
        static Sprite _bankLilyPad;

        /// <summary>
        /// 起点岸边（关首河岸台）的陆地：干枯发黄的草地，夹杂裸露泥土和枯草。
        /// 贴图上方约 12% 是水侧透明区域，轴心在水岸线中点；默认陆地在轴心下方，flipY 后陆地在轴心上方。
        /// </summary>
        public static Sprite BankLandDry
        {
            get
            {
                if (_bankLandDry == null)
                {
                    _bankLandDry = CreateBankLandSprite(false);
                }

                return _bankLandDry;
            }
        }

        /// <summary>
        /// 终点岸边（关尾河岸台）的陆地：茂密翠绿的草地，带草丛色块、密集草叶高光和较多小花。
        /// 贴图上方约 12% 是水侧透明区域，轴心在水岸线中点；默认陆地在轴心下方，flipY 后陆地在轴心上方。
        /// </summary>
        public static Sprite BankLandLush
        {
            get
            {
                if (_bankLandLush == null)
                {
                    _bankLandLush = CreateBankLandSprite(true);
                }

                return _bankLandLush;
            }
        }

        /// <summary>河岸台旁的芦苇丛（带蒲棒），底部为轴心。</summary>
        public static Sprite BankReeds
        {
            get
            {
                if (_bankReeds == null)
                {
                    _bankReeds = CreateBankReedsSprite();
                }

                return _bankReeds;
            }
        }

        /// <summary>河岸边的鹅卵石。</summary>
        public static Sprite BankStone
        {
            get
            {
                if (_bankStone == null)
                {
                    _bankStone = CreateBankStoneSprite();
                }

                return _bankStone;
            }
        }

        /// <summary>河岸边的荷叶（带缺口）。</summary>
        public static Sprite BankLilyPad
        {
            get
            {
                if (_bankLilyPad == null)
                {
                    _bankLilyPad = CreateBankLilyPadSprite();
                }

                return _bankLilyPad;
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
            Texture2D texture = null;
            AssetLibrary library = AssetLibrary.Instance;
            Sprite sticker = library != null ? library.FindSticker(key) : null;
            if (sticker != null)
            {
                texture = sticker.texture;
            }

            if (texture == null)
            {
                texture = Resources.Load<Texture2D>(path);
            }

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
                Debug.LogWarning("[Visual] 未找到道具图标 Sticker/" + key + "（或 Resources/" + path + "）");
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
                AssetLibrary library = AssetLibrary.Instance;
                if (library != null && library.softShadowSprite != null)
                {
                    return library.softShadowSprite;
                }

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
                    texture.Apply(false, false);
                    _softShadow = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                }

                return _softShadow;
            }
        }

        // ------------------------------------------------------------------ 台子出图规范
        // 所有台子贴图（含金色台子）统一按项目根目录《台子出图规范.md》出图，
        // 代码不再为单张图登记数据。检查脚本：项目根目录 python tool.py art。
        // 修改以下规范值时，要同步修改 tools/check_platform_art.py 和《台子出图规范.md》。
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
        // 美术按规范重新出图并通过 python tool.py art 检查后，删除对应行即可；全部删完后可删除整个表。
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
        // tool.py art --write-meta 会把每张图实测的顶面中心和宽度写进 Resources/Config/PlatformArtMeta.json，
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
            Texture2D texture = null;
            AssetLibrary library = AssetLibrary.Instance;
            Sprite sticker = library != null ? library.FindSticker(photoPath) : null;
            if (sticker != null)
            {
                texture = sticker.texture;
            }

            if (texture == null)
            {
                texture = Resources.Load<Texture2D>(path);
            }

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
                Debug.LogWarning("[Visual] 未找到台子贴图 Sticker/" + photoPath + "（或 Resources/" + path + "），使用程序化贴图兜底。");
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

            Texture2D texture = null;
            AssetLibrary library = AssetLibrary.Instance;
            Sprite sticker = library != null ? library.FindSticker(raw) : null;
            if (sticker != null)
            {
                texture = sticker.texture;
            }

            if (texture == null)
            {
                texture = Resources.Load<Texture2D>(path);
            }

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
                Debug.LogWarning("[Visual] 未找到棋子贴图 Sticker/" + raw + "（或 Resources/" + path + "），使用内置 3D 棋子。");
                return null;
            }

            float pixelsPerUnit = texture.height / PawnReferenceHeight;
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0f),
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
            texture.Apply(false, false);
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
            texture.Apply(false, false);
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
            texture.Apply(false, false);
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
            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        static Sprite CreateSparkleSprite()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Generated_Sparkle";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            float half = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs(x - center) / half;
                    float dy = Mathf.Abs(y - center) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - r * 1.35f), 2.6f);
                    float horizontal = Mathf.Pow(Mathf.Clamp01(1f - dy * 7f), 2f) * Mathf.Pow(Mathf.Clamp01(1f - dx), 3f);
                    float vertical = Mathf.Pow(Mathf.Clamp01(1f - dx * 7f), 2f) * Mathf.Pow(Mathf.Clamp01(1f - dy), 3f);
                    // 对角方向的短星芒，让星光更饱满。
                    float diagDist = Mathf.Abs(dx - dy) * 0.7071f;
                    float diagAlong = (dx + dy) * 0.7071f;
                    float diagonal = Mathf.Pow(Mathf.Clamp01(1f - diagDist * 13f), 2f)
                                     * Mathf.Pow(Mathf.Clamp01(1f - diagAlong / 0.6f), 3f);
                    float alpha = Mathf.Clamp01(core + horizontal + vertical + diagonal * 0.65f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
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

            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0f, 0f, 2, height), new Vector2(0.5f, 0.5f), height, 0, SpriteMeshType.FullRect);
        }

        // ------------------------------------------------------------------ 河岸台程序化贴图

        static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) + (uint)(y * 668265263) + (uint)(seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777215f;
            }
        }

        static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float fx = x - xi;
            float fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash01(xi, yi, seed);
            float b = Hash01(xi + 1, yi, seed);
            float c = Hash01(xi, yi + 1, seed);
            float d = Hash01(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static void BlendPixel(Color[] pixels, int width, int height, int x, int y, Color color, float coverage)
        {
            if ((uint)x >= (uint)width || (uint)y >= (uint)height)
            {
                return;
            }

            float sa = Mathf.Clamp01(color.a * coverage);
            if (sa <= 0f)
            {
                return;
            }

            int index = y * width + x;
            Color dst = pixels[index];
            float da = dst.a;
            float outA = sa + da * (1f - sa);
            if (outA <= 1e-5f)
            {
                return;
            }

            float inv = 1f / outA;
            pixels[index] = new Color(
                (color.r * sa + dst.r * da * (1f - sa)) * inv,
                (color.g * sa + dst.g * da * (1f - sa)) * inv,
                (color.b * sa + dst.b * da * (1f - sa)) * inv,
                outA);
        }

        /// <summary>画一段两端半径不同的胶囊（抗锯齿），用于草叶、茎秆、蒲棒。</summary>
        static void DrawCapsule(Color[] pixels, int width, int height, Vector2 a, Vector2 b, float radiusA, float radiusB, Color color)
        {
            float maxR = Mathf.Max(radiusA, radiusB) + 1.5f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - maxR));
            int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + maxR));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - maxR));
            int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + maxR));
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = len2 > 1e-4f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
                    float radius = Mathf.Lerp(radiusA, radiusB, t);
                    float d = Vector2.Distance(p, a + ab * t);
                    float coverage = Mathf.Clamp01(radius + 0.5f - d);
                    if (coverage > 0f)
                    {
                        BlendPixel(pixels, width, height, x, y, color, coverage);
                    }
                }
            }
        }

        static Sprite CreateBankLandSprite(bool lush)
        {
            const int size = 512;
            // 水岸线在贴图高度上的平均位置（0 底、1 顶），也是 Sprite 的轴心高度。
            const float ShoreV = 0.88f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = lush ? "Generated_BankLand_Lush" : "Generated_BankLand_Dry",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[size * size];
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color foamA = new Color(0.93f, 0.98f, 1f, 1f);
            Color foamB = new Color(1f, 1f, 1f, 1f);
            // 水岸沙滩：终点青草地更湿润，起点干草地偏干黄。
            Color wetDark = lush ? new Color(0.56f, 0.47f, 0.34f, 1f) : new Color(0.52f, 0.44f, 0.32f, 1f);
            Color wetLight = lush ? new Color(0.70f, 0.60f, 0.44f, 1f) : new Color(0.67f, 0.58f, 0.43f, 1f);
            Color dryDark = lush ? new Color(0.70f, 0.61f, 0.45f, 1f) : new Color(0.65f, 0.56f, 0.40f, 1f);
            Color dryLight = lush ? new Color(0.88f, 0.80f, 0.61f, 1f) : new Color(0.86f, 0.78f, 0.58f, 1f);
            // 草色：终点是茂密翠绿的青草，起点是干枯发黄的枯草。
            Color grassDark = lush ? new Color(0.20f, 0.49f, 0.20f, 1f) : new Color(0.50f, 0.45f, 0.23f, 1f);
            Color grassLight = lush ? new Color(0.48f, 0.82f, 0.31f, 1f) : new Color(0.78f, 0.70f, 0.41f, 1f);
            Color grassBlade = lush ? new Color(0.72f, 0.94f, 0.42f, 1f) : new Color(0.91f, 0.83f, 0.55f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float shore = ShoreV
                                  + 0.022f * Mathf.Sin(u * 9.5f + 0.8f)
                                  + 0.014f * Mathf.Sin(u * 21f + 2.3f)
                                  + 0.006f * Mathf.Sin(u * 47f + 0.2f);
                    if (v >= shore)
                    {
                        // 水侧透明，露出下面的河面。
                        pixels[y * size + x] = clear;
                        continue;
                    }

                    float depth = shore - v; // 从水岸线往陆地里面（贴图下方）的深度
                    float n1 = ValueNoise(u * 16f + 3f, v * 12f + 7f, 131);
                    float n2 = ValueNoise(u * 48f + 1f, v * 36f + 5f, 137);
                    Color col;

                    if (depth < 0.004f)
                    {
                        // 水岸线最边缘的细白浪边。
                        col = Color.Lerp(foamA, foamB, n2);
                        col.a = Mathf.Clamp01(depth / 0.004f);
                    }
                    else if (depth < 0.013f + n2 * 0.004f)
                    {
                        // 水边白沫。
                        float k = Mathf.InverseLerp(0.004f, 0.017f, depth);
                        col = Color.Lerp(foamB, foamA, k * 0.7f);
                        col.a = 1f;
                    }
                    else if (depth < 0.034f + n1 * 0.008f)
                    {
                        // 被水打湿的深色沙岸。
                        float k = Mathf.InverseLerp(0.013f, 0.042f, depth);
                        col = Color.Lerp(wetDark, wetLight, k);
                        col *= 0.92f + 0.16f * n1;
                        col.a = 1f;
                    }
                    else if (depth < 0.070f + n1 * 0.014f)
                    {
                        // 干沙滩：从草图边缘的泥土过渡到浅色沙粒。
                        float k = Mathf.InverseLerp(0.034f, 0.084f, depth);
                        col = Color.Lerp(wetLight, dryLight, Mathf.SmoothStep(0f, 1f, k));
                        col *= 0.92f + 0.16f * n1;
                        if (Hash01(x / 3, y / 3, 139) > 0.93f)
                        {
                            col = Color.Lerp(col, dryDark, 0.5f);
                        }

                        col.a = 1f;
                    }
                    else
                    {
                        float g = ValueNoise(u * 20f + 2f, v * 16f + 9f, 149);
                        col = Color.Lerp(grassDark, grassLight, g);
                        float patch = ValueNoise(u * 5f + 2f, v * 4f + 9f, 157);
                        col *= 0.90f + 0.20f * patch;

                        // 从岸边往陆地深处延伸的小路（位于台子正下方，被台子挡住一部分）。
                        float pathCenter = 0.5f + 0.035f * Mathf.Sin((0.9f - v) * 12f);
                        float pathDist = Mathf.Abs(u - pathCenter);
                        float pathHalf = 0.040f + 0.008f * Mathf.Sin(v * 30f) + (n1 - 0.5f) * 0.008f;
                        float pathBlend = Mathf.Clamp01((pathHalf - pathDist) / 0.008f)
                                          * Mathf.Clamp01((depth - 0.078f) / 0.02f);
                        if (pathBlend > 0f)
                        {
                            Color pathCol = lush
                                ? Color.Lerp(new Color(0.76f, 0.68f, 0.50f, 1f), new Color(0.88f, 0.80f, 0.62f, 1f), n2)
                                : Color.Lerp(new Color(0.68f, 0.59f, 0.42f, 1f), new Color(0.80f, 0.71f, 0.53f, 1f), n2);
                            pathCol *= 0.94f + 0.12f * n1;
                            col = Color.Lerp(col, pathCol, pathBlend * 0.92f);
                        }

                        if (pathBlend < 0.3f)
                        {
                            if (lush)
                            {
                                // 青草地：深色草窝 + 密集的亮草叶高光。
                                float clump = ValueNoise(u * 34f + 5f, v * 28f + 3f, 151);
                                if (clump > 0.68f)
                                {
                                    col = Color.Lerp(col, grassDark, Mathf.Clamp01((clump - 0.68f) * 1.4f));
                                }

                                if (Hash01(x / 2, y / 2, 163) > 0.84f)
                                {
                                    col = Color.Lerp(col, grassBlade, 0.42f);
                                }
                            }
                            else
                            {
                                // 枯草地：成片的裸露泥土 + 稀疏枯草茎 + 暗色枯草斑。
                                float bare = ValueNoise(u * 7f + 4f, v * 6f + 1f, 151);
                                float bareBlend = Mathf.Clamp01((bare - 0.52f) / 0.14f);
                                Color earth = Color.Lerp(new Color(0.56f, 0.47f, 0.32f, 1f),
                                    new Color(0.73f, 0.64f, 0.46f, 1f), n1);
                                col = Color.Lerp(col, earth, bareBlend * 0.7f);

                                if (Hash01(x / 2, y / 2, 163) > 0.86f)
                                {
                                    col = Color.Lerp(col, grassBlade, 0.38f);
                                }

                                if (Hash01(x / 2, y / 2, 169) > 0.94f)
                                {
                                    col *= 0.90f;
                                }
                            }
                        }

                        int cx = x / 7;
                        int cy = y / 7;
                        float flowerThreshold = lush ? 0.982f : 0.997f;
                        if (pathBlend < 0.2f && depth > 0.10f && Hash01(cx, cy, 167) > flowerThreshold)
                        {
                            float fx = x % 7 - 3f;
                            float fy = y % 7 - 3f;
                            float fd = fx * fx + fy * fy;
                            if (fd <= 7.5f)
                            {
                                float fh = Hash01(cx, cy, 173);
                                Color flower;
                                if (lush)
                                {
                                    flower = fh < 0.45f
                                        ? new Color(1f, 0.97f, 0.82f, 1f)
                                        : fh < 0.8f ? new Color(1f, 0.82f, 0.86f, 1f) : new Color(1f, 0.90f, 0.42f, 1f);
                                }
                                else
                                {
                                    flower = new Color(0.92f, 0.88f, 0.74f, 1f);
                                }

                                col = lush && fd < 2.2f ? new Color(1f, 0.86f, 0.32f, 1f) : flower;
                            }
                        }

                        col.a = 1f;
                    }

                    pixels[y * size + x] = col;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, ShoreV), 100f, 0, SpriteMeshType.FullRect);
        }

        static Sprite CreateBankReedsSprite()
        {
            const int width = 128;
            const int height = 256;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Generated_BankReeds",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[width * height];
            Color leafDark = new Color(0.22f, 0.48f, 0.22f, 1f);
            Color leafMid = new Color(0.34f, 0.62f, 0.28f, 1f);
            Color leafLight = new Color(0.48f, 0.76f, 0.34f, 1f);
            Color stem = new Color(0.38f, 0.60f, 0.26f, 1f);
            Color cattail = new Color(0.36f, 0.20f, 0.10f, 1f);
            Color cattailLight = new Color(0.58f, 0.35f, 0.18f, 0.65f);

            // 后层深色叶片向两侧散开。
            DrawCapsule(pixels, width, height, new Vector2(60f, 6f), new Vector2(18f, 110f), 5.5f, 1.2f, leafDark);
            DrawCapsule(pixels, width, height, new Vector2(68f, 6f), new Vector2(112f, 105f), 5.5f, 1.2f, leafDark);
            DrawCapsule(pixels, width, height, new Vector2(58f, 8f), new Vector2(8f, 150f), 5f, 1f, leafMid);
            DrawCapsule(pixels, width, height, new Vector2(70f, 8f), new Vector2(122f, 145f), 5f, 1f, leafMid);
            DrawCapsule(pixels, width, height, new Vector2(62f, 10f), new Vector2(30f, 185f), 4.2f, 0.9f, leafLight);
            DrawCapsule(pixels, width, height, new Vector2(66f, 10f), new Vector2(96f, 195f), 4.2f, 0.9f, leafLight);

            // 细长茎秆。
            DrawCapsule(pixels, width, height, new Vector2(52f, 4f), new Vector2(46f, 190f), 2.2f, 1.8f, stem);
            DrawCapsule(pixels, width, height, new Vector2(64f, 4f), new Vector2(66f, 232f), 2.2f, 1.8f, stem);
            DrawCapsule(pixels, width, height, new Vector2(76f, 4f), new Vector2(84f, 200f), 2.2f, 1.8f, stem);
            DrawCapsule(pixels, width, height, new Vector2(40f, 4f), new Vector2(24f, 165f), 1.8f, 1.4f, stem);
            DrawCapsule(pixels, width, height, new Vector2(88f, 4f), new Vector2(104f, 170f), 1.8f, 1.4f, stem);

            // 蒲棒（棕色圆柱）及高光。
            DrawCapsule(pixels, width, height, new Vector2(46f, 192f), new Vector2(45f, 225f), 6.5f, 6.5f, cattail);
            DrawCapsule(pixels, width, height, new Vector2(66f, 212f), new Vector2(66f, 246f), 7f, 7f, cattail);
            DrawCapsule(pixels, width, height, new Vector2(84f, 202f), new Vector2(86f, 232f), 6.5f, 6.5f, cattail);
            DrawCapsule(pixels, width, height, new Vector2(44f, 196f), new Vector2(43.5f, 222f), 2f, 2f, cattailLight);
            DrawCapsule(pixels, width, height, new Vector2(63.5f, 216f), new Vector2(63.5f, 243f), 2.2f, 2.2f, cattailLight);
            DrawCapsule(pixels, width, height, new Vector2(82f, 205f), new Vector2(83.5f, 229f), 2f, 2f, cattailLight);

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.02f), 100f, 0, SpriteMeshType.FullRect);
        }

        static Sprite CreateBankStoneSprite()
        {
            const int width = 64;
            const int height = 48;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Generated_BankStone",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[width * height];
            Color dark = new Color(0.38f, 0.42f, 0.46f, 1f);
            Color mid = new Color(0.60f, 0.64f, 0.68f, 1f);
            Color light = new Color(0.86f, 0.88f, 0.89f, 1f);

            for (int y = 0; y < height; y++)
            {
                float v = ((y + 0.5f) / height) * 2f - 1f;
                for (int x = 0; x < width; x++)
                {
                    float u = ((x + 0.5f) / width) * 2f - 1f;
                    float ang = Mathf.Atan2(v, u);
                    float edge = 1f + 0.07f * Mathf.Sin(ang * 3f + 0.9f) + 0.04f * Mathf.Sin(ang * 5f + 2.4f);
                    float t = Mathf.Sqrt(u * u + v * v) / edge;
                    float alpha = Mathf.Clamp01((1f - t) / 0.07f);
                    if (alpha <= 0f)
                    {
                        pixels[y * width + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }

                    float n = ValueNoise(u * 3f + 7f, v * 3f + 2f, 61);
                    float hl = Mathf.Clamp01(0.5f - u * 0.35f + v * 0.45f);
                    Color col = Color.Lerp(dark, mid, Mathf.Clamp01(hl + 0.35f));
                    col = Color.Lerp(col, light, Mathf.Clamp01((hl - 0.55f) * 2.2f));
                    if (ValueNoise(u * 8f + 1f, v * 8f + 4f, 67) > 0.78f)
                    {
                        col *= 0.9f;
                    }

                    col *= 0.9f + 0.2f * n;
                    col.a = alpha;
                    pixels[y * width + x] = col;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        static Sprite CreateBankLilyPadSprite()
        {
            const int width = 96;
            const int height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Generated_BankLilyPad",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[width * height];
            Color edgeColor = new Color(0.18f, 0.45f, 0.22f, 1f);
            Color centerColor = new Color(0.44f, 0.74f, 0.34f, 1f);
            Color veinColor = new Color(0.62f, 0.85f, 0.45f, 1f);

            for (int y = 0; y < height; y++)
            {
                float v = ((y + 0.5f) / height) * 2f - 1f;
                for (int x = 0; x < width; x++)
                {
                    float u = ((x + 0.5f) / width) * 2f - 1f;
                    float ang = Mathf.Atan2(v, u);
                    float edge = 1f + 0.03f * Mathf.Sin(ang * 5f + 0.6f);
                    float t = Mathf.Sqrt(u * u + v * v) / edge;
                    float alpha = Mathf.Clamp01((1f - t) / 0.07f);
                    if (alpha <= 0f)
                    {
                        pixels[y * width + x] = new Color(0f, 0f, 0f, 0f);
                        continue;
                    }

                    // 朝右上方的 V 形缺口。
                    float nu = u * 0.90f + v * 0.436f;
                    float nv = -u * 0.436f + v * 0.90f;
                    if (nu > 0f)
                    {
                        float notchHalf = 0.045f + 0.16f * Mathf.Clamp01(nu);
                        alpha *= Mathf.Clamp01((Mathf.Abs(nv) - notchHalf) / 0.035f);
                        if (alpha <= 0f)
                        {
                            pixels[y * width + x] = new Color(0f, 0f, 0f, 0f);
                            continue;
                        }
                    }

                    Color col = Color.Lerp(centerColor, edgeColor, Mathf.SmoothStep(0f, 1f, t * t));
                    float vein = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 4f + 0.25f)), 16f);
                    col = Color.Lerp(col, veinColor, vein * 0.5f);
                    float shade = Mathf.Lerp(0.88f, 1.08f, Mathf.Clamp01(0.5f - u * 0.30f + v * 0.30f));
                    col.r *= shade;
                    col.g *= shade;
                    col.b *= shade;
                    col.a = alpha;
                    pixels[y * width + x] = col;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }
    }
}
