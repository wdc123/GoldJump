using UnityEngine;

namespace GoldJump
{
    /// <summary>预生成平台的数据。位置、尺寸、形状和判定都使用二维逻辑坐标，显示时再映射到等距 3D 场景。</summary>
    public class PlatformData
    {
        public int Index;
        public int Step;
        /// <summary>台子的几何中心（逻辑坐标）：台面形状、贴图位置、台子间距都以它为准。</summary>
        public Vector2 Center;
        /// <summary>
        /// 中心点相对几何中心的偏移（设计像素）：往屏幕下方移，让草丛在画面上看起来正好在台面中间（GrassTuft.RootOffset）；
        /// 中心判定圆、小青草、小羊站立点、起跳瞄准点都使用偏移后的 HitCenter。
        /// </summary>
        public Vector2 CenterOffsetPx;
        /// <summary>台面尺寸（设计像素，已按分段缩小）：圆形为半径，正方形 / 等边三角形为边长。对应 PlatformConfig.Length。</summary>
        public float LengthPx;
        /// <summary>摆放角度（度）：台面的边与 x 轴（屏幕水平方向）的夹角。对应 PlatformConfig.Angle。</summary>
        public float Angle;
        /// <summary>外接圆半径（设计像素）：由 Type + LengthPx 推导，平台中心到最远点的距离。</summary>
        public float OuterRadiusPx;
        /// <summary>中心判定圆半径（设计像素，已按分段缩小）。对应 PlatformConfig.Radius。</summary>
        public float InnerRadiusPx;
        public PlatformType Type;
        public string PhotoPath;
        public bool IsGold;
        /// <summary>是否是开局的起始台（小羊一开始站在它的中心）。</summary>
        public bool IsStart;
        public bool GoldRewardConsumed;
        /// <summary>是否是河岸台（每关的第一块 / 最后一块台子）。</summary>
        public bool IsBank;
        /// <summary>所属关卡 Id（BarrierConfig.Id）。</summary>
        public int LevelId;
        /// <summary>在本关中的序号（0 为关首河岸台，pfTotalNum - 1 为关尾河岸台）。</summary>
        public int IndexInLevel;
        /// <summary>是否是本关最后一块台子（关尾河岸台；此时河岸陆地在台子前方，否则关首河岸台陆地在台子后方）。</summary>
        public bool IsLevelEnd;
        public GameObject View;

        /// <summary>台子外直径（设计像素），用于贴图显示尺寸换算。</summary>
        public float SizePx
        {
            get { return OuterRadiusPx * 2f; }
        }

        public float SizeWorld
        {
            get { return SizePx / ConfigLoader.PixelsPerUnit; }
        }

        public float LengthWorld
        {
            get { return LengthPx / ConfigLoader.PixelsPerUnit; }
        }

        /// <summary>台面在屏幕水平方向的投影宽度（世界单位），贴图按此宽度缩放，保证外观与判定区域一致。</summary>
        public float ScreenWidthWorld
        {
            get { return PlatformShape.ScreenWidth(Type, LengthWorld, Angle); }
        }

        public float OuterRadiusWorld
        {
            get { return OuterRadiusPx / ConfigLoader.PixelsPerUnit; }
        }

        public float InnerRadiusWorld
        {
            get { return InnerRadiusPx / ConfigLoader.PixelsPerUnit; }
        }

        /// <summary>中心点偏移（世界单位）。</summary>
        public Vector2 CenterOffsetWorld
        {
            get { return CenterOffsetPx / ConfigLoader.PixelsPerUnit; }
        }

        /// <summary>中心判定圆的圆心、小青草和小羊站立的位置（逻辑坐标）= Center + CenterOffsetWorld。</summary>
        public Vector2 HitCenter
        {
            get { return Center + CenterOffsetWorld; }
        }

        public float HalfSizeWorld
        {
            get { return OuterRadiusWorld; }
        }

        public void Reveal(Transform root, ConstConfig config)
        {
            if (View != null)
            {
                return;
            }

            var go = new GameObject("Platform_" + Index + (IsGold ? "_Gold" : IsBank ? "_Bank" : string.Empty));
            go.transform.SetParent(root, false);
            go.transform.position = IsoWorld.ToWorld(Center);
            View = go;

            var view = go.AddComponent<PlatformView>();
            view.Build(this, config);
        }
    }

    /// <summary>
    /// 台子实体外观：统一使用配置的资源贴图展示（普通台子取 PlatformConfig.PhotoPath，金色台子取 goldPlatformPath），
    /// 动画（起始台弹出 PlatformPopAction / 后续台子从天而降 PlatformDropAction）、落水水花（WaterSplashEffect）
    /// 和金色台子的发光 / 粒子特效（GoldLightEffect）在 Action 目录。
    /// </summary>
    public class PlatformView : MonoBehaviour
    {
        // 正交相机下沿相机前向（远离相机方向）平移不会改变屏幕位置，但能让平台贴图整体位于棋子后方，
        // 避免平台贴图平面从棋子模型中间切过造成棋子“穿透/被台面盖住”的观感。
        public const float PlatformDepthOffset = 0.6f;

