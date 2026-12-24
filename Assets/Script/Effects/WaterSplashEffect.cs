using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 台子落水水花：水面上扩散的两圈白沫光环 + 向外迸溅再落回水面的水珠。
    /// 配合 RiverWater.AddImpact 的着色器冲击波（水浪翻滚）一起播放，播完自行销毁。
    /// 特效本体是预制体 Assets/Prefab/Effects/WaterSplashEffect.prefab（Ring0~2 三圈扩散水波 + Drop0~13 水珠），
    /// 由台子落水动作动画 PlatformDrop.anim 的关键帧事件 OnDropImpact 调用生成；缺少预制体时在代码里兜底搭建同样的结构。
    /// 水花只做水波扩散和水珠四溅，不再带动平台晃动。
    /// </summary>
    public class WaterSplashEffect : MonoBehaviour
    {
        const float Duration = 1.05f;
        const float RingDuration = 0.85f;
        const float Gravity = 9f;
        const int DropletCount = 14;
        const int RingCount = 3;

        struct RingState
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public float Delay;
            public float StartSize;
            public float EndSize;
        }

        readonly List<RingState> rings = new List<RingState>();
        readonly List<Transform> droplets = new List<Transform>();
        readonly List<Vector3> velocities = new List<Vector3>();
        readonly List<float> dropletSizes = new List<float>();

        float radius;
        float strength;
        float elapsed;

        public static WaterSplashEffect Spawn(Transform parent, Vector3 waterWorldPosition, float radius, float strength)
        {
            if (strength <= 0f)
            {
                return null;
            }

            WaterSplashEffect effect = null;
            GameObject root = null;
            AssetLibrary library = AssetLibrary.Instance;
            if (library != null && library.waterSplashPrefab != null)
            {
                root = Instantiate(library.waterSplashPrefab, parent);
                root.name = "WaterSplashEffect";
                effect = root.GetComponent<WaterSplashEffect>();
            }

            if (root == null)
            {
                root = new GameObject("WaterSplashEffect");
                root.transform.SetParent(parent, false);
                effect = root.AddComponent<WaterSplashEffect>();
            }

            // 略高于水面，避免被水面网格盖住。
            root.transform.position = new Vector3(waterWorldPosition.x, waterWorldPosition.y + 0.06f, waterWorldPosition.z);
            effect.radius = Mathf.Max(0.2f, radius);
            effect.strength = Mathf.Clamp(strength, 0.3f, 2.5f);
            effect.Build();
            return effect;
        }

        void Build()
        {
            Sprite ringSprite = SpriteFactory.Ring;
            for (int i = 0; i < RingCount; i++)
            {
                Transform ringTransform = transform.Find("Ring" + i);
                if (ringTransform == null)
                {
                    var go = new GameObject("Ring" + i);
                    go.transform.SetParent(transform, false);
                    ringTransform = go.transform;
                }

                var renderer = ringTransform.GetComponent<SpriteRenderer>();
                if (renderer == null)
                {
                    renderer = ringTransform.gameObject.AddComponent<SpriteRenderer>();
                }

                if (renderer.sprite == null)
                {
                    renderer.sprite = ringSprite;
                }

                ringTransform.localPosition = Vector3.zero;
                ringTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                ringTransform.localScale = Vector3.one * 0.01f;
                renderer.color = new Color(0.94f, 0.99f, 1f, 0.9f);
                // 水面队列(2990)之后、台子水上部分(3000 队列，order 0)之前，显得水花绕着台身。
                renderer.sortingOrder = 5;

                rings.Add(new RingState
                {
                    Transform = ringTransform,
                    Renderer = renderer,
                    Delay = i * 0.1f,
                    StartSize = radius * (i == 0 ? 1.2f : i == 1 ? 0.95f : 0.72f),
                    EndSize = radius * (i == 0 ? 4.8f : i == 1 ? 3.8f : 2.9f) * (0.85f + 0.15f * strength),
                });
            }

            for (int i = 0; i < DropletCount; i++)
            {
                float size = Random.Range(0.045f, 0.085f) * (0.85f + 0.25f * strength);
                Transform dropTransform = transform.Find("Drop" + i);
                if (dropTransform == null)
                {
                    GameObject created = IsoMesh.Sphere(transform, "Drop" + i, new Vector3(0f, 0.02f, 0f), 1f,
                        IsoMaterials.EffectWhite);
                    dropTransform = created.transform;
                }
                else
                {
                    dropTransform.gameObject.SetActive(true);
                    dropTransform.localPosition = new Vector3(0f, 0.02f, 0f);
                    var meshRenderer = dropTransform.GetComponent<MeshRenderer>();
                    if (meshRenderer != null && meshRenderer.sharedMaterial == null)
                    {
                        meshRenderer.sharedMaterial = IsoMaterials.EffectWhite;
                    }
                }

                float angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(0.9f, 2.0f) * (0.8f + 0.3f * strength);
                Vector3 velocity = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * speed;
                velocity.y = Random.Range(2.3f, 4.0f) * (0.85f + 0.25f * strength);
                droplets.Add(dropTransform);
                velocities.Add(velocity);
                dropletSizes.Add(size);
                dropTransform.localScale = Vector3.one * size;
            }

            // 预制体里如果有超出的备用节点，收起来。
            for (int i = DropletCount; ; i++)
            {
                Transform extra = transform.Find("Drop" + i);
                if (extra == null)
                {
                    break;
                }

                extra.gameObject.SetActive(false);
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

            for (int i = 0; i < rings.Count; i++)
            {
                RingState ring = rings[i];
                if (ring.Transform == null)
                {
                    continue;
                }

                float t = Mathf.Clamp01((elapsed - ring.Delay) / RingDuration);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                float size = Mathf.Lerp(ring.StartSize, ring.EndSize, eased);
                ring.Transform.localScale = new Vector3(size, size, 1f);

                Color color = ring.Renderer.color;
                float alpha = (1f - t) * (1f - t) * 0.85f * Mathf.Min(1f, strength);
                color.a = alpha;
                ring.Renderer.color = color;
            }

            for (int i = 0; i < droplets.Count; i++)
            {
                Transform drop = droplets[i];
                if (drop == null)
                {
                    continue;
                }

                Vector3 velocity = velocities[i];
                velocity.y -= Gravity * dt;
                velocities[i] = velocity;
                Vector3 position = drop.localPosition + velocity * dt;
                drop.localPosition = position;

                float scale = dropletSizes[i] * Mathf.Clamp01(1f - elapsed / Duration);
                if (position.y < -0.04f)
                {
                    scale = 0f;
                }

                drop.localScale = Vector3.one * scale;
            }

            if (elapsed >= Duration)
            {
                Destroy(gameObject);
            }
        }
    }
}
