using UnityEngine;

namespace GoldJump
{
    /// <summary>预生成平台的数据。位置、尺寸、形状和判定都使用二维逻辑坐标，显示时再映射到等距 3D 场景。</summary>
    public class PlatformData
    {
        public int Index;
        public int Step;
        public Vector2 Center;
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
        public bool GoldRewardConsumed;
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

        public float HalfSizeWorld
        {
            get { return OuterRadiusWorld; }
        }

        public void Reveal(Transform root, GlobalConfig config)
        {
            if (View != null)
            {
                return;
            }

            var go = new GameObject("Platform_" + Index + (IsGold ? "_Gold" : string.Empty));
            go.transform.SetParent(root, false);
            go.transform.position = IsoWorld.ToWorld(Center);
            View = go;

            var view = go.AddComponent<PlatformView>();
            view.Build(this, config);
        }
    }

    /// <summary>
    /// 台子外观：统一使用配置的资源贴图展示（普通台子取 PlatformConfig.PhotoPath，金色台子取 goldPlatformPath），
    /// 不再使用 3D 叠层；金色台子额外保留金色点光源呼吸光。同时负责出现动画。
    /// </summary>
    public class PlatformView : MonoBehaviour
    {
        // 正交相机下沿相机前向（远离相机方向）平移不会改变屏幕位置，但能让平台贴图整体位于棋子后方，
        // 避免平台贴图平面从棋子模型中间切过造成棋子“穿透/被台面盖住”的观感。
        const float PlatformDepthOffset = 0.6f;

        float popTime = 0.18f;
        float elapsed;
        bool gold;
        Light goldLight;
        float goldLightBase;
        Transform visual;

        public void Build(PlatformData data, GlobalConfig config)
        {
            popTime = Mathf.Max(0.02f, config.platformPopTime);
            gold = data.IsGold;

            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);

            // 所有台子（含金色台子）都直接展示配置的资源图；资源缺失时才用程序化圆形贴图兜底。
            if (!BuildSprite(data))
            {
                BuildFallbackSprite(data);
            }

            if (gold)
            {
                AddGoldLight();
            }

            Camera cam = Camera.main;
            if (cam != null)
            {
                visual.position = transform.position + cam.transform.forward * PlatformDepthOffset;
            }

            visual.localScale = new Vector3(0.82f, 0.88f, 0.82f);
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
            CreateSpriteObject(sprite, desiredWidth);
            return true;
        }

        void BuildFallbackSprite(PlatformData data)
        {
            Sprite sprite = gold ? SpriteFactory.GoldPlatform : SpriteFactory.Circle;
            if (sprite == null)
            {
                return;
            }

            CreateSpriteObject(sprite, data.SizeWorld);
        }

        void CreateSpriteObject(Sprite sprite, float desiredWidth)
        {
            var go = new GameObject("Sprite");
            go.transform.SetParent(visual, false);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = Color.white;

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

        void AddGoldLight()
        {
            var lightGo = new GameObject("GoldLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            goldLight = lightGo.AddComponent<Light>();
            goldLight.type = LightType.Point;
            goldLight.color = new Color(1f, 0.78f, 0.28f);
            goldLight.range = 3.2f;
            goldLight.intensity = 0.75f;
            goldLight.shadows = LightShadows.None;
            goldLightBase = goldLight.intensity;
        }

        void Update()
        {
            if (elapsed < popTime)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / popTime);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                visual.localScale = new Vector3(
                    Mathf.Lerp(0.82f, 1f, eased),
                    Mathf.Lerp(0.88f, 1f, eased),
                    Mathf.Lerp(0.82f, 1f, eased));
            }

            if (gold && goldLight != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.4f + transform.position.x * 0.6f);
                goldLight.intensity = Mathf.Lerp(goldLightBase * 0.7f, goldLightBase * 1.25f, pulse);
            }
        }
    }
}
