using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 关卡地形（正对相机的屏幕平面）：
    ///   - 下方：Sticker/hay 干草陆地（起点岸边），直接使用新 hay 资源图镜像平铺；
    ///   - 上方：Sticker/grass 青草陆地（终点岸边），岸线处用整张新 grass 资源图铺一条岸线剖面带，
    ///     贴图底部新增的层次感泥土正好位于水陆交界处，草地在其上方；更上方用同一张图的纯草区域镜像平铺填满；
    ///   - 中间：河流夹在两侧陆地正中间（关首河岸台中心线 ~ 关尾河岸台中心线），从左到右流动；
    ///   - 两侧陆地（hay / grass）严格裁切在岸线以内且完全不透明，河水只存在于两条岸线之间，
    ///     陆地范围内不会透出/叠加任何水；普通台子按屏幕投影全部落在两条岸线之间（生成时强制约束）。
    /// 所有纹理都按地形世界坐标采样，镜头移动时纹理不会跟着滑动。
    /// </summary>
    public class SceneLand : MonoBehaviour
    {
        /// <summary>终点青草岸线剖面带的世界高度（不宜过高，泥土层只比河面高出一点，图中裁掉水印后等比显示）。</summary>
        public const float GrassBankWorldSize = 1.8f;
        /// <summary>起点干草岸线处叠加的泥土剖面带世界高度（取自 grass 贴图底部的泥土层，给下方陆地与河流之间做出层次）。</summary>
        public const float HayBankHeight = 0.42f;
        /// <summary>青草内部填充与岸线剖面带草地部分的交叠羽化高度，用来消除两条陆地图层的拼接缝。</summary>
        const float GrassFillFade = 0.55f;
        /// <summary>
        /// AI 生成的 grass / hay 原图右下角带水印：采样时裁掉底部 12% 与 hay 右侧 30%，
        /// 水印只在最底部约 10% 且靠右，裁掉后不会在平铺时重复出现。V=0 为图底、1 为图顶。
        /// </summary>
        const float SourceCropBottomV = 0.12f;
        const float HaySourceUMax = 0.70f;
        /// <summary>grass 贴图泥土层顶边（草土交界附近）的 V 值，干草岸线泥土剖面带只取这段泥土。</summary>
        const float SoilLayerTopV = 0.37f;
        /// <summary>grass 贴图裁掉底部水印后，底部层次泥土占岸线剖面带高度的比例（实测约 0.29，取 0.30 留余量）。</summary>
        public const float GrassSoilFraction = 0.30f;
        /// <summary>终点岸线剖面带中泥土层的世界高度（从岸线往上，羊要落在这之上的草地区域）。</summary>
        public const float GrassSoilHeight = GrassBankWorldSize * GrassSoilFraction;
        /// <summary>纯草区域（新 grass 图上方约 60%）在贴图 V 方向的起始值，草地内部填充只采样这之上。</summary>
        const float GrassOnlyVMin = 0.42f;
        /// <summary>陆地无缝贴图每块平铺的世界尺寸（约屏幕宽度的 0.55 倍，保持资源图纹理比例与清晰度）。</summary>
        public float LandTileWorld { get; private set; }
        /// <summary>水面无缝贴图每块平铺的世界尺寸。</summary>
        public float WaterTileWorld { get; private set; }

        /// <summary>本关河流总长度（沿起点→终点方向的世界高度，用于统计展示）。</summary>
        public float RiverLength { get; private set; }
        /// <summary>河道水面厚度（世界单位，干草上岸线到青草下岸线）。</summary>
        public float RiverWidth { get; private set; }
        /// <summary>河水流动速度（世界单位/秒，方向从左到右）。</summary>
        public float FlowSpeed { get; private set; }

        const int FlowRippleCount = 12;
        const float RippleWindowHalf = 7.5f;
        /// <summary>地形画布始终保持在相机前方该深度处（正交相机下沿视线方向平移不改变屏幕投影），避免镜头前进时穿过画布导致场景消失/闪烁。</summary>
        const float TerrainCameraDepth = 8f;
        static readonly Color RippleColor = new Color(0.93f, 0.99f, 1f, 1f);

        class FlowRipple
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public float X;
            public float Y;
            public float Speed;
            public float Size;
            public float Life;
            public float Duration;
            public float Phase;
        }

        readonly List<FlowRipple> ripples = new List<FlowRipple>();
        Transform terrainCanvas;
        Vector3 originWorld;
        Vector3 camRightWorld;
        Vector3 camUpWorld;
        float hayShoreY;
        float grassShoreY;
        // 下方干草岸线泥土剖面带的顶边（= 实际可见河面的下边界），下岸浅水/泡沫波纹从这里开始算。
        float riverBottomY;
        System.Random flowRng;
        static readonly int TileSizeId = Shader.PropertyToID("_TileSize");
        static readonly int ShoreOriginId = Shader.PropertyToID("_ShoreOriginWS");
        static readonly int ShoreLandDirId = Shader.PropertyToID("_ShoreLandDirWS");
        static readonly int ShoreTangentId = Shader.PropertyToID("_ShoreTangentWS");
        static readonly int ShoreYId = Shader.PropertyToID("_ShoreY");
        static readonly int LandDirYId = Shader.PropertyToID("_LandDirY");
        static readonly int FillModeId = Shader.PropertyToID("_FillMode");
        static readonly int BankHeightId = Shader.PropertyToID("_BankHeight");
        static readonly int UvRectId = Shader.PropertyToID("_UvRect");
        static readonly int FadeHeightId = Shader.PropertyToID("_FadeHeight");
        static readonly int RiverMinYId = Shader.PropertyToID("_RiverMinY");
        static readonly int RiverMaxYId = Shader.PropertyToID("_RiverMaxY");
        static readonly int TerrainOriginId = Shader.PropertyToID("_TerrainOriginWS");
        static readonly int TerrainRightId = Shader.PropertyToID("_TerrainRightWS");
        static readonly int TerrainUpId = Shader.PropertyToID("_TerrainUpWS");

        public static SceneLand Create(Transform parent, PlatformData start, PlatformData end,
            IList<PlatformData> allPlatforms, int totalSteps, ConstConfig config)
        {
            if (parent == null || start == null || end == null)
            {
                return null;
            }

            var go = new GameObject("SceneLand");
            go.transform.SetParent(parent, false);
            var land = go.AddComponent<SceneLand>();
            land.Build(start, end, allPlatforms, totalSteps, config);
            return land;
        }

        void Build(PlatformData start, PlatformData end, IList<PlatformData> allPlatforms, int totalSteps, ConstConfig config)
        {
            Vector3 startWorld = IsoWorld.ToWorld(start.Center);
            Vector3 endWorld = IsoWorld.ToWorld(end.Center);
            Camera cam = Camera.main;
            Quaternion camRotation = cam != null ? cam.transform.rotation : Quaternion.identity;
            camRightWorld = camRotation * Vector3.right;
            camUpWorld = camRotation * Vector3.up;
            originWorld = startWorld;

            float orthoSize = cam != null ? cam.orthographicSize : 4.5f;
            float aspect = cam != null ? Mathf.Max(0.3f, cam.aspect) : 0.5625f;
            float viewHeight = orthoSize * 2f;
            float viewWidth = viewHeight * aspect;

            terrainCanvas = new GameObject("TerrainCanvas").transform;
            terrainCanvas.SetParent(transform, false);
            terrainCanvas.position = startWorld;
            terrainCanvas.rotation = camRotation;
            Shader.SetGlobalVector(TerrainOriginId, new Vector4(startWorld.x, startWorld.y, startWorld.z, 0f));
            Shader.SetGlobalVector(TerrainRightId, new Vector4(camRightWorld.x, camRightWorld.y, camRightWorld.z, 0f));
            Shader.SetGlobalVector(TerrainUpId, new Vector4(camUpWorld.x, camUpWorld.y, camUpWorld.z, 0f));

            Vector3 delta = endWorld - startWorld;
            var endLocal = new Vector2(Vector3.Dot(delta, camRightWorld), Vector3.Dot(delta, camUpWorld));
            float pathHeight = Mathf.Max(1f, endLocal.y);
            RiverLength = pathHeight;

            // 垂直布局：下方干草陆地 → 中间河流 → 上方青草陆地。
            // 两条岸线分别在关首 / 关尾河岸台的中心线上：河岸台一半在陆地、一半探入河面，
            // 所有普通台子的屏幕投影都严格落在两条岸线之间（PlatformGenerator 生成时约束），只会生成在河流里。
            hayShoreY = 0f;
            grassShoreY = Mathf.Max(0.8f, pathHeight);
            riverBottomY = hayShoreY + HayBankHeight; // 干草岸线泥土带的顶边，也是可见河面的下边界
            RiverWidth = Mathf.Max(0.8f, grassShoreY - riverBottomY);
            FlowSpeed = 0.95f;

            // 横向覆盖范围：按所有台子的屏幕水平分布 + 视野宽度余量。
            float minX = 0f;
            float maxX = 0f;
            if (allPlatforms != null)
            {
                for (int i = 0; i < allPlatforms.Count; i++)
                {
                    PlatformData platform = allPlatforms[i];
                    if (platform == null) continue;
                    Vector3 rel = IsoWorld.ToWorld(platform.Center) - startWorld;
                    float x = Vector3.Dot(rel, camRightWorld);
                    float r = platform.OuterRadiusWorld;
                    minX = Mathf.Min(minX, x - r);
                    maxX = Mathf.Max(maxX, x + r);
                }
            }

            float coverLeft = minX - viewWidth * 0.55f - 0.8f;
            float coverRight = maxX + viewWidth * 0.55f + 0.8f;
            float coverWidth = Mathf.Max(viewWidth, coverRight - coverLeft) + 2f;
            float coverCenterX = (coverLeft + coverRight) * 0.5f;

            // 镜像平铺的重复周期取约 0.85 个屏幕宽，减少画面里出现多个镜像对称轴的频率。
            LandTileWorld = viewWidth * 0.85f;
            WaterTileWorld = Mathf.Max(2.4f, viewWidth * 0.62f);

            AssetLibrary library = AssetLibrary.Instance;
            Material landFillMaterial = library != null ? library.landFillMaterial : null;
            Material riverFillMaterial = library != null ? library.riverFillMaterial : null;
            // 陆地直接使用 Sticker 下的新资源原图（grass / hay），材质变更后无需重新生成任何中间贴图；
            // 只有资产索引缺失时才回退到旧的预处理贴图。
            Sprite haySprite = library != null ? (library.hay != null ? library.hay : library.haySeamlessSprite) : null;
            Sprite grassSprite = library != null ? (library.grass != null ? library.grass : library.grassSeamlessSprite) : null;
            Sprite waterSeamless = library != null ? library.waterSeamlessSprite : null;
            bool grassIsOriginal = library != null && library.grass != null;

            // ---------------------------------------------------------------- 1. 中间河流（单个 Quad，世界坐标无缝平铺，自左向右流动）
            // 河流只铺在两条岸线之间，并向两侧陆地各多延伸 0.35（绘制在陆地之下，被不透明的陆地完全盖住，
            // 避免岸线处出现 1 像素缝隙；陆地范围里看不到任何河水）。
            Transform riverGo = CreateFillQuad("RiverFill", riverFillMaterial, waterSeamless,
                coverCenterX, hayShoreY - 0.35f, grassShoreY + 0.35f, coverWidth, 1, WaterTileWorld, waterSeamless != null);
            if (riverGo != null && riverFillMaterial != null)
            {
                // 水面流动方向：从左到右（Shader 直接按屏幕水平 +X 向右滚动 UV 与高光）。
                // 把可见河面的上下边界传给 Shader：只在河面内叠加靠岸浅水渐变与沿岸泡沫水线，增加河岸层次。
                ApplyRiverShore(riverGo.GetComponent<SpriteRenderer>(), riverBottomY, grassShoreY);
            }

            // ---------------------------------------------------------------- 2. 下方干草陆地（单个 Quad，岸线在 hayShoreY，向屏幕下方铺到视野外）
            // 使用新 hay 原图裁掉底部/右侧水印后的区域镜像平铺，按原图像素比例平铺不拉伸。
            float hayBottom = -viewHeight * 2.5f - 3f;
            float hayTileX = LandTileWorld * HaySourceUMax;
            float hayTileY = LandTileWorld * (1f - SourceCropBottomV);
            var hayUvRect = new Vector4(0f, SourceCropBottomV, HaySourceUMax, 1f);
            Transform hayGo = CreateFillQuad("LandFill_Hay", landFillMaterial, haySprite,
                coverCenterX, hayBottom, hayShoreY + 0.15f, coverWidth, 6, LandTileWorld, haySprite != null);
            if (hayGo != null)
            {
                var r = hayGo.GetComponent<SpriteRenderer>();
                ApplyLandFill(r, haySprite, 0, new Vector2(hayTileX, hayTileY), hayShoreY, -1f, 0f, hayUvRect, 0f);
            }

            // 干草岸线泥土剖面带：取 grass 贴图底部的泥土层铺在干草岸线上方（与青草岸线同款剖面，高度更矮），
            // 让下方陆地与河面之间也有“陆地顶面 → 泥土层 → 浅水/泡沫 → 河水”的层次，而不是平直一条线直接贴水。
            if (grassIsOriginal)
            {
                float soilKeptV = SoilLayerTopV - SourceCropBottomV;
                var hayBankUvRect = new Vector4(0f, SourceCropBottomV, 1f, SoilLayerTopV);
                float hayBankTileX = HayBankHeight / soilKeptV; // 保持原图像素宽高比
                Transform hayBankGo = CreateFillQuad("LandFill_HayBank", landFillMaterial, grassSprite,
                    coverCenterX, hayShoreY - 0.15f, hayShoreY + HayBankHeight, coverWidth, 6, HayBankHeight, true);
                if (hayBankGo != null)
                {
                    var r = hayBankGo.GetComponent<SpriteRenderer>();
                    ApplyLandFill(r, grassSprite, 2, new Vector2(hayBankTileX, HayBankHeight),
                        hayShoreY, 1f, HayBankHeight, hayBankUvRect, 0f);
                }
            }

            // ---------------------------------------------------------------- 3. 上方青草陆地：岸线剖面带 + 草地内部填充
            // 岸线带使用新 grass 原图（裁掉底部水印）：底部是层次感泥土，紧贴岸线；上部是草地，
            // 高度 GrassBankWorldSize 让泥土层只比河面高出一点；水平镜像平铺覆盖整幅画面。
            float grassBankTop = grassShoreY + (grassIsOriginal ? GrassBankWorldSize : 0f);
            if (grassIsOriginal)
            {
                float grassKeptV = 1f - SourceCropBottomV;
                var bankUvRect = new Vector4(0f, SourceCropBottomV, 1f, 1f);
                float bankTileX = GrassBankWorldSize / grassKeptV; // 保持原图像素宽高比
                Transform bankGo = CreateFillQuad("LandFill_GrassBank", landFillMaterial, grassSprite,
                    coverCenterX, grassShoreY - 0.15f, grassBankTop, coverWidth, 6, GrassBankWorldSize, true);
                if (bankGo != null)
                {
                    var r = bankGo.GetComponent<SpriteRenderer>();
                    ApplyLandFill(r, grassSprite, 2, new Vector2(bankTileX, GrassBankWorldSize),
                        grassShoreY, 1f, GrassBankWorldSize, bankUvRect, 0f);
                }
            }

            // 草地内部填充：只采样新 grass 图上方纯草区域（不含泥土剖面，也不含水印）。
            // 岸线带高度降低后它的顶边会出现在画面里：填充层向下与岸线带草地部分交叠 GrassFillFade 并做 alpha 羽化，
            // 交叠区下面是不透明的岸线带陆地，因此看不出拼接缝，也不会透出河水。
            float grassTop = endLocal.y + viewHeight * 2.5f + 3f;
            if (grassTop > grassBankTop + 0.01f)
            {
                float fade = grassIsOriginal ? GrassFillFade : 0f;
                var fillUvRect = new Vector4(0f, GrassOnlyVMin, 1f, 1f);
                var fillTile = new Vector2(LandTileWorld, LandTileWorld * (1f - GrassOnlyVMin));
                Transform grassGo = CreateFillQuad("LandFill_Grass", landFillMaterial, grassSprite,
                    coverCenterX, grassBankTop - fade, grassTop, coverWidth, 7, LandTileWorld, grassSprite != null);
                if (grassGo != null)
                {
                    var r = grassGo.GetComponent<SpriteRenderer>();
                    ApplyLandFill(r, grassSprite, grassIsOriginal ? 1 : 0, fillTile,
                        grassBankTop - fade, 1f, 0f, fillUvRect, fade);
                }
            }

            // 陆地与河流直接衔接：不叠加岸壁/湿沙/浅水/泡沫过渡层，岸线的层次感由新 grass 资源图自带的泥土层表现；
            // 两侧陆地严格裁切且不透明，河水只存在于两条岸线之间。

            float camX;
            float camY;
            CameraCanvasLocal(out camX, out camY);
            BuildFlowRipples(totalSteps, camX, camY);
            KeepTerrainInFront();
        }

        /// <summary>
        /// 把地形画布沿相机视线方向平移到相机前方固定深度 TerrainCameraDepth 处：
        /// 正交相机下沿视线方向平移不会改变任何屏幕位置，同时画布世界坐标原点同步写入 _TerrainOriginWS，
        /// 因此 Shader 的世界坐标采样结果不变；只是保证镜头无论前进多远，地形始终在近/远裁剪面之间正常渲染。
        /// </summary>
        void KeepTerrainInFront()
        {
            if (terrainCanvas == null)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 forward = cam.transform.forward;
            float planeDistance = Vector3.Dot(originWorld - cam.transform.position, forward);
            Vector3 position = originWorld + forward * (TerrainCameraDepth - planeDistance);
            if ((terrainCanvas.position - position).sqrMagnitude > 0.000001f)
            {
                terrainCanvas.position = position;
                Shader.SetGlobalVector(TerrainOriginId, new Vector4(position.x, position.y, position.z, 0f));
            }
        }

        void LateUpdate()
        {
            KeepTerrainInFront();
        }

        Transform CreateFillQuad(string name, Material material, Sprite textureSprite, float centerX,
            float yMin, float yMax, float width, int sortingOrder, float tileWorld, bool useCustomTexture)
        {
            if (material == null || SpriteFactory.WhiteSprite == null)
            {
                return null;
            }

            var go = new GameObject(name);
            go.transform.SetParent(terrainCanvas, false);
            go.transform.localPosition = new Vector3(centerX, (yMin + yMax) * 0.5f, 0f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(width, Mathf.Max(0.01f, yMax - yMin), 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = SpriteFactory.WhiteSprite;
            renderer.color = Color.white;
            renderer.sortingOrder = sortingOrder;
            renderer.sharedMaterial = material;

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            if (useCustomTexture && textureSprite != null)
            {
                block.SetTexture("_MainTex", textureSprite.texture);
            }

            block.SetVector(TileSizeId, new Vector4(tileWorld, tileWorld, 0f, 0f));
            renderer.SetPropertyBlock(block);
            return go.transform;
        }

        void ApplyLandFill(SpriteRenderer renderer, Sprite tileSprite, int fillMode, Vector2 tileWorld,
            float shoreY, float landDirY, float bankHeight, Vector4 uvRect, float fadeHeight)
        {
            if (renderer == null)
            {
                return;
            }

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            if (tileSprite != null)
            {
                block.SetTexture("_MainTex", tileSprite.texture);
            }

            block.SetVector(TileSizeId, new Vector4(tileWorld.x, tileWorld.y, 0f, 0f));
            block.SetFloat(ShoreYId, shoreY);
            block.SetFloat(LandDirYId, landDirY);
            block.SetFloat(FillModeId, fillMode);
            block.SetFloat(BankHeightId, bankHeight);
            block.SetVector(UvRectId, uvRect);
            block.SetFloat(FadeHeightId, fadeHeight);
            renderer.SetPropertyBlock(block);
        }

        void ApplyRiverShore(SpriteRenderer renderer, float bottomShoreY, float topShoreY)
        {
            if (renderer == null)
            {
                return;
            }

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetFloat(RiverMinYId, bottomShoreY);
            block.SetFloat(RiverMaxYId, topShoreY);
            renderer.SetPropertyBlock(block);
        }

        void BuildFlowRipples(int steps, float camX, float camY)
        {
            Sprite ringSprite = SpriteFactory.Ring;
            if (ringSprite == null)
            {
                return;
            }

            var rng = new System.Random(steps * 7919 + 104729);
            flowRng = new System.Random(steps * 3571 + 911);
            Transform rippleRoot = new GameObject("FlowRipples").transform;
            rippleRoot.SetParent(terrainCanvas, false);

            for (int i = 0; i < FlowRippleCount; i++)
            {
                var go = new GameObject("FlowRipple_" + i);
                go.transform.SetParent(rippleRoot, false);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = ringSprite;
                renderer.color = RippleColor;
                renderer.sortingOrder = 2;

                var ripple = new FlowRipple
                {
                    Transform = go.transform,
                    Renderer = renderer,
                };
                SpawnRipple(ripple, camX - RippleWindowHalf, camX + RippleWindowHalf, camY, rng);
                ripple.Life = ripple.Duration * (float)rng.NextDouble();
                ripples.Add(ripple);
            }
        }

        void SpawnRipple(FlowRipple ripple, float minX, float maxX, float camY, System.Random rng)
        {
            ripple.X = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
            // 远离两侧河岸台（河岸台半高约 0.45，避免白色水波圈贴到/压到陆地上的河岸台）。
            float bottom = riverBottomY + 0.35f;
            float top = grassShoreY - 0.55f;
            if (top < bottom)
            {
                top = bottom;
            }

            float centerY = Mathf.Clamp(camY, bottom, top);
            float halfBand = Mathf.Min(3.2f, Mathf.Max(0.05f, (top - bottom) * 0.5f));
            float minY = Mathf.Max(bottom, centerY - halfBand);
            float maxY = Mathf.Min(top, centerY + halfBand);
            ripple.Y = Mathf.Lerp(minY, Mathf.Max(minY, maxY), (float)rng.NextDouble());
            ripple.Speed = Mathf.Lerp(0.75f, 1.35f, (float)rng.NextDouble());
            ripple.Size = Mathf.Lerp(0.30f, 0.60f, (float)rng.NextDouble());
            ripple.Duration = Mathf.Lerp(1.5f, 2.4f, (float)rng.NextDouble());
            ripple.Phase = Mathf.Lerp(0f, Mathf.PI * 2f, (float)rng.NextDouble());
        }

        /// <summary>相机视线与地形画布平面的交点，在画布局部坐标（X=屏幕右，Y=屏幕上）中的坐标。</summary>
        void CameraCanvasLocal(out float localX, out float localY)
        {
            Camera cam = Camera.main;
            Vector3 point = originWorld;
            if (cam != null)
            {
                Vector3 forward = cam.transform.forward;
                Vector3 origin = cam.transform.position;
                float distance = Vector3.Dot(originWorld - origin, forward);
                point = origin + forward * distance;
            }

            Vector3 rel = point - originWorld;
            localX = Vector3.Dot(rel, camRightWorld);
            localY = Vector3.Dot(rel, camUpWorld);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || ripples.Count == 0)
            {
                return;
            }

            float camX;
            float camY;
            CameraCanvasLocal(out camX, out camY);
            System.Random rng = flowRng ?? (flowRng = new System.Random(911));
            for (int i = 0; i < ripples.Count; i++)
            {
                FlowRipple ripple = ripples[i];
                if (ripple.Transform == null || ripple.Renderer == null)
                {
                    continue;
                }

                ripple.Life += dt;
                // 从左到右流动：X 随时间增大。
                ripple.X += ripple.Speed * dt;
                if (ripple.Life >= ripple.Duration || ripple.X > camX + RippleWindowHalf + 2f || ripple.X < camX - RippleWindowHalf - 4f)
                {
                    SpawnRipple(ripple, camX - RippleWindowHalf - 3f, camX - RippleWindowHalf + 1f, camY, rng);
                }

                float t = Mathf.Clamp01(ripple.Life / ripple.Duration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                float scale = ripple.Size * Mathf.Lerp(0.4f, 2.2f, eased);
                ripple.Transform.localScale = new Vector3(scale, scale * 0.52f, 1f);
                float y = ripple.Y + Mathf.Sin(ripple.Life * 2.1f + ripple.Phase) * 0.06f;
                ripple.Transform.localPosition = new Vector3(ripple.X, y, 0f);

                Color color = RippleColor;
                color.a = Mathf.Sin(t * Mathf.PI) * (0.40f + 0.12f * Mathf.Sin(ripple.Life * 3f + ripple.Phase));
                ripple.Renderer.color = color;
            }
        }
    }
}
