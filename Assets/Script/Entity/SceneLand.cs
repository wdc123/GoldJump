using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 关卡地形（正对相机的屏幕平面），效果参考 Assets/Sticker/demo.png：
    ///   - 上方：Sticker/land_up 终点陆地。整张图按原比例铺在终点岸线处：上半是草地、中间是泥土崖壁，
    ///     崖壁底部不规则的透明边缘正好压在岸线上，河水从崖壁脚下露出来；更上方用图里的草地区域镜像平铺填满；
    ///   - 下方：Sticker/land_down 起点陆地。图里不规则的沙土岸边压在起点岸线上，更下方用图里的沙土区域镜像平铺；
    ///     河水会周期性缓慢冲上这条沙土岸边再退回去，退水后岸边留下一圈湿润的深色（LandFill Shader 的 Swash）；
    ///   - 中间：河流用 Sticker/river 里的水面重复平铺，从左到右缓慢流动。关首 / 关尾河岸台也都立在河里：
    ///     起点岸线在关首台台身入水处下方 startShoreGap，终点岸线（崖脚）在关尾台台面后沿上方 endShoreGap（全局表 ConstConfig，见 StartShoreOffset / EndShoreOffset）。
    /// 陆地资源图自带透明岸边：陆地画在河水上面，岸边透明处露出河水，靠水一侧有一圈柔和泡沫。
    /// 普通台子按屏幕投影全部落在两条岸线之间（PlatformGenerator 生成时约束）。
    /// 所有纹理都按地形世界坐标采样，镜头移动时纹理不会跟着滑动。
    /// </summary>
    public class SceneLand : MonoBehaviour
    {
        /// <summary>陆地 / 河流资源图（1536×1536 正方形）显示的世界宽度 = 高度，约等于竖屏的屏幕宽度。</summary>
        public const float LandImageWorld = 5f;

        // ---- land_up（上方终点陆地），V = 1 为图顶、0 为图底，按 1536 像素实测 ----
        /// <summary>崖壁底部透明边缘（水陆交界）平均所在的 V（第 938 行），这一行压在终点岸线上。</summary>
        const float UpShoreV = 1f - 938f / 1536f;
        /// <summary>崖壁底边最低处的 V（第 980 行），剖面带要比它再往下铺一点画泡沫。</summary>
        const float UpEdgeLowestV = 1f - 980f / 1536f;
        /// <summary>图中完全不透明的草地区域（第 0~500 行），用于向上镜像平铺。</summary>
        const float UpFillVMin = 1f - 500f / 1536f;
        /// <summary>崖壁顶边（草地开始）在岸线上方的高度：第 938 行 → 第 540 行，小羊终点落点要在这之上的草地。</summary>
        public const float GrassSoilHeight = (938f - 540f) / 1536f * LandImageWorld;

        // ---- land_down（下方起点陆地） ----
        /// <summary>沙土岸边平均所在的 V（第 1119 行），这一行压在起点岸线上。</summary>
        const float DownShoreV = 1f - 1119f / 1536f;
        /// <summary>沙土岸边最高处的 V（第 1026 行）。</summary>
        const float DownEdgeHighestV = 1f - 1026f / 1536f;
        /// <summary>图中完全不透明的沙土区域（第 1175~1536 行），用于向下镜像平铺。</summary>
        const float DownFillVMax = 1f - 1175f / 1536f;
        /// <summary>
        /// 起点岸线以上被陆地占用的高度（沙土岸边最高处 + 泡沫），可见河面从它开始；
        /// PlatformGenerator 用它约束普通台子只生成在河面里。
        /// </summary>
        public const float HayBankHeight = 0.42f;
        /// <summary>河水冲上下方沙土岸边的最远距离（世界单位）。</summary>
        const float SwashMaxReach = 0.34f;

        /// <summary>
        /// 起点岸线相对关首台中心的屏幕高度（地形画布局部 Y，负值）：台身前沿入水处（groundY + riverExtraDepth）再往下 startShoreGap。
        /// GameManager 用它把小羊的开场位置放到岸上。
        /// </summary>
        public static float StartShoreOffset(PlatformData start, ConstConfig config)
        {
            float lowest;
            float highest;
            ScreenExtent(start, out lowest, out highest);
            float extraDepth = config != null ? config.riverExtraDepth : 0f;
            float gap = config != null ? config.startShoreGap : 0.35f;
            return lowest + WaterlineDrop(config) + extraDepth - gap;
        }

        /// <summary>终点岸线相对关尾台中心的屏幕高度（正值）：台面后沿再往上 endShoreGap。GameManager 用它把小羊的终点落点放到崖顶草地上。</summary>
        public static float EndShoreOffset(PlatformData end, ConstConfig config)
        {
            float lowest;
            float highest;
            ScreenExtent(end, out lowest, out highest);
            return highest + (config != null ? config.endShoreGap : 0.22f);
        }

        /// <summary>台面（高度 0）各顶点相对台子中心的屏幕高度范围。</summary>
        static void ScreenExtent(PlatformData platform, out float lowest, out float highest)
        {
            Camera cam = Camera.main;
            Vector3 up = cam != null ? cam.transform.up : Vector3.up;
            Vector2[] vertices = platform != null ? PlatformShape.GetVertices(platform.Type, platform.LengthWorld, platform.Angle) : null;
            if (vertices == null || vertices.Length == 0)
            {
                float r = platform != null ? platform.OuterRadiusWorld : 0.5f;
                float k = Mathf.Abs(Vector3.Dot(Vector3.forward, up));
                lowest = -r * k;
                highest = r * k;
                return;
            }

            lowest = float.MaxValue;
            highest = float.MinValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                float y = Vector3.Dot(IsoWorld.ToWorld(vertices[i]), up);
                lowest = Mathf.Min(lowest, y);
                highest = Mathf.Max(highest, y);
            }
        }

        /// <summary>河面（groundY，台面下方）在屏幕上相对台面的下移量（负值）。</summary>
        static float WaterlineDrop(ConstConfig config)
        {
            Camera cam = Camera.main;
            Vector3 up = cam != null ? cam.transform.up : Vector3.up;
            float groundY = config != null ? config.groundY : -0.5f;
            return groundY * up.y;
        }

        // ---- river（中间河流）：图中完全不透明的水面在第 336~1087 行 ----
        const float RiverVMin = 1f - 1087f / 1536f;
        const float RiverVMax = 1f - 336f / 1536f;
        /// <summary>陆地资源图显示的世界宽度（= LandImageWorld）。</summary>
        public float LandTileWorld { get; private set; }
        /// <summary>河流资源图显示的世界宽度（= LandImageWorld）。</summary>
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
        // 下方沙土岸边最高处以上（= 完整可见河面的下边界），水面漂流波纹从这里开始生成。
        float riverBottomY;
        System.Random flowRng;
        static readonly int TileSizeId = Shader.PropertyToID("_TileSize");
        static readonly int ShoreOriginId = Shader.PropertyToID("_ShoreOriginWS");
        static readonly int ShoreLandDirId = Shader.PropertyToID("_ShoreLandDirWS");
        static readonly int ShoreTangentId = Shader.PropertyToID("_ShoreTangentWS");
        static readonly int ShoreYId = Shader.PropertyToID("_ShoreY");
        static readonly int LandDirYId = Shader.PropertyToID("_LandDirY");
        static readonly int FillModeId = Shader.PropertyToID("_FillMode");
        static readonly int EdgeVId = Shader.PropertyToID("_EdgeV");
        static readonly int ImageHeightId = Shader.PropertyToID("_ImageHeight");
        static readonly int SwashId = Shader.PropertyToID("_Swash");
        static readonly int SwashMaxId = Shader.PropertyToID("_SwashMax");
        static readonly int SwashSpeedId = Shader.PropertyToID("_SwashSpeed");
        static readonly int WaterColorId = Shader.PropertyToID("_WaterColor");
        static readonly int WaterAlphaId = Shader.PropertyToID("_WaterAlpha");
        static readonly int WetDarkenId = Shader.PropertyToID("_WetDarken");
        static readonly int UseRectId = Shader.PropertyToID("_UseRect");
        static readonly int FoamStrengthId = Shader.PropertyToID("_FoamStrength");
        static readonly int UvRectId = Shader.PropertyToID("_UvRect");
        static readonly int RiverMinYId = Shader.PropertyToID("_RiverMinY");
        static readonly int FlowMinYId = Shader.PropertyToID("_FlowMinY");
        static readonly int FlowMaxYId = Shader.PropertyToID("_FlowMaxY");
        static readonly int RiverMaxYId = Shader.PropertyToID("_RiverMaxY");
        static readonly int TerrainOriginId = Shader.PropertyToID("_TerrainOriginWS");
        static readonly int TerrainRightId = Shader.PropertyToID("_TerrainRightWS");
        static readonly int TerrainUpId = Shader.PropertyToID("_TerrainUpWS");

        public static SceneLand Create(Transform parent, PlatformData start, PlatformData end,
            IList<PlatformData> allPlatforms, int totalSteps, ConstConfig config, string levelName = null)
        {
            if (parent == null || start == null || end == null)
            {
                return null;
            }

            var go = new GameObject("SceneLand");
            go.transform.SetParent(parent, false);
            var land = go.AddComponent<SceneLand>();
            land.Build(start, end, allPlatforms, totalSteps, config);
            land.BuildStele(start, allPlatforms, config, levelName);
            return land;
        }

        /// <summary>
        /// 起点沙岸上、关首河岸台右侧立一块刻着关卡名字的石碑。
        /// 开场镜头对准关首台和下一块台子的中点（GameManager.CameraFocus），关首台常在画面偏左下，
        /// 所以按开场画面的范围把石碑整个收进屏幕里（同时仍立在沙岸上）。
        /// </summary>
        void BuildStele(PlatformData start, IList<PlatformData> allPlatforms, ConstConfig config, string levelName)
        {
            if (terrainCanvas == null || start == null)
            {
                return;
            }

            float x = start.ScreenWidthWorld * 0.5f + SteleSideGap;
            float y = hayShoreY - SteleBelowShore;

            Camera cam = Camera.main;
            if (cam != null)
            {
                // 开场画面中心：关首台与下一块台子中点，再抬高 cameraLookUp。
                Vector2 logical = start.Center;
                if (allPlatforms != null && allPlatforms.Count > 1 && allPlatforms[1] != null)
                {
                    logical = (start.Center + allPlatforms[1].Center) * 0.5f;
                }

                Vector3 focus = IsoWorld.ToWorld(logical) + Vector3.up * (config != null ? config.cameraLookUp : 0f);
                Vector3 rel = focus - originWorld;
                float camX = Vector3.Dot(rel, camRightWorld);
                float camY = Vector3.Dot(rel, camUpWorld);
                float halfH = cam.orthographicSize;
                float halfW = halfH * Mathf.Max(0.3f, cam.aspect);
                const float margin = 0.15f;

                float maxX = camX + halfW - LevelStele.RightExtent - margin;
                float minX = camX - halfW + LevelStele.LeftExtent + margin;
                x = Mathf.Clamp(x, minX, Mathf.Max(minX, maxX));

                // 底座不能低于画面底边；也不能高过沙岸边（至少在岸线下 0.3），否则就立到水里了。
                float minY = camY - halfH + margin;
                float maxY = hayShoreY - 0.3f;
                y = Mathf.Clamp(Mathf.Max(y, minY), float.MinValue, maxY);
            }

            LevelStele.Create(terrainCanvas, x, y, levelName);
        }

        /// <summary>石碑底座中心离关首台右边缘的水平距离、离起点岸线往下的距离（世界单位）。</summary>
        const float SteleSideGap = 0.95f;
        const float SteleBelowShore = 0.6f;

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

            // 垂直布局：下方 land_down 陆地 → 中间河流 → 上方 land_up 陆地。
            // 关首 / 关尾河岸台都立在河里，两条岸线分别在关首台前方、关尾台后方，留出一段河面。
            hayShoreY = StartShoreOffset(start, config);
            grassShoreY = Mathf.Max(0.8f, pathHeight) + EndShoreOffset(end, config);
            riverBottomY = hayShoreY + HayBankHeight; // 下方沙土岸边以上，才是完整可见的河面
            RiverWidth = Mathf.Max(0.8f, grassShoreY - riverBottomY);
            FlowSpeed = 0.42f; // 河心流速；两岸约 0.07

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

            // 资源图水平方向镜像平铺：一个周期 = 图正、反各一次，所以周期 = 2 × 显示宽度。
            float mirrorPeriod = LandImageWorld * 2f;
            LandTileWorld = LandImageWorld;
            WaterTileWorld = LandImageWorld;

            AssetLibrary library = AssetLibrary.Instance;
            Material landFillMaterial = library != null ? library.landFillMaterial : null;
            Material riverFillMaterial = library != null ? library.riverFillMaterial : null;
            Sprite landUp = library != null ? library.landUp : null;
            Sprite landDown = library != null ? library.landDown : null;
            Sprite riverSprite = library != null ? library.river : null;
            Sprite waterSeamless = library != null ? library.waterSeamlessSprite : null;

            // ---------------------------------------------------------------- 1. 中间河流（单个 Quad，世界坐标平铺，自左向右流动）
            // 河流铺在两条岸线之间，并向两侧各多铺一点：两侧陆地资源图的透明岸边下面要能看到河水。
            bool riverFromSticker = riverSprite != null;
            Sprite waterSprite = riverFromSticker ? riverSprite : waterSeamless;
            Transform riverGo = CreateFillQuad("RiverFill", riverFillMaterial, waterSprite,
                coverCenterX, hayShoreY - 0.45f, grassShoreY + 0.45f, coverWidth, 1, WaterTileWorld, waterSprite != null);
            if (riverGo != null && riverFillMaterial != null)
            {
                var block = new MaterialPropertyBlock();
                SpriteRenderer r = riverGo.GetComponent<SpriteRenderer>();
                r.GetPropertyBlock(block);
                if (riverFromSticker)
                {
                    // 只取 river 图中完全不透明的水面区域重复平铺（接缝在 Shader 里交叉淡化），一格 = 显示尺寸。
                    float regionHeight = (RiverVMax - RiverVMin) * LandImageWorld;
                    block.SetFloat(UseRectId, 1f);
                    block.SetVector(UvRectId, new Vector4(0f, RiverVMin, 1f, RiverVMax));
                    block.SetVector(TileSizeId, new Vector4(LandImageWorld, regionHeight, 0f, 0f));
                }
                else
                {
                    block.SetFloat(UseRectId, 0f);
                }

                // 岸边的泡沫由两侧陆地沿资源图自带的不规则岸边绘制，河流自身不再画平直的岸线泡沫。
                block.SetFloat(RiverMinYId, -1000f);
                block.SetFloat(RiverMaxYId, -1000f);
                // 流速按两条岸线之间的位置分布：河心快、两岸慢。
                block.SetFloat(FlowMinYId, hayShoreY);
                block.SetFloat(FlowMaxYId, grassShoreY);
                r.SetPropertyBlock(block);
            }

            // ---------------------------------------------------------------- 2. 下方起点陆地 land_down
            // 剖面带：整张图按原比例铺，图里沙土岸边（DownShoreV 那一行）压在起点岸线上；河水会缓慢冲上岸边再退回。
            float downStripBottom = hayShoreY - DownShoreV * LandImageWorld;
            float downStripTop = hayShoreY + (DownEdgeHighestV - DownShoreV) * LandImageWorld + 0.25f;
            Transform downStrip = CreateFillQuad("Land_Down_Shore", landFillMaterial, landDown,
                coverCenterX, downStripBottom, downStripTop, coverWidth, 6, LandImageWorld, landDown != null);
            if (downStrip != null)
            {
                ApplyShoreStrip(downStrip.GetComponent<SpriteRenderer>(), landDown, mirrorPeriod, hayShoreY, -1f, DownShoreV, true, 0.45f);
            }

            // 内部填充：从剖面带底边往下，镜像平铺图中完全不透明的沙土区域，铺到视野外。
            float hayBottom = -viewHeight * 2.5f - 3f;
            Transform downFill = CreateFillQuad("Land_Down_Fill", landFillMaterial, landDown,
                coverCenterX, hayBottom, downStripBottom + 0.01f, coverWidth, 6, LandImageWorld, landDown != null);
            if (downFill != null)
            {
                ApplyInnerFill(downFill.GetComponent<SpriteRenderer>(), landDown, mirrorPeriod,
                    DownFillVMax * LandImageWorld * 2f, downStripBottom, -1f, new Vector4(0f, 0f, 1f, DownFillVMax));
            }

            // ---------------------------------------------------------------- 3. 上方终点陆地 land_up
            // 剖面带：整张图按原比例铺，崖壁底部的透明边缘（UpShoreV 那一行）压在终点岸线上，崖脚下露出河水。
            float upStripBottom = grassShoreY - (UpShoreV - UpEdgeLowestV) * LandImageWorld - 0.25f;
            float upStripTop = grassShoreY + (1f - UpShoreV) * LandImageWorld;
            Transform upStrip = CreateFillQuad("Land_Up_Shore", landFillMaterial, landUp,
                coverCenterX, upStripBottom, upStripTop, coverWidth, 6, LandImageWorld, landUp != null);
            if (upStrip != null)
            {
                ApplyShoreStrip(upStrip.GetComponent<SpriteRenderer>(), landUp, mirrorPeriod, grassShoreY, 1f, UpShoreV, false, 0.7f);
            }

            // 内部填充：从剖面带顶边往上，镜像平铺图中完全不透明的草地区域，铺到视野外。
            float grassTop = endLocal.y + viewHeight * 2.5f + 3f;
            if (grassTop > upStripTop + 0.01f)
            {
                Transform upFill = CreateFillQuad("Land_Up_Fill", landFillMaterial, landUp,
                    coverCenterX, upStripTop - 0.01f, grassTop, coverWidth, 6, LandImageWorld, landUp != null);
                if (upFill != null)
                {
                    ApplyInnerFill(upFill.GetComponent<SpriteRenderer>(), landUp, mirrorPeriod,
                        (1f - UpFillVMin) * LandImageWorld * 2f, upStripTop, 1f, new Vector4(0f, UpFillVMin, 1f, 1f));
                }
            }
            float camX;
            float camY;
            CameraCanvasLocal(out camX, out camY);
            BuildFlowRipples(totalSteps, camX, camY);
            // 河里游来游去的鱼影：只在两岸之间、离岸边留一点距离的河面里活动，随河心水流漂一点。
            FishShadowEffect.Attach(terrainCanvas, riverBottomY + 0.3f, grassShoreY - 0.35f, FlowSpeed * 0.25f, totalSteps * 131 + 17, config);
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

        /// <summary>岸边剖面带：整张资源图按原比例铺，edgeV 那一行压在岸线 shoreY 上；swash = 河水冲上岸边；foamStrength = 靠水一侧泡沫强度。</summary>
        void ApplyShoreStrip(SpriteRenderer renderer, Sprite sprite, float mirrorPeriod, float shoreY, float landDirY, float edgeV, bool swash, float foamStrength)
        {
            if (renderer == null)
            {
                return;
            }

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            if (sprite != null)
            {
                block.SetTexture("_MainTex", sprite.texture);
            }

            block.SetFloat(FillModeId, 1f);
            block.SetVector(TileSizeId, new Vector4(mirrorPeriod, mirrorPeriod, 0f, 0f));
            block.SetFloat(ShoreYId, shoreY);
            block.SetFloat(LandDirYId, landDirY);
            block.SetFloat(EdgeVId, edgeV);
            block.SetFloat(ImageHeightId, LandImageWorld);
            block.SetFloat(SwashId, swash ? 1f : 0f);
            block.SetFloat(SwashMaxId, SwashMaxReach);
            block.SetFloat(FoamStrengthId, foamStrength);
            if (swash)
            {
                // 下方沙岸冲岸水浪：慢一点的自然涨落节奏，水膜颜色贴近深青色河水、半透明柔和。
                block.SetFloat(SwashSpeedId, 0.75f);
                block.SetColor(WaterColorId, new Color(0.34f, 0.60f, 0.62f, 1f));
                block.SetFloat(WaterAlphaId, 0.42f);
                block.SetFloat(WetDarkenId, 0.30f);
            }
            renderer.SetPropertyBlock(block);
        }

        /// <summary>陆地内部填充：从 startY 向远离河面的方向（landDirY）镜像平铺 uvRect（资源图中完全不透明的区域）。</summary>
        void ApplyInnerFill(SpriteRenderer renderer, Sprite sprite, float mirrorPeriod, float fillPeriod,
            float startY, float landDirY, Vector4 uvRect)
        {
            if (renderer == null)
            {
                return;
            }

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            if (sprite != null)
            {
                block.SetTexture("_MainTex", sprite.texture);
            }

            block.SetFloat(FillModeId, 0f);
            block.SetVector(TileSizeId, new Vector4(mirrorPeriod, Mathf.Max(0.01f, fillPeriod), 0f, 0f));
            block.SetFloat(ShoreYId, startY);
            block.SetFloat(LandDirYId, landDirY);
            block.SetVector(UvRectId, uvRect);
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
            // 水面漂流波纹的速度跟河水一致：河心快、靠岸慢（与 RiverFill.shader 的 FlowSpeedAt 同一条剖面）。
            float span = Mathf.Max(0.5f, grassShoreY - hayShoreY);
            float d = Mathf.Min(ripple.Y - hayShoreY, grassShoreY - ripple.Y);
            float ramp = Mathf.Max(0.3f, Mathf.Min(span * 0.5f, 3f));
            float profile = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(d / ramp) * Mathf.PI * 0.5f), 0.85f);
            ripple.Speed = Mathf.Lerp(0.07f, 0.42f, profile) * Mathf.Lerp(0.85f, 1.15f, (float)rng.NextDouble());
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