        bool gold;
        Transform shaker;
        Transform dropOffset;
        Transform visual;
        Animator dropAnimator;

        Vector3 dropImpactWorld;
        float dropRadius;
        float dropStrength;
        bool impactTriggered;

        /// <summary>台面中心的小青草；起始台没有，为 null。</summary>
        public GrassTuft Grass { get; private set; }

        public void Build(PlatformData data, ConstConfig config)
        {
            gold = data.IsGold;

            // 层级：台子根节点（位置 / 缩放 / 弹出动画）→ Shaker（纯层级节点，供下落动画路径 Shaker/DropOffset 使用）→
            // DropOffset（下落位移动画）→ Visual（正对相机的外观）。
            // 台子落下后保持静止，不再晃动；落水瞬间只触发水波扩散与水花四溅。
            shaker = new GameObject("Shaker").transform;
            shaker.SetParent(transform, false);

            dropOffset = new GameObject("DropOffset").transform;
            dropOffset.SetParent(shaker, false);

            visual = new GameObject("Visual").transform;
            visual.SetParent(dropOffset, false);

            // 所有台子（含金色台子）都直接展示配置的资源图；资源缺失时才用程序化圆形贴图兜底。
            if (!BuildSprite(data))
            {
                BuildFallbackSprite(data);
            }

            if (gold)
            {
                // 发光光晕 + 闪烁星光 + 上升粒子 + 点光源，挂在 Visual 下跟随台子下落 / 回弹。
                GoldLightEffect.Attach(visual, data);
            }

            // 每关第一块 / 最后一块河岸台现在也立在河里（岸线由 SceneLand 画在台子前 / 后方），
            // 不再在台子周围加 RiverBankEffect 那一圈草坡、芦苇和石头。

            Camera cam = Camera.main;
            if (cam != null)
            {
                visual.position = transform.position + cam.transform.forward * PlatformDepthOffset;
                // 所有台子（含关首 / 关尾河岸台）都立在河里，按水线把台身下部淹在水下。
                ApplyWaterline(data, config, cam);
            }

            // 台面中心的一捆小青草（起始台小羊一开始就站在中心，不放）。挂在 Visual 下，跟着台子一起下落、回弹。
            if (!data.IsStart)
            {
                Grass = GrassTuft.Create(visual, IsoWorld.ToWorld(data.HitCenter), data.InnerRadiusWorld);
            }

            if (data.Index == 0)
            {
                // 关首河岸台（本关起点）直接弹出。
                PlatformPopAction.Play(gameObject, config.platformPopTime)
                    .Add(visual, PlatformPopAction.BodyStartFactor);
            }
            else if (data.IsBank)
            {
                // 终点河岸台：整片陆地体积很大，提前在关卡开始时按最终尺寸直接显示在远处，
                // 不做弹出 / 下落动画，避免靠近终点时岸边突然闪现。
            }
            else
            {
                // 之后每一个“下一个台子”出现时都从天而降，落水瞬间激起水波扩散与水花四溅；落水后台子静止不再晃动。
                dropImpactWorld = IsoWorld.ToWorld(data.Center);
                dropImpactWorld.y = config.groundY;
                dropRadius = data.OuterRadiusWorld;
                dropStrength = config.waterImpactStrength;

                AssetLibrary library = AssetLibrary.Instance;
                bool useDropAnim = library != null && library.platformDropController != null
                                   && Mathf.Abs(config.platformDropHeight - library.platformDropClipHeight) <= 0.05f
                                   && Mathf.Abs(config.platformDropTime - library.platformDropClipTime) <= 0.02f;
                if (useDropAnim)
                {
                    // 用 Animator/PlatformDrop.anim + PlatformDrop.controller 播放下落动画；
                    // 动画在落水瞬间的关键帧上带 AnimationEvent，调用本类的 OnDropImpact() 播放水波与水花。
                    dropOffset.localPosition = new Vector3(0f, config.platformDropHeight, 0f);
                    dropAnimator = gameObject.AddComponent<Animator>();
                    dropAnimator.runtimeAnimatorController = library.platformDropController;
                    dropAnimator.applyRootMotion = false;
                    dropAnimator.updateMode = AnimatorUpdateMode.Normal;
                    dropAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    dropAnimator.Rebind();
                    dropAnimator.Update(0f);
                }
                else
                {
                    // 配置改了默认下落高度 / 时间，或缺少动画资源时，走代码驱动下落（同样在落水时触发水波与水花）。
                    PlatformDropAction.Play(gameObject, dropOffset, visual, config.platformDropHeight, config.platformDropTime,
                        TriggerWaterImpact);
                }
            }
        }

