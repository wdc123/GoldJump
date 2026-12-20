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

            var go = new GameObject("RiverBank");
            go.transform.SetParent(visual, false);
            var effect = go.AddComponent<RiverBankEffect>();
            effect.Build(data, config);
            return effect;
        }

        void Build(PlatformData data, ConstConfig config)
        {
            Camera cam = Camera.main;
            // 台子贴图平面沿相机前向偏移了 PlatformDepthOffset，水面落在贴图平面上的局部高度按相机俯角换算。
            float waterLocalY = -0.57f;
            if (cam != null)
            {
                Vector3 forward = cam.transform.forward;
                Vector3 up = cam.transform.up;
                if (Mathf.Abs(up.y) > 0.01f)
                {
                    waterLocalY = (config.groundY - forward.y * PlatformView.PlatformDepthOffset) / up.y;
                }
            }

            float width = Mathf.Max(0.5f, data.ScreenWidthWorld);
            var rng = new System.Random(data.Index * 92821 + (data.IsLevelEnd ? 7919 : 104729));
            bool mirror = rng.NextDouble() < 0.5;

            // 关尾河岸台：陆地在台子前方（屏幕上方）；关首河岸台：陆地在台子后方（屏幕下方）。
            bool landAbove = data.IsLevelEnd;
            dryReeds = !data.IsLevelEnd;
            float landDir = landAbove ? 1f : -1f;
            float riverDir = -landDir;
            float shoreY = waterLocalY - width * 0.12f;

            // 1. 大片陆地：水岸线在 shoreY，陆地向陆地一侧一直铺到屏幕外，水侧透明露出河面。
            //    起点岸边是干枯发黄的草地，终点岸边是茂密翠绿的青草地。
            Sprite landSprite = landAbove ? SpriteFactory.BankLandLush : SpriteFactory.BankLandDry;
            // 陆地的 sortingOrder 必须大于河水（0）且小于台子水上部分（30），才能盖住河面不被河流波纹覆盖。
            SpriteRenderer land = CreateSprite("Land", landSprite, 10, new Vector3(0f, shoreY, 0f));
            SetSpriteSize(land, 18f, 14f);
            land.flipY = landAbove;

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
                SpriteRenderer pad = CreateSprite("LilyPad" + i, SpriteFactory.BankLilyPad, foreground ? 31 : 8,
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
