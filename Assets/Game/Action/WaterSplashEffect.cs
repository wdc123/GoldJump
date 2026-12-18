using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 台子落水水花：水面上扩散的两圈白沫光环 + 向外迸溅再落回水面的水珠。
    /// 配合 RiverWater.AddImpact 的着色器冲击波（水浪翻滚）一起播放，播完自行销毁。
    /// </summary>
    public class WaterSplashEffect : MonoBehaviour
    {
        const float Duration = 0.95f;
        const float RingDuration = 0.78f;
        const float Gravity = 9f;
        const int DropletCount = 8;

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

            var root = new GameObject("WaterSplashEffect");
            root.transform.SetParent(parent, false);
            // 略高于水面，避免被水面网格盖住。
            root.transform.position = new Vector3(waterWorldPosition.x, waterWorldPosition.y + 0.06f, waterWorldPosition.z);
            var effect = root.AddComponent<WaterSplashEffect>();
            effect.radius = Mathf.Max(0.2f, radius);
            effect.strength = Mathf.Clamp(strength, 0.3f, 2.5f);
            effect.Build();
            return effect;
        }

        void Build()
        {
            Sprite ringSprite = SpriteFactory.Ring;
            if (ringSprite != null)
            {
                for (int i = 0; i < 2; i++)
                {
                    var go = new GameObject("SplashRing" + i);
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = Vector3.zero;
                    go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    go.transform.localScale = Vector3.one * 0.01f;

                    var renderer = go.AddComponent<SpriteRenderer>();
                    renderer.sprite = ringSprite;
                    renderer.color = new Color(0.94f, 0.99f, 1f, 0.9f);
                    // 水面队列(2990)之后、台子水上部分(3000 队列，order 0)之前，显得水花绕着台身。
                    renderer.sortingOrder = -1;

                    rings.Add(new RingState
                    {
                        Transform = go.transform,
                        Renderer = renderer,
                        Delay = i * 0.12f,
                        StartSize = radius * (i == 0 ? 1.2f : 0.9f),
                        EndSize = radius * (i == 0 ? 4.4f : 3.2f) * (0.85f + 0.15f * strength),
                    });
                }
            }

            for (int i = 0; i < DropletCount; i++)
            {
                float size = Random.Range(0.045f, 0.085f) * (0.85f + 0.25f * strength);
                GameObject go = IsoMesh.Sphere(transform, "SplashDrop" + i, new Vector3(0f, 0.02f, 0f), size,
                    IsoMaterials.EffectWhite);
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(0.8f, 1.8f) * (0.8f + 0.3f * strength);
                Vector3 velocity = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * speed;
                velocity.y = Random.Range(2.1f, 3.7f) * (0.85f + 0.25f * strength);
                droplets.Add(go.transform);
                velocities.Add(velocity);
                dropletSizes.Add(size);
                go.transform.localScale = Vector3.one * size;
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