        /// <summary>
        /// 下落动画 PlatformDrop.anim 在落水关键帧（0.55s）上的 AnimationEvent 事件函数：
        /// 荡起河面冲击波（水波扩散）+ 水花特效（WaterSplashEffect 预制体，光环扩散 + 水珠四溅）。
        /// </summary>
        public void OnDropImpact()
        {
            // 落水瞬间立即停止下落动画并把台子固定在落点：台子落下后保持静止，不再回弹或晃动。
            if (dropAnimator != null)
            {
                dropAnimator.enabled = false;
            }

            if (dropOffset != null)
            {
                dropOffset.localPosition = Vector3.zero;
                dropOffset.localScale = Vector3.one;
            }

            if (visual != null)
            {
                visual.localScale = Vector3.one;
            }

            TriggerWaterImpact();
        }

        void TriggerWaterImpact()
        {
            if (impactTriggered)
            {
                return;
            }

            impactTriggered = true;
            if (dropStrength <= 0f)
            {
                return;
            }

            RiverWater.AddImpact(dropImpactWorld, dropStrength);
            WaterSplashEffect.Spawn(transform.parent, dropImpactWorld, dropRadius, dropStrength);
        }

        // 透明绘制顺序（sortingOrder）：河面 1 → 水面波纹 2 → 水下台身 3（画在河面上，按深度渐隐成水色，水看起来清澈）→ 两岸陆地 6 → 台子水上部分 30 → 影子/草/棋子 33~35 → 特效 36~40。
        public const int UnderwaterSortingOrder = 3;
        public const int AboveWaterSortingOrder = 30;

        void AddSpriteRenderer(GameObject go, Sprite sprite, Material material, int sortingOrder)
        {
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = Color.white;
            renderer.sortingOrder = sortingOrder;
            if (material != null)
            {
                renderer.sharedMaterial = material;
                spriteRenderers.Add(renderer);
            }
        }

        readonly System.Collections.Generic.List<SpriteRenderer> spriteRenderers =
            new System.Collections.Generic.List<SpriteRenderer>();

        static readonly int WaterlineCurveId = Shader.PropertyToID("_WaterlineCurve");
        static readonly int WaterlineVId = Shader.PropertyToID("_WaterlineV");
        static readonly int LevelOffsetId = Shader.PropertyToID("_LevelOffset");
        static readonly int BottomYId = Shader.PropertyToID("_BottomY");

        /// <summary>
        /// 计算贴图平面上的水线位置，传给 PlatformSprite 着色器。
        /// 贴图是正对相机、并沿相机前向后移 PlatformDepthOffset 的平面，不在台子真实的 3D 位置上；
        /// 真实台身上高度 W（河面）、朝相机方向水平深度 d 的点，投影到贴图平面上的高度为
        ///   y = -offset·sinP + W·cos²P - d·sinP·cosP      （P 为相机俯角）
        /// 台身前沿的 d 在两侧最小（d_side）、在正中最大（d_center），着色器在两者之间按椭圆（圆柱）或 V 形（多边形）插值。
        /// </summary>
        /// <summary>贴图底边最低处至少被水淹没的深度（世界单位）。</summary>
        const float MinSubmerge = 0.3f;

        /// <summary>贴图（不透明内容包围盒）底边中点的世界 Y。</summary>
        bool TrySpriteBottomWorldY(out float bottomY)
        {
            bottomY = 0f;
            bool found = false;
            for (int i = 0; i < spriteRenderers.Count; i++)
            {
                SpriteRenderer r = spriteRenderers[i];
                if (r == null || r.sprite == null)
                {
                    continue;
                }

                Bounds b = r.sprite.bounds;
                float y = r.transform.TransformPoint(new Vector3(0f, b.min.y, 0f)).y;
                bottomY = found ? Mathf.Min(bottomY, y) : y;
                found = true;
            }

            return found;
        }

