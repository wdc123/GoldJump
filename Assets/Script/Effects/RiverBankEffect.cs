using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 河岸台（每关第一块 / 最后一块台子）的河岸效果。
    /// 岸边只有陆地没有河流：关首河岸台的陆地铺在台子后方（屏幕下方），关尾河岸台的陆地铺在台子前方（屏幕上方），
    /// 陆地一直延伸到屏幕外，水岸线之外才是河面。
    /// 起点岸边是干枯发黄的草地（夹杂裸露泥土），终点岸边是茂密翠绿的青草地（草丛与小花更多）。
    /// 岸边还带芦苇 / 蒲棒、鹅卵石，水侧漂着荷叶；全部挂在台子的 Visual 节点下，跟着台子一起出现。
    /// </summary>
    public class RiverBankEffect : MonoBehaviour
    {
        class SwayItem
        {
            public Transform Target;
            public float Phase;
            public float AngleAmplitude;
            public float BobAmplitude;
            public float Speed;
            public float BaseAngle;
            public Vector3 BasePosition;
        }

        readonly List<SwayItem> swayItems = new List<SwayItem>();
        float elapsed;
        bool dryReeds;

        public static RiverBankEffect Attach(Transform visual, PlatformData data, ConstConfig config)
        {
            if (visual == null || data == null)
            {
                return null;
            }

            RiverBankEffect effect = null;
            AssetLibrary library = AssetLibrary.Instance;
            if (library != null && library.riverBankPrefab != null)
            {
                // 河岸特效预制体 Assets/Prefab/Effects/RiverBankEffect.prefab，挂在台子 Visual 下跟随台子移动 / 销毁；
                // 陆地（hay/grass 平铺）、荷叶、芦苇、鹅卵石按台子尺寸和随机种子在运行时铺到预制体根节点下。
                GameObject instance = Instantiate(library.riverBankPrefab, visual);
                instance.name = "RiverBank";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                effect = instance.GetComponent<RiverBankEffect>();
            }

            if (effect == null)
            {
                var go = new GameObject("RiverBank");
                go.transform.SetParent(visual, false);
                effect = go.AddComponent<RiverBankEffect>();
            }

            effect.Build(data, config);
            return effect;
        }

        void Build(PlatformData data, ConstConfig config)
        {
            float width = Mathf.Max(0.5f, data.ScreenWidthWorld);
            var rng = new System.Random(data.Index * 92821 + (data.IsLevelEnd ? 7919 : 104729));
            bool mirror = rng.NextDouble() < 0.5;

            // 关尾河岸台：陆地在台子前方（屏幕上方）；关首河岸台：陆地在台子后方（屏幕下方）。
            // SceneLand 的岸线就在河岸台中心线上，贴图轴心（Visual 局部 y = 0）即岸线：
            // 芦苇 / 鹅卵石放在岸线内侧的陆地上，荷叶放在岸线外侧的河面上。
            bool landAbove = data.IsLevelEnd;
            dryReeds = !data.IsLevelEnd;
            float landDir = landAbove ? 1f : -1f;
            float riverDir = -landDir;
            const float shoreY = 0f;

            // 1. 整幅场景的陆地（左侧 hay、右侧 grass）、岸线过渡层与中间河流现在由 SceneLand 统一铺在整个屏幕平面上，
            //    这里只负责河岸台附近的芦苇、荷叶、鹅卵石等点缀装饰，不再额外生成小块陆地，避免与整幅陆地重复遮挡。

            // 2. 荷叶：只放在水侧，沿水岸线外侧漂浮。
            int lilyCount = 2 + rng.Next(0, 2);
            for (int i = 0; i < lilyCount; i++)
            {
                bool left = i % 2 == 0;
                if (mirror)
                {
                    left = !left;
                }

                float side = left ? -1f : 1f;
                float x = side * width * Rand(rng, 0.58f, 0.95f) + Rand(rng, -0.06f, 0.06f) * width;
                float y = shoreY + riverDir * width * Rand(rng, 0.06f, 0.22f);
                bool foreground = i >= 2;
                SpriteRenderer pad = CreateSprite("LilyPad" + i, SpriteFactory.BankLilyPad, foreground ? 31 : 9,
                    new Vector3(x, y, 0f));
                float padWidth = width * Rand(rng, 0.20f, 0.30f);
                SetSpriteSize(pad, padWidth, padWidth * (64f / 96f));
                pad.flipX = rng.NextDouble() < 0.5;
                float tint = Rand(rng, 0.88f, 1.05f);
                pad.color = new Color(tint, tint, tint, 1f);
                AddSway(pad.transform, 0f, 0f, Rand(rng, 0.010f, 0.018f), Rand(rng, 1.1f, 1.6f), 0f);
            }

            // 3. 芦苇丛：长在岸边陆地上，左右各一丛，再补一丛矮的。
            float leftReedsX = -width * Rand(rng, 0.62f, 0.76f);
            float rightReedsX = width * Rand(rng, 0.62f, 0.76f);
            CreateReeds("ReedsLeft", leftReedsX, shoreY + landDir * width * Rand(rng, 0.01f, 0.07f),
                width * Rand(rng, 0.55f, 0.67f), 12, true, rng, Rand(rng, 1.2f, 1.9f));
            CreateReeds("ReedsRight", rightReedsX, shoreY + landDir * width * Rand(rng, 0.01f, 0.07f),
                width * Rand(rng, 0.55f, 0.67f), 12, false, rng, Rand(rng, 0.7f, 1.1f));
            CreateReeds("ReedsBack", width * Rand(rng, 0.34f, 0.50f) * (mirror ? -1f : 1f),
                shoreY + landDir * width * Rand(rng, 0.08f, 0.16f), width * Rand(rng, 0.38f, 0.48f), 11,
                rng.NextDouble() < 0.5, rng, Rand(rng, -1.4f, -0.7f));

            // 4. 鹅卵石：散落在岸边陆地上。
            int stoneCount = 2 + rng.Next(0, 2);
            for (int i = 0; i < stoneCount; i++)
            {
                bool left = i % 2 == 0;
                if (mirror)
                {
                    left = !left;
                }

                float side = left ? -1f : 1f;
                float x = side * width * Rand(rng, 0.30f, 0.52f) + Rand(rng, -0.04f, 0.04f) * width;
                float y = shoreY + landDir * width * Rand(rng, 0.11f, 0.24f) + (i >= 2 ? landDir * width * 0.06f : 0f);
                SpriteRenderer stone = CreateSprite("Stone" + i, SpriteFactory.BankStone, 32,
                    new Vector3(x, y, 0f));
                float stoneWidth = width * Rand(rng, 0.15f, 0.22f) * (i >= 2 ? 0.8f : 1f);
                SetSpriteSize(stone, stoneWidth, stoneWidth * (48f / 64f));
                stone.flipX = rng.NextDouble() < 0.5;
                float gray = Rand(rng, 0.88f, 1.02f);
                stone.color = new Color(gray * 1.02f, gray, gray * 0.96f, 1f);
            }
        }

        static readonly int ShoreOriginId = Shader.PropertyToID("_ShoreOriginWS");
        static readonly int ShoreLandDirId = Shader.PropertyToID("_ShoreLandDirWS");
        static readonly int ShoreTangentId = Shader.PropertyToID("_ShoreTangentWS");

        // 河岸各层排序（由下到上）：河道贴图 1 → 水面波纹 2 → 陆地底层 6 → 岸线过渡层（浅水/湿沙/泡沫）7 →
        // 荷叶背景 9 → 芦苇 11/12 → 台子水上部分 30 → 荷叶前景 31 → 卵石 32 → 影子/草/棋子 33~35 → 特效 36~40。
        const int LandSortingOrder = 6;
        const int ShoreTransitionSortingOrder = 7;

        /// <summary>
        /// 给使用自定义 Sprite Shader 的 SpriteRenderer 设置世界坐标岸线参数。
        /// 必须显式写入 _MainTex：SpriteRenderer 默认把 Sprite 贴图放在内部 MaterialPropertyBlock 的 _MainTex 里，
        /// 直接 SetPropertyBlock 一个空 Block 会把 _MainTex 覆盖成空（显示为纯白）。
        /// </summary>
        static void ApplyShoreBlock(SpriteRenderer renderer, Texture texture, Vector4 origin, Vector4 landDir, Vector4 tangent)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            if (texture != null)
            {
                block.SetTexture("_MainTex", texture);
            }

            block.SetVector(ShoreOriginId, origin);
            block.SetVector(ShoreLandDirId, landDir);
            block.SetVector(ShoreTangentId, tangent);
            renderer.SetPropertyBlock(block);
        }

        /// <summary>
        /// 用 Sticker 的 hay（干草）/ grass（青草）整张原图（等比约屏幕宽度的正方形，不裁切、不重复平铺、不改色）做岸边陆地：
        /// 整张陆地向水侧延伸 waterOverlap（与水层重叠），另一侧铺到屏幕外；
        /// 矩形边界落在水面下方，再由 LandEdge Shader 按世界坐标噪声 + 岸线方向渐变只溶解靠水一侧很窄边缘的 alpha，
        /// 得到自然的波浪 / 泥土不规则岸线；水陆交界处再叠一层很窄的 ShoreTransition 岸线过渡层
        /// （低透明度的湿沙/湿泥边缘 + 浅水半透明渐变 + 白色柔和泡沫水线），尽量保留资源图原始观感。
        /// </summary>
        bool BuildStickerLand(bool landAbove, float shoreY, System.Random rng)
        {
            Sprite landSprite = landAbove ? SpriteFactory.LandLush : SpriteFactory.LandDry;
            if (landSprite == null)
            {
                return false;
            }

            // 陆地直接整张显示 Sticker 的 hay/grass 原图（保持 1:1 原图比例，不裁切、不改色、不翻转）：
            // 图片等比放大到足以覆盖整个屏幕宽度和陆地一侧的视野（至少 18x18 世界单位，镜头左右移动也不会露出空档），
            // 水侧边缘延伸到水面以下 waterOverlap（陆地与水层重叠），LandEdge Shader 只溶解靠水一侧的边缘形成自然岸线。
            Camera cam = Camera.main;
            float viewWidth = cam != null ? 2f * cam.orthographicSize * Mathf.Max(0.3f, cam.aspect) : 5.2f;
            float landSize = Mathf.Max(18f, viewWidth * 2.5f);
            const float waterOverlap = 1.6f;
            float landDir = landAbove ? 1f : -1f;

            // 岸线在世界空间的位置与方向（Visual 正对相机，其局部 XY 即屏幕平面）：
            // 陆地 Sprite 与岸线过渡层的 Shader 都用这组世界坐标参数，父节点移动 / 摄像机跟随不会造成纹理跳动。
            Transform visual = transform.parent;
            Vector3 shoreOriginWs = visual != null
                ? visual.TransformPoint(new Vector3(0f, shoreY, 0f))
                : transform.TransformPoint(new Vector3(0f, shoreY, 0f));
            Vector3 landDirWs = visual != null ? (visual.up * landDir).normalized : (Vector3.up * landDir);
            Vector3 tangentWs = visual != null ? visual.right.normalized : Vector3.right;
            var shoreOrigin = new Vector4(shoreOriginWs.x, shoreOriginWs.y, shoreOriginWs.z, 0f);
            var shoreLandDir = new Vector4(landDirWs.x, landDirWs.y, landDirWs.z, 0f);
            var shoreTangent = new Vector4(tangentWs.x, tangentWs.y, tangentWs.z, 0f);

            AssetLibrary library = AssetLibrary.Instance;
            Material landMaterial = library != null ? library.landEdgeMaterial : null;

            var landGo = new GameObject("Land");
            landGo.transform.SetParent(transform, false);
            landGo.transform.localPosition = new Vector3(0f, shoreY + landDir * (landSize * 0.5f - waterOverlap), 0f);
            Vector2 spriteSize = landSprite.bounds.size;
            landGo.transform.localScale = new Vector3(
                landSize / Mathf.Max(0.0001f, spriteSize.x),
                landSize / Mathf.Max(0.0001f, spriteSize.y),
                1f);
            var landRenderer = landGo.AddComponent<SpriteRenderer>();
            landRenderer.sprite = landSprite;
            landRenderer.color = Color.white;
            landRenderer.sortingOrder = LandSortingOrder;
            if (landMaterial != null)
            {
                landRenderer.sharedMaterial = landMaterial;
                ApplyShoreBlock(landRenderer, landSprite.texture, shoreOrigin, shoreLandDir, shoreTangent);
            }

            // 水陆交界处的岸线过渡层（独立 Sprite 层，位于陆地底层与河水高光之间）：
            // 材质 GoldJump/ShoreTransition：湿沙/湿泥边缘 + 浅水半透明渐变 + 白色柔和泡沫水线，
            // 形状与流动都由世界坐标噪声控制，横向自然平铺。缺少材质时退回旧的程序化泡沫带。
            Material transitionMaterial = library != null ? library.shoreTransitionMaterial : null;
            Sprite whiteSprite = SpriteFactory.WhiteSprite;
            if (transitionMaterial != null && whiteSprite != null)
            {
                SpriteRenderer band = CreateSprite("ShoreTransition", whiteSprite, ShoreTransitionSortingOrder,
                    new Vector3(0f, shoreY, 0f));
                // 过渡带高度 = 2 × 材质 _HalfWidth（4.4 世界单位），宽度 18 覆盖整个屏幕宽度。
                SetSpriteSize(band, 18f, 4.4f);
                band.sharedMaterial = transitionMaterial;
                band.color = Color.white;
                ApplyShoreBlock(band, whiteSprite.texture, shoreOrigin, shoreLandDir, shoreTangent);
            }
            else
            {
                Sprite foamSprite = SpriteFactory.ShoreFoam;
                if (foamSprite != null)
                {
                    float shoreCenter = shoreY - landDir * 0.12f;
                    bool flipFoam = rng.NextDouble() < 0.5;
                    SpriteRenderer softFoam = CreateSprite("ShoreFoamSoft", foamSprite, ShoreTransitionSortingOrder,
                        new Vector3(0f, shoreCenter - landDir * 0.18f, 0f));
                    SetSpriteSize(softFoam, 18f, 3.8f);
                    softFoam.flipX = flipFoam;
                    softFoam.color = new Color(0.86f, 0.96f, 1f, 0.55f);
                    SpriteRenderer foam = CreateSprite("ShoreFoam", foamSprite, ShoreTransitionSortingOrder,
                        new Vector3(0f, shoreCenter, 0f));
                    SetSpriteSize(foam, 18f, 2.2f);
                    foam.flipX = flipFoam;
                    foam.color = new Color(1f, 1f, 1f, 0.9f);
                }
            }

            return true;
        }

        void CreateReeds(string name, float x, float y, float height, int sortingOrder, bool flipX,
            System.Random rng, float tilt)
        {
            SpriteRenderer reeds = CreateSprite(name, SpriteFactory.BankReeds, sortingOrder, new Vector3(x, y, 0f));
            float aspect = 128f / 256f;
            SetSpriteSize(reeds, height * aspect, height);
            reeds.flipX = flipX;
            // 起点干草地上的芦苇略偏枯黄，终点青草地上的芦苇保持鲜绿。
            float tint = Rand(rng, 0.92f, 1.05f);
            Color dryTint = new Color(1.04f, 0.94f, 0.72f, 1f);
            Color color = dryReeds ? new Color(tint * dryTint.r, tint * dryTint.g, tint * dryTint.b, 1f)
                : new Color(tint, tint, tint, 1f);
            reeds.color = color;
            reeds.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            AddSway(reeds.transform, tilt, Rand(rng, 1.2f, 2.4f), 0f, Rand(rng, 1.0f, 1.6f), Rand(rng, 0f, 6f));
        }

        void AddSway(Transform target, float baseAngle, float angleAmplitude, float bobAmplitude, float speed, float phase)
        {
            swayItems.Add(new SwayItem
            {
                Target = target,
                Phase = phase,
                AngleAmplitude = angleAmplitude,
                BobAmplitude = bobAmplitude,
                Speed = speed,
                BaseAngle = baseAngle,
                BasePosition = target.localPosition,
            });
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            for (int i = 0; i < swayItems.Count; i++)
            {
                SwayItem item = swayItems[i];
                if (item.Target == null)
                {
                    continue;
                }

                if (item.AngleAmplitude > 0f)
                {
                    float angle = item.BaseAngle + Mathf.Sin(elapsed * item.Speed + item.Phase) * item.AngleAmplitude;
                    item.Target.localRotation = Quaternion.Euler(0f, 0f, angle);
                }

                if (item.BobAmplitude > 0f)
                {
                    Vector3 pos = item.BasePosition;
                    pos.y += Mathf.Sin(elapsed * item.Speed + item.Phase) * item.BobAmplitude;
                    item.Target.localPosition = pos;
                }
            }
        }

        SpriteRenderer CreateSprite(string name, Sprite sprite, int sortingOrder, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        static void SetSpriteSize(SpriteRenderer renderer, float width, float height)
        {
            if (renderer == null || renderer.sprite == null)
            {
                return;
            }

            Vector3 size = renderer.sprite.bounds.size;
            renderer.transform.localScale = new Vector3(
                width / Mathf.Max(0.0001f, size.x),
                height / Mathf.Max(0.0001f, size.y),
                1f);
        }

        static float Rand(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
