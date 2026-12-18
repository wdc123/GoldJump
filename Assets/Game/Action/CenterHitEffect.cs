using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>中心命中特效：台面上扩散并淡出的金色光环 + 向四周迸溅、受重力下落的金色火花。播完自行销毁。</summary>
    public class CenterHitEffect : MonoBehaviour
    {
        const float Duration = 0.55f;
        const int SparkCount = 10;
        const float SparkGravity = 5.2f;

        Transform ring;
        SpriteRenderer ringRenderer;
        float platformSize;
        float elapsed;
        readonly List<Transform> sparks = new List<Transform>();
        readonly List<Vector3> velocities = new List<Vector3>();
        readonly List<float> sparkSizes = new List<float>();

        /// <summary>在 parent 下、逻辑位置 position 处播放；platformSize 为台子外直径（世界单位），决定光环扩散范围。</summary>
        public static CenterHitEffect Spawn(Transform parent, Vector2 position, float platformSize)
        {
            Vector3 world = IsoWorld.ToWorld(position);
            var root = new GameObject("CenterHitEffect");
            root.transform.SetParent(parent, false);
            root.transform.position = world;
            var effect = root.AddComponent<CenterHitEffect>();
            effect.platformSize = platformSize;
            effect.Build(world);
            return effect;
        }

        void Build(Vector3 world)
        {
            var ringGo = new GameObject("CenterRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.position = world + Vector3.up * 0.045f;
            ringGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ringRenderer = ringGo.AddComponent<SpriteRenderer>();
            ringRenderer.sprite = SpriteFactory.Ring;
            ringRenderer.sortingOrder = 20;
            ringRenderer.color = new Color(1f, 0.82f, 0.28f, 1f);
            ring = ringGo.transform;

            for (int i = 0; i < SparkCount; i++)
            {
                float size = Random.Range(0.07f, 0.13f);
                GameObject go = IsoMesh.Sphere(transform, "Spark" + i, Vector3.up * 0.06f, size, IsoMaterials.EffectGold);
                float angle = Random.Range(0f, Mathf.PI * 2f);
                Vector3 velocity = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(0.9f, 1.9f);
                velocity.y = Random.Range(1.0f, 2.2f);
                sparks.Add(go.transform);
                velocities.Add(velocity);
                sparkSizes.Add(size);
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
            float t = Mathf.Clamp01(elapsed / Duration);

            float scale = Mathf.Lerp(0.25f, platformSize * 1.55f, 1f - Mathf.Pow(1f - t, 3f));
            ring.localScale = new Vector3(scale, scale, 1f);
            Color color = ringRenderer.color;
            color.a = 1f - t;
            ringRenderer.color = color;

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
