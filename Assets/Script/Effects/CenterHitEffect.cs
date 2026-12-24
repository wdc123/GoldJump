using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 中心命中特效（脚底光效）：台面上的柔光 + 扩散并淡出的光环 + 向四周迸溅、受重力下落的火花。播完自行销毁。
    /// 颜色按连击数取 ComboStyle（绿、蓝、紫、金、橙、红）；连击越高，光环越大、圈数越多，火花越多、飞得越远，柔光越亮，持续越久。
    /// 特效本体是预制体 Assets/Prefab/Effects/CenterHitEffect.prefab（CenterGlow + CenterRing0~2 + Spark0~25），
    /// 缺少预制体时在代码里兜底搭建同样的结构。
    /// </summary>
    public class CenterHitEffect : MonoBehaviour
    {
        const float BaseDuration = 0.55f;
        const float SparkGravity = 5.2f;
        /// <summary>多圈光环之间的延迟（秒）。</summary>
        const float RingDelay = 0.09f;
        const int MaxRingCount = 3;
        const int MaxSparkCount = 26;

        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        readonly List<Transform> rings = new List<Transform>();
        readonly List<SpriteRenderer> ringRenderers = new List<SpriteRenderer>();
        Transform glow;
        SpriteRenderer glowRenderer;
        float platformSize;
        float strength;
        float duration;
        float glowAlpha;
        Color color;
        float elapsed;
        readonly List<Transform> sparks = new List<Transform>();
        readonly List<Vector3> velocities = new List<Vector3>();
        readonly List<float> sparkSizes = new List<float>();

        /// <summary>
        /// 在 parent 下、逻辑位置 position 处播放；platformSize 为台子外直径（世界单位），决定光环扩散范围；
        /// combo 为本次落地后的连击数（≥1），comboMax 为连击上限（ConstConfig.comboMaxLimit）。
        /// </summary>
        public static CenterHitEffect Spawn(Transform parent, Vector2 position, float platformSize, int combo, int comboMax)
        {
            Vector3 world = IsoWorld.ToWorld(position);
            CenterHitEffect effect = null;
            GameObject root = null;
            AssetLibrary library = AssetLibrary.Instance;
            if (library != null && library.centerHitPrefab != null)
            {
                root = Instantiate(library.centerHitPrefab, parent);
                root.name = "CenterHitEffect";
                effect = root.GetComponent<CenterHitEffect>();
            }

            if (root == null)
            {
                root = new GameObject("CenterHitEffect");
                root.transform.SetParent(parent, false);
                effect = root.AddComponent<CenterHitEffect>();
            }

            root.transform.position = world;
            effect.platformSize = platformSize;
            effect.color = ComboStyle.ColorOf(combo);
            effect.strength = ComboStyle.Strength(combo, comboMax);
            effect.Build(world, ComboStyle.Level(combo));
            return effect;
        }

        void Build(Vector3 world, int level)
        {
            duration = BaseDuration * (1f + 0.5f * strength);

            // 脚底柔光：连击越高越亮。
            Transform glowGo = transform.Find("CenterGlow");
            if (glowGo == null)
            {
                var go = new GameObject("CenterGlow");
                go.transform.SetParent(transform, false);
                glowGo = go.transform;
            }

            glowGo.localPosition = new Vector3(0f, 0.04f, 0f);
            glowGo.localRotation = Quaternion.Euler(90f, 0f, 0f);
            glowRenderer = glowGo.GetComponent<SpriteRenderer>();
            if (glowRenderer == null)
            {
                glowRenderer = glowGo.gameObject.AddComponent<SpriteRenderer>();
            }

            if (glowRenderer.sprite == null)
            {
                glowRenderer.sprite = SpriteFactory.Glow;
            }

            glowRenderer.sortingOrder = 38;
            glowAlpha = Mathf.Lerp(0.35f, 0.9f, strength);
            glow = glowGo;

            // 光环：第 1 档 1 圈，第 3 档起 2 圈，第 5 档起 3 圈。
            int ringCount = 1 + (level >= 2 ? 1 : 0) + (level >= 4 ? 1 : 0);
            for (int i = 0; i < MaxRingCount; i++)
            {
                Transform ringGo = transform.Find("CenterRing" + i);
                if (i >= ringCount)
                {
                    if (ringGo != null)
                    {
                        ringGo.gameObject.SetActive(false);
                    }

                    continue;
                }

                if (ringGo == null)
                {
                    var go = new GameObject("CenterRing" + i);
                    go.transform.SetParent(transform, false);
                    ringGo = go.transform;
                }

                ringGo.gameObject.SetActive(true);
                ringGo.localPosition = new Vector3(0f, 0.045f + 0.002f * i, 0f);
                ringGo.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var renderer = ringGo.GetComponent<SpriteRenderer>();
                if (renderer == null)
                {
                    renderer = ringGo.gameObject.AddComponent<SpriteRenderer>();
                }

                if (renderer.sprite == null)
                {
                    renderer.sprite = SpriteFactory.Ring;
                }

                renderer.sortingOrder = 40;
                rings.Add(ringGo);
                ringRenderers.Add(renderer);
            }

            // 火花：6 ~ 26 颗，连击越高越多、飞得越远。
            int sparkCount = Mathf.RoundToInt(Mathf.Lerp(6f, 26f, strength));
            float speedScale = 1f + 0.6f * strength;
            var block = new MaterialPropertyBlock();
            block.SetColor(ColorId, color);
            block.SetColor(EmissionColorId, color * Mathf.Lerp(0.6f, 1.2f, strength));
            for (int i = 0; i < MaxSparkCount; i++)
            {
                Transform spark = transform.Find("Spark" + i);
                if (i >= sparkCount)
                {
                    if (spark != null)
                    {
                        spark.gameObject.SetActive(false);
                    }

                    continue;
                }

                float size = Random.Range(0.07f, 0.13f) * (1f + 0.3f * strength);
                if (spark == null)
                {
                    GameObject go = IsoMesh.Sphere(transform, "Spark" + i, Vector3.up * 0.06f, size, IsoMaterials.EffectGold);
                    spark = go.transform;
                }
                else
                {
                    spark.gameObject.SetActive(true);
                    spark.localPosition = Vector3.up * 0.06f;
                    spark.localRotation = Quaternion.identity;
                }

                var renderer = spark.GetComponent<Renderer>();
                if (renderer != null)
                {
                    if (renderer.sharedMaterial == null)
                    {
                        renderer.sharedMaterial = IsoMaterials.EffectGold;
                    }

                    renderer.SetPropertyBlock(block);
                }

                float angle = Random.Range(0f, Mathf.PI * 2f);
                Vector3 velocity = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (Random.Range(0.9f, 1.9f) * speedScale);
                velocity.y = Random.Range(1.0f, 2.2f) * speedScale;
                sparks.Add(spark);
                velocities.Add(velocity);
                sparkSizes.Add(size);
                spark.localScale = Vector3.one * size;
            }

            Tick(0f);
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        void Tick(float dt)
        {
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / duration);

            if (glow != null && glowRenderer != null)
            {
                float glowScale = platformSize * Mathf.Lerp(0.55f, 0.9f, strength) * (0.7f + 0.3f * Ease.OutCubic(t));
                glow.localScale = new Vector3(glowScale, glowScale, 1f);
                Color glowColor = color;
                glowColor.a = glowAlpha * (1f - t);
                glowRenderer.color = glowColor;
            }

            float ringEnd = platformSize * Mathf.Lerp(1.4f, 2.1f, strength);
            for (int i = 0; i < rings.Count; i++)
            {
                float ringT = Mathf.Clamp01((elapsed - RingDelay * i) / (duration - RingDelay * i));
                float scale = Mathf.Lerp(0.25f, ringEnd * (1f - 0.18f * i), 1f - Mathf.Pow(1f - ringT, 3f));
                rings[i].localScale = new Vector3(scale, scale, 1f);
                Color ringColor = color;
                ringColor.a = elapsed < RingDelay * i ? 0f : 1f - ringT;
                ringRenderers[i].color = ringColor;
            }

            for (int i = 0; i < sparks.Count; i++)
            {
                Vector3 velocity = velocities[i];
                velocity.y -= SparkGravity * dt;
                velocities[i] = velocity;
                sparks[i].position += velocity * dt;
                sparks[i].localScale = Vector3.one * Mathf.Max(0.001f, sparkSizes[i] * (1f - t));
            }

            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }
    }
}
