using UnityEngine;

namespace GoldJump
{
    /// <summary>预生成平台的数据。位置、尺寸、形状和判定都使用二维逻辑坐标，显示时再映射到等距 3D 场景。</summary>
    public class PlatformData
    {
        public int Index;
        public int Step;
        public Vector2 Center;
        public float SizePx;
        public PlatformType Type;
        public string PhotoPath;
        public bool IsGold;
        public bool GoldRewardConsumed;
        public GameObject View;

        public float SizeWorld
        {
            get { return SizePx / ConfigLoader.PixelsPerUnit; }
        }

        public float HalfSizeWorld
        {
            get { return SizeWorld * 0.5f; }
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
    /// 台子外观：普通台子使用 PlatformConfig.PhotoPath 配置的贴图，金台使用 3D 叠层 + 呼吸光。
    /// 同时负责出现动画。
    /// </summary>
    public class PlatformView : MonoBehaviour
    {
        const float TopPlateHeight = 0.028f;
        const float BodyTopOffset = -0.02f;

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

            // 普通台子优先使用配置里的贴图；贴图缺失时才回退到程序化 3D 台子。
            // 金台保持金色 3D 外观，避免普通贴图被染成不自然的颜色。
            if (gold || !BuildSprite(data))
            {
                BuildBlock(data, config);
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

            var go = new GameObject("Sprite");
            go.transform.SetParent(visual, false);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = Color.white;

            float widthRatio = Mathf.Max(0.01f, SpriteFactory.GetPlatformSpriteWidthRatio(data.PhotoPath, data.Type));
            float desiredWidth = data.SizeWorld / widthRatio;
            float spriteWidth = sprite.bounds.size.x;
            float scale = spriteWidth > 0.0001f ? desiredWidth / spriteWidth : 1f;
            go.transform.localScale = new Vector3(scale, scale, 1f);

            // 配置图是按等距视角预渲染的，让 Sprite 正对相机即可保持原来的立体感。
            Camera cam = Camera.main;
            if (cam != null)
            {
                visual.rotation = cam.transform.rotation;
            }

            return true;
        }

        void BuildBlock(PlatformData data, GlobalConfig config)
        {
            int layers = Mathf.Max(1, config.platformLayerCount);
            float bodyHeight = Mathf.Max(0.2f, config.platformBodyHeight);
            float layerHeight = bodyHeight / layers;
            float size = data.SizeWorld;

            for (int i = 0; i < layers; i++)
            {
                float topY = BodyTopOffset - i * layerHeight;
                Material material;
                if (gold)
                {
                    material = (i % 2 == 0) ? IsoMaterials.GoldSideLight : IsoMaterials.GoldSide;
                }
                else if (i == layers - 1)
                {
                    material = IsoMaterials.SideDark;
                }
                else
                {
                    material = (i % 2 == 0) ? IsoMaterials.SideLight : IsoMaterials.SideMid;
                }

                CreateShape(visual, "Layer_" + i, new Vector3(0f, topY, 0f), size, layerHeight, data.Type, material);
            }

            // 顶面单独一层，保证台面是浅色，侧面由叠层材质表现。
            CreateShape(visual, "TopPlate", Vector3.zero, size,
                TopPlateHeight, data.Type, gold ? IsoMaterials.GoldTop : IsoMaterials.Top);

            if (gold)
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
        }

        static void CreateShape(Transform parent, string name, Vector3 topCenter, float size, float height,
            PlatformType type, Material material)
        {
            switch (type)
            {
                case PlatformType.Square:
                    IsoMesh.Cube(parent, name, topCenter, size, height, material);
                    break;
                case PlatformType.Triangle:
                    IsoMesh.Prism(parent, name, topCenter, size, height, material);
                    break;
                default:
                    IsoMesh.Cylinder(parent, name, topCenter, size, height, material);
                    break;
            }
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
