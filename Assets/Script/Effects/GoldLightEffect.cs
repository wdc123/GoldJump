using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 金色台子常驻特效（挂在台子 Visual 下，跟随台子下落 / 回弹，随台子销毁）：
    ///  - 台子背后的两层金色柔光光晕，呼吸式明暗与缩放；
    ///  - 两圈从台子边缘向外扩散并淡出的金色光环；
    ///  - 台面边缘 4 颗闪烁的四角星光；
    ///  - 从台面缓缓升起、左右轻摆并淡出的金色光点 / 星光粒子；
    ///  - 台子上方的金色点光源（呼吸式明暗）。
    /// 贴图全部用 SpriteFactory 程序化生成的 Glow / Ring / Sparkle，不依赖额外资源。
    /// </summary>
    public class GoldLightEffect : MonoBehaviour
    {
        const float BaseIntensity = 0.75f;
        const float PulseSpeed = 3.4f;
        const float HaloPulseSpeed = 2.2f;
        const float RipplePeriod = 2.4f;
        const int TwinkleCount = 4;
        const int RippleCount = 2;
        const int RisingSparkleCount = 12;

        static readonly Color HaloColor = new Color(1f, 0.80f, 0.30f, 0.55f);
        static readonly Color InnerHaloColor = new Color(1f, 0.92f, 0.58f, 0.42f);
        static readonly Color RippleColor = new Color(1f, 0.82f, 0.36f, 1f);
        static readonly Color SparkleWarm = new Color(1f, 0.84f, 0.38f, 1f);
        static readonly Color SparklePale = new Color(1f, 0.97f, 0.78f, 1f);

        class Twinkle
        {
            public Transform Tr;
            public SpriteRenderer Renderer;
            public float Phase;
            public float Speed;
            public float Size;
            public float BaseRot;
            public float Spin;
            public Color Color;
        }

        class Sparkle
        {
            public Transform Tr;
            public SpriteRenderer Renderer;
            public Vector3 Origin;
            public float Life;
            public float P;
            public float Rise;
            public float Sway;
            public float SwayFreq;
            public float Size;
            public float BaseRot;
            public float Spin;
            public float Twinkle;
            public float TwinklePhase;
            public Color Color;
        }

        Light goldLight;
        SpriteRenderer outerHalo;
        SpriteRenderer innerHalo;
        Vector3 outerHaloScale;
        Vector3 innerHaloScale;
        SpriteRenderer[] rippleRenderers;
        Twinkle[] twinkles;
        Sparkle[] sparkles;
        System.Random rng;
        float width;
        float seed;

        /// <summary>给金色台子挂上发光 + 粒子特效。visual 为正对相机的台子外观节点（局部 XY 即屏幕平面）。</summary>
        public static GoldLightEffect Attach(Transform visual, PlatformData data)
        {
            if (visual == null || data == null)
            {
                return null;
            }

            GoldLightEffect effect = null;
            AssetLibrary library = AssetLibrary.Instance;
            if (library != null && library.goldLightPrefab != null)
            {
                // 特效本体是预制体 Assets/Prefab/Effects/GoldLightEffect.prefab，挂到台子 Visual 下跟随台子移动 / 销毁。
                GameObject instance = Instantiate(library.goldLightPrefab, visual);
                instance.name = "GoldLightEffect";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                effect = instance.GetComponent<GoldLightEffect>();
            }

            if (effect == null)
            {
                effect = visual.gameObject.AddComponent<GoldLightEffect>();
            }

            effect.Build(data);
            return effect;
        }

        void Build(PlatformData data)
        {
            width = Mathf.Max(0.4f, data.ScreenWidthWorld);
            seed = data.Index * 7.919f + 1.37f;
            rng = new System.Random(data.Index * 7919 + 104729);

            // 点光源：照亮台子附近使用 Standard 材质的 3D 物体。
            Transform lightTransform = transform.Find("GoldLight");
            if (lightTransform == null)
            {
                var lightGo = new GameObject("GoldLight");
                lightGo.transform.SetParent(transform, false);
                lightTransform = lightGo.transform;
            }

            lightTransform.localPosition = new Vector3(0f, 0.75f, -0.1f);
            goldLight = lightTransform.GetComponent<Light>();
            if (goldLight == null)
            {
                goldLight = lightTransform.gameObject.AddComponent<Light>();
            }

            goldLight.type = LightType.Point;
            goldLight.color = new Color(1f, 0.78f, 0.28f);
            goldLight.range = 3.4f;
            goldLight.intensity = BaseIntensity;
            goldLight.shadows = LightShadows.None;

            // 台子背后的两层柔光光晕：外层暖金、内层亮黄。
            outerHalo = CreateSprite("GoldHaloOuter", SpriteFactory.Glow, 24, HaloColor);
            outerHalo.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            outerHaloScale = new Vector3(width * 2.5f, width * 2.05f, 1f);
            outerHalo.transform.localScale = outerHaloScale;

            innerHalo = CreateSprite("GoldHaloInner", SpriteFactory.Glow, 25, InnerHaloColor);
            innerHalo.transform.localPosition = new Vector3(0f, -0.12f, 0f);
            innerHaloScale = new Vector3(width * 1.55f, width * 1.28f, 1f);
            innerHalo.transform.localScale = innerHaloScale;

            // 向外扩散的金色光环。
            rippleRenderers = new SpriteRenderer[RippleCount];
            for (int i = 0; i < RippleCount; i++)
            {
                SpriteRenderer ring = CreateSprite("GoldRipple" + i, SpriteFactory.Ring, 26, RippleColor);
                ring.transform.localPosition = new Vector3(0f, -0.12f, 0f);
                ring.transform.localScale = Vector3.one * 0.01f;
                rippleRenderers[i] = ring;
            }

            // 台面边缘闪烁的四角星光。
            twinkles = new Twinkle[TwinkleCount];
            float[] baseAngles = { 205f, 335f, 95f, 140f };
            float rx = width * 0.5f;
            float ry = width * 0.3f;
            for (int i = 0; i < TwinkleCount; i++)
            {
                float angle = (baseAngles[i] + Range(-18f, 18f)) * Mathf.Deg2Rad;
                var tw = new Twinkle();
                tw.Renderer = CreateSprite("GoldTwinkle" + i, SpriteFactory.Sparkle, 36, Color.white);
                tw.Tr = tw.Renderer.transform;
                tw.Tr.localPosition = new Vector3(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry + 0.02f, 0f);
                tw.Phase = Range(0f, 1f);
                tw.Speed = Range(0.55f, 0.9f);
                tw.Size = width * Range(0.2f, 0.3f);
                tw.BaseRot = Range(0f, 90f);
                tw.Spin = Range(-35f, 35f);
                tw.Color = Color.Lerp(SparkleWarm, SparklePale, Range(0f, 1f));
                tw.Color.a = 1f;
                tw.Tr.localScale = Vector3.one * 0.001f;
                twinkles[i] = tw;
            }

            // 从台面缓缓升起的光点 / 星光粒子。
            sparkles = new Sparkle[RisingSparkleCount];
            for (int i = 0; i < RisingSparkleCount; i++)
            {
                var sp = new Sparkle();
                sp.Renderer = CreateSprite("GoldSparkle" + i, SpriteFactory.Sparkle, 36, Color.white);
                sp.Tr = sp.Renderer.transform;
                RespawnSparkle(sp);
                // 初始相位错开，画面一开始就有粒子在飘。
                sp.P = Range(0f, 1f);
                sparkles[i] = sp;
                UpdateSparkle(sp);
            }
        }

        SpriteRenderer CreateSprite(string name, Sprite sprite, int sortingOrder, Color color)
        {
            // 优先复用预制体里已经摆好的子节点（GoldHaloOuter / GoldRipple0 / GoldTwinkle0 / GoldSparkle0 ...），
            // 缺少预制体时兜底新建同样的节点。
            Transform existing = transform.Find(name);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(name);
                go.transform.SetParent(transform, false);
            }

            var renderer = go.GetComponent<SpriteRenderer>();
            if (renderer == null)
            {
                renderer = go.AddComponent<SpriteRenderer>();
            }

            if (renderer.sprite == null)
            {
                renderer.sprite = sprite;
            }

            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        float Range(float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }

        void RespawnSparkle(Sparkle p)
        {
            p.Origin = new Vector3(Range(-0.42f, 0.42f) * width, Range(-0.14f, 0.14f) * width, 0f);
            p.Life = Range(1.3f, 2.3f);
            p.P = 0f;
            p.Rise = Range(0.55f, 1.15f) * width;
            p.Sway = Range(0.05f, 0.16f) * width;
            p.SwayFreq = Range(0.6f, 1.4f);
            bool star = rng.NextDouble() < 0.6;
            p.Size = width * (star ? Range(0.12f, 0.22f) : Range(0.08f, 0.16f));
            p.BaseRot = Range(0f, 90f);
            p.Spin = Range(-100f, 100f);
            p.Twinkle = Range(2.5f, 5.5f);
            p.TwinklePhase = Range(0f, Mathf.PI * 2f);
            p.Color = Color.Lerp(SparkleWarm, SparklePale, Range(0f, 1f));
            p.Color.a = Range(0.55f, 0.9f);
            p.Renderer.sprite = star ? SpriteFactory.Sparkle : SpriteFactory.Glow;
        }

        void Update()
        {
            float time = Time.time;
            float dt = Time.deltaTime;

            float pulse = 0.5f + 0.5f * Mathf.Sin(time * PulseSpeed + seed);
            if (goldLight != null)
            {
                goldLight.intensity = Mathf.Lerp(BaseIntensity * 0.7f, BaseIntensity * 1.25f, pulse);
            }

            float breath = 0.5f + 0.5f * Mathf.Sin(time * HaloPulseSpeed + seed);
            if (outerHalo != null)
            {
                outerHalo.transform.localScale = outerHaloScale * Mathf.Lerp(0.94f, 1.08f, breath);
                Color c = HaloColor;
                c.a = HaloColor.a * Mathf.Lerp(0.72f, 1.15f, breath);
                outerHalo.color = c;
            }

            if (innerHalo != null)
            {
                float breath2 = 0.5f + 0.5f * Mathf.Sin(time * HaloPulseSpeed + seed + 1.1f);
                innerHalo.transform.localScale = innerHaloScale * Mathf.Lerp(0.95f, 1.07f, breath2);
                Color c = InnerHaloColor;
                c.a = InnerHaloColor.a * Mathf.Lerp(0.7f, 1.2f, breath2);
                innerHalo.color = c;
            }

            if (rippleRenderers != null)
            {
                for (int i = 0; i < rippleRenderers.Length; i++)
                {
                    SpriteRenderer ring = rippleRenderers[i];
                    if (ring == null)
                    {
                        continue;
                    }

                    float p = Mathf.Repeat(time / RipplePeriod + seed * 0.13f + (float)i / rippleRenderers.Length, 1f);
                    float eased = Ease.OutCubic(p);
                    float sx = width * Mathf.Lerp(0.95f, 2.6f, eased);
                    float sy = width * Mathf.Lerp(0.78f, 2.05f, eased);
                    ring.transform.localScale = new Vector3(sx, sy, 1f);
                    Color c = RippleColor;
                    c.a = 0.5f * Mathf.Pow(1f - p, 1.5f) * Mathf.Clamp01(p * 8f);
                    ring.color = c;
                }
            }

            if (twinkles != null)
            {
                for (int i = 0; i < twinkles.Length; i++)
                {
                    Twinkle tw = twinkles[i];
                    float p = Mathf.Repeat(time * tw.Speed + tw.Phase, 1f);
                    float lit = Mathf.Pow(Mathf.Sin(p * Mathf.PI), 1.4f);
                    float s = tw.Size * (0.2f + lit);
                    tw.Tr.localScale = new Vector3(s, s, 1f);
                    tw.Tr.localRotation = Quaternion.Euler(0f, 0f, tw.BaseRot + time * tw.Spin);
                    Color c = tw.Color;
                    c.a = lit;
                    tw.Renderer.color = c;
                }
            }

            if (sparkles != null)
            {
                for (int i = 0; i < sparkles.Length; i++)
                {
                    Sparkle sp = sparkles[i];
                    if (sp.Tr == null)
                    {
                        continue;
                    }

                    sp.P += dt / sp.Life;
                    if (sp.P >= 1f)
                    {
                        RespawnSparkle(sp);
                    }

                    UpdateSparkle(sp);
                }
            }
        }

        void UpdateSparkle(Sparkle sp)
        {
            float t = Mathf.Clamp01(sp.P);
            float fadeIn = Mathf.Clamp01(t / 0.16f);
            float fadeOut = 1f - Mathf.Clamp01((t - 0.5f) / 0.5f);
            float twinkle = 0.72f + 0.28f * Mathf.Sin(t * sp.Life * sp.Twinkle + sp.TwinklePhase);
            float x = sp.Origin.x + Mathf.Sin(t * Mathf.PI * 2f * sp.SwayFreq + sp.TwinklePhase) * sp.Sway
                      * Mathf.Clamp01(t * 2.5f);
            float y = sp.Origin.y + sp.Rise * Ease.OutCubic(t);
            sp.Tr.localPosition = new Vector3(x, y, 0f);
            float grow = Mathf.Sin(t * Mathf.PI);
            float s = sp.Size * (0.35f + 0.65f * grow);
            sp.Tr.localScale = new Vector3(s, s, 1f);
            sp.Tr.localRotation = Quaternion.Euler(0f, 0f, sp.BaseRot + t * sp.Life * sp.Spin);
            Color c = sp.Color;
            c.a = sp.Color.a * fadeIn * fadeOut * twinkle;
            sp.Renderer.color = c;
        }
    }
}