        void ApplyWaterline(PlatformData data, ConstConfig config, Camera cam)
        {
            if (spriteRenderers.Count == 0)
            {
                return;
            }

            Vector3 forward = cam.transform.forward;
            float sinP = Mathf.Clamp01(-forward.y);
            float cosP = Mathf.Sqrt(Mathf.Max(0f, 1f - sinP * sinP));
            Vector3 toCamera = new Vector3(-forward.x, 0f, -forward.z);
            toCamera = toCamera.sqrMagnitude > 1e-6f ? toCamera.normalized : Vector3.back;

            float dCenter;
            float dSide;
            float vShape;
            Vector2[] vertices = PlatformShape.GetVertices(data.Type, data.LengthWorld, data.Angle);
            if (vertices == null)
            {
                dCenter = data.LengthWorld;
                dSide = 0f;
                vShape = 0f;
            }
            else
            {
                Vector3 right = cam.transform.right;
                dCenter = float.MinValue;
                float minX = float.MaxValue;
                float maxX = float.MinValue;
                float dLeft = 0f;
                float dRight = 0f;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 w = IsoWorld.ToWorld(vertices[i]);
                    float d = Vector3.Dot(w, toCamera);
                    float x = Vector3.Dot(w, right);
                    dCenter = Mathf.Max(dCenter, d);
                    if (x < minX) { minX = x; dLeft = d; }
                    if (x > maxX) { maxX = x; dRight = d; }
                }

                dSide = (dLeft + dRight) * 0.5f;
                vShape = 1f;
            }

            float w0 = config.groundY;
            float levelOffset = -PlatformDepthOffset * sinP - w0 * sinP * sinP - dSide * sinP * cosP;
            float curve = Mathf.Max(0f, dCenter - dSide) * sinP * cosP;
            // 全局表 riverExtraDepth：水线在几何水位（groundY）之上再抬高，台身多淹一截，水看起来更深。
            levelOffset += config.riverExtraDepth;

            // 有些台子贴图的台身比 groundY 规定的高度矮，按几何算出的水线会落在贴图底边以下，台子底座露出水面像浮在空中。
            // 这时把水线整体抬高：台身前沿最低点（水线弯得最低处，再减去波浪幅度）也要高出贴图底边 MinSubmerge。
            float bottomY;
            bool hasBottom = TrySpriteBottomWorldY(out bottomY);
            if (hasBottom)
            {
                float lowestWaterline = config.groundY + levelOffset - curve - RiverWater.WaveAmplitude;
                float need = bottomY + MinSubmerge - lowestWaterline;
                if (need > 0f)
                {
                    levelOffset += need;
                }
            }

            var block = new MaterialPropertyBlock();
            for (int i = 0; i < spriteRenderers.Count; i++)
            {
                SpriteRenderer r = spriteRenderers[i];
                r.GetPropertyBlock(block);
                block.SetFloat(WaterlineCurveId, curve);
                block.SetFloat(WaterlineVId, vShape);
                block.SetFloat(LevelOffsetId, levelOffset);
                block.SetFloat(BottomYId, hasBottom ? bottomY : -1000f);
                r.SetPropertyBlock(block);
            }
        }

        bool BuildSprite(PlatformData data)
        {
            Sprite sprite = SpriteFactory.LoadPlatformSprite(data.PhotoPath, data.Type);
            if (sprite == null)
            {
                return false;
            }

            float widthRatio = Mathf.Max(0.01f, SpriteFactory.GetPlatformSpriteWidthRatio(data.PhotoPath, data.Type));
            float desiredWidth = data.ScreenWidthWorld / widthRatio;
            CreateSpriteObject(sprite, desiredWidth, false);
            return true;
        }

        void BuildFallbackSprite(PlatformData data)
        {
            Sprite sprite = gold ? SpriteFactory.GoldPlatform : SpriteFactory.Circle;
            if (sprite == null)
            {
                return;
            }

            CreateSpriteObject(sprite, data.SizeWorld, false);
        }

        void CreateSpriteObject(Sprite sprite, float desiredWidth, bool onLand)
        {
            var go = new GameObject("Sprite");
            go.transform.SetParent(visual, false);

            // 河里的台子：有河流着色器时同一张图画两次——水下部分排在河面之前（被半透明河面覆盖），
            // 水上部分排在河面之后，并在水线处带波浪白沫。
            // 陆地上的河岸台：直接用默认 Sprite 材质整张绘制，没有水线、水波、白沫等任何水特效。
            Material under = IsoMaterials.PlatformSpriteUnder;
            Material above = IsoMaterials.PlatformSpriteAbove;
            if (!onLand && under != null && above != null)
            {
                AddSpriteRenderer(go, sprite, above, AboveWaterSortingOrder);
                var underGo = new GameObject("Underwater");
                underGo.transform.SetParent(go.transform, false);
                AddSpriteRenderer(underGo, sprite, under, UnderwaterSortingOrder);
            }
            else
            {
                AddSpriteRenderer(go, sprite, null, AboveWaterSortingOrder);
            }

            float spriteWidth = sprite.bounds.size.x;
            float scale = spriteWidth > 0.0001f ? desiredWidth / spriteWidth : 1f;
            go.transform.localScale = new Vector3(scale, scale, 1f);

            // 配置图是按等距视角预渲染的，让 Sprite 正对相机即可保持原来的立体感。
            Camera cam = Camera.main;
            if (cam != null)
            {
                visual.rotation = cam.transform.rotation;
            }
        }
    }
}
