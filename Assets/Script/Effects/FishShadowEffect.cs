using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 河里游来游去的鱼影：挂在 SceneLand 的地形画布（正对相机的屏幕平面）下，只在两条岸线之间的河面内、镜头附近活动。
    /// 每条鱼大小不同（大鱼游得慢、颜色深），沿缓慢变化的方向游动并随水流漂一点，尾巴左右摆动，出现和离开时淡入淡出。
    /// 鱼影画在河面（sortingOrder 1）之上、水下台身（3）之下：看起来在水下，经过台子时被台身挡住。
    /// 鱼影外观用 Sticker/fish（AssetLibrary.fish，深灰色剪影，图里鱼头朝右上 45.7°，这里转正成鱼头朝 +X）；
    /// 资源缺失时退回代码生成的卡通鱼（身体 + 摆动的尾巴）。
    /// 数量、颜色、透明度、大小、游速、停留时间都在全局表 ConstConfig（fishCount / fishColor / fishAlpha* / fishSize* / fishSpeed* / fishLife*）。
    /// </summary>
    public class FishShadowEffect : MonoBehaviour
    {
        const int SortingOrder = 2;
        /// <summary>鱼影在画布上略微靠后（远离相机），和同一 sortingOrder 的水面波纹重叠时波纹在上。</summary>
        const float DepthBehind = 0.02f;
        /// <summary>河面是斜着看的平面：水平面内的竖直方向投影到屏幕上要压扁。</summary>
        const float WaterPlaneSquash = 0.55f;
        const float WindowHalfHeight = 5.5f;
        static readonly Color DefaultShadowColor = new Color(0.04f, 0.16f, 0.19f, 1f);
        Color ShadowColor = DefaultShadowColor;
        int fishCount;
        float alphaMin;
        float alphaMax;
        float sizeMin;
        float sizeMax;
        float speedSmall;
        float speedLarge;
        float lifeMin;
        float lifeMax;

        class Fish
        {
            public Transform Root;
            public Transform Tail;
            public SpriteRenderer Body;
            public SpriteRenderer TailRenderer;
            public Vector2 Position;   // 画布局部坐标
            public float Direction;    // 水平游动方向：+1 向右，-1 向左（生命周期内不变，避免转向时翻面跳变）
            public float Speed;
            public float Size;         // 身长（世界单位）
            public float Alpha;
            public float Life;
            public float Duration;
            public float Seed;
            public float TailPhase;
            public float LaneY;        // 游动水道的中心高度
            public float WaveAmplitude; // 上下缓慢起伏的幅度
            public float WaveFrequency; // 起伏角速度
            public float WavePhase;
            public float BurstFrequency;
            public float BurstPhase;
        }

        // ---- fish.png（1536×1536）实测：鱼身主轴与水平方向夹角 45.7°（鱼头朝右上），沿主轴长 1076 像素，中点在 (750, 785) ----
        const float ArtAngle = 45.7f;
        const float ArtLengthPx = 1076f;
        const float ArtCenterX = 750f;
        const float ArtCenterY = 785f;
        const float ArtSizePx = 1536f;
        /// <summary>fish.png 剪影本身的灰度（RGB 57），渲染器颜色除以它，最终颜色正好是 fishColor。</summary>
        const float ArtGray = 57f / 255f;

        static Sprite artSprite;
        static Texture2D artTexture;
        bool useArt;
        static Sprite bodySprite;
        static Sprite tailSprite;

        readonly List<Fish> fishes = new List<Fish>();
        Transform canvas;
        float minY;
        float maxY;
        float drift;
        System.Random rng;

        /// <summary>在地形画布下生成鱼影。riverMinY / riverMaxY 为河面可游动的上下范围（画布局部 Y），drift 为水流带动的漂移速度。</summary>
        public static FishShadowEffect Attach(Transform terrainCanvas, float riverMinY, float riverMaxY, float drift, int seed, ConstConfig config)
        {
            if (terrainCanvas == null || config == null || config.fishCount <= 0 || riverMaxY - riverMinY < 0.5f)
            {
                return null;
            }

            var go = new GameObject("FishShadows");
            go.transform.SetParent(terrainCanvas, false);
            var effect = go.AddComponent<FishShadowEffect>();
            effect.canvas = terrainCanvas;
            effect.minY = riverMinY;
            effect.maxY = riverMaxY;
            effect.drift = drift;
            effect.rng = new System.Random(seed);
            effect.ApplyConfig(config);
            effect.Build();
            return effect;
        }

        void ApplyConfig(ConstConfig config)
        {
            fishCount = Mathf.Clamp(config.fishCount, 0, 30);
            Color color;
            ShadowColor = !string.IsNullOrEmpty(config.fishColor) && ColorUtility.TryParseHtmlString(config.fishColor.Trim(), out color)
                ? new Color(color.r, color.g, color.b, 1f)
                : DefaultShadowColor;
            alphaMin = Mathf.Clamp01(config.fishAlphaMin);
            alphaMax = Mathf.Clamp(config.fishAlphaMax, alphaMin, 1f);
            sizeMin = Mathf.Max(0.05f, config.fishSizeMin);
            sizeMax = Mathf.Max(sizeMin, config.fishSizeMax);
            speedSmall = Mathf.Max(0f, config.fishSpeedSmall);
            speedLarge = Mathf.Max(0f, config.fishSpeedLarge);
            lifeMin = Mathf.Max(2.5f, config.fishLifeMin);
            lifeMax = Mathf.Max(lifeMin, config.fishLifeMax);
        }

        void Build()
        {
            EnsureSprites();
            Sprite art = ArtSprite();
            useArt = art != null;
            Vector2 cam = CameraLocal();
            for (int i = 0; i < fishCount; i++)
            {
                var fish = new Fish();
                var root = new GameObject("Fish_" + i).transform;
                root.SetParent(transform, false);
                fish.Root = root;
                if (useArt)
                {
                    // 资源图里鱼是斜的：子节点反向旋转，让鱼头朝根节点的 +X，根节点再按游动方向旋转 / 缩放。
                    fish.Body = CreateRenderer(root, "Body", art);
                    fish.Body.transform.localRotation = Quaternion.Euler(0f, 0f, -ArtAngle);
                    Spawn(fish, cam, true);
                    fishes.Add(fish);
                    continue;
                }

                fish.Body = CreateRenderer(root, "Body", bodySprite);

                var tail = new GameObject("Tail").transform;
                tail.SetParent(root, false);
                // 尾巴轴心接在身体尾柄上（身体贴图从 -0.5 到 +0.5）。
                tail.localPosition = new Vector3(-0.4f, 0f, 0f);
                fish.Tail = tail;
                fish.TailRenderer = CreateRenderer(tail, "TailSprite", tailSprite);

                Spawn(fish, cam, true);
                fishes.Add(fish);
            }
        }

        SpriteRenderer CreateRenderer(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = SortingOrder;
            r.color = new Color(ShadowColor.r, ShadowColor.g, ShadowColor.b, 0f);
            return r;
        }

        float Rand(float a, float b)
        {
            return Mathf.Lerp(a, b, (float)rng.NextDouble());
        }

        void Spawn(Fish fish, Vector2 cam, bool initial)
        {
            float halfWidth = ViewHalfWidth() + 0.8f;
            float lo = Mathf.Max(minY, cam.y - WindowHalfHeight);
            float hi = Mathf.Min(maxY, cam.y + WindowHalfHeight);
            if (hi < lo)
            {
                hi = lo;
            }

            // 小鱼多、大鱼少；小鱼游得快、颜色浅，大鱼游得慢、颜色深。
            float big = Mathf.Pow((float)rng.NextDouble(), 1.6f);
            fish.Size = Mathf.Lerp(sizeMin, sizeMax, big);
            fish.Speed = Mathf.Lerp(speedSmall, speedLarge, big) * Rand(0.85f, 1.15f);
            fish.Alpha = Mathf.Lerp(alphaMin, alphaMax, big);
            fish.Duration = Rand(lifeMin, lifeMax);
            fish.Life = initial ? Rand(0f, fish.Duration * 0.6f) : 0f;
            fish.Seed = Rand(0f, 100f);
            fish.TailPhase = Rand(0f, Mathf.PI * 2f);

            // 水平方向在生命周期内固定（左右都有），鱼只做横向平滑游动 + 缓慢上下起伏，
            // 不再通过噪声积分转向，避免原地打转、撞岸停顿和越过竖直方向时突然翻面。
            fish.Direction = rng.NextDouble() < 0.5 ? 1f : -1f;

            // 每条鱼在河面里选一条不会碰到两岸的水道：中心上下起伏的最远处也留在 [lo+边距, hi-边距] 内，
            // 因此位置用解析正弦计算即可，永远不需要硬 clamp，不会有贴岸卡顿。
            float margin = 0.35f + fish.Size * 0.35f;
            float usableLo = lo + margin;
            float usableHi = hi - margin;
            if (usableHi - usableLo < 0.08f)
            {
                fish.LaneY = (lo + hi) * 0.5f;
                fish.WaveAmplitude = 0f;
            }
            else
            {
                float maxAmp = Mathf.Min(0.42f, (usableHi - usableLo) * 0.42f);
                fish.WaveAmplitude = Rand(maxAmp * 0.35f, maxAmp);
                fish.LaneY = Rand(usableLo + fish.WaveAmplitude, usableHi - fish.WaveAmplitude);
            }

            // 大鱼动作慢一点（起伏、摆尾、速度呼吸都更缓），小鱼更活泼。
            float pace = Mathf.Lerp(1.15f, 0.7f, big);
            fish.WaveFrequency = Rand(0.55f, 0.95f) * pace;
            fish.WavePhase = Rand(0f, Mathf.PI * 2f);
            fish.BurstFrequency = Rand(1.1f, 1.9f) * pace;
            fish.BurstPhase = Rand(0f, Mathf.PI * 2f);

            float startY = fish.LaneY + fish.WaveAmplitude * Mathf.Sin(fish.WavePhase);
            fish.Position = new Vector2(cam.x + Rand(-halfWidth, halfWidth), startY);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || fishes.Count == 0)
            {
                return;
            }

            Vector2 cam = CameraLocal();
            float halfWidth = ViewHalfWidth() + 1.5f;
            float time = Time.time;
            for (int i = 0; i < fishes.Count; i++)
            {
                Fish fish = fishes[i];
                if (fish.Root == null)
                {
                    continue;
                }

                fish.Life += dt;

                // 上下起伏：解析正弦轨迹（只与时间有关，不依赖帧间积分），缓慢顺滑且永不碰岸。
                float wavePhase = time * fish.WaveFrequency + fish.WavePhase;
                float waveCos = Mathf.Cos(wavePhase);
                fish.Position.y = fish.LaneY + fish.WaveAmplitude * Mathf.Sin(wavePhase);

                // 游速平滑地一快一慢（摆尾发力），再叠加水流向右的漂移。
                float burst = 1f + 0.14f * Mathf.Sin(time * fish.BurstFrequency + fish.BurstPhase)
                    + 0.06f * Mathf.Sin(time * fish.BurstFrequency * 1.73f + fish.BurstPhase * 1.7f + 1.1f);
                float speed = fish.Speed * burst;
                fish.Position.x += (fish.Direction * speed + drift) * dt;

                bool outside = fish.Position.x < cam.x - halfWidth || fish.Position.x > cam.x + halfWidth
                    || fish.Position.y < cam.y - WindowHalfHeight - 1f || fish.Position.y > cam.y + WindowHalfHeight + 1f;
                if (fish.Life >= fish.Duration || outside)
                {
                    Spawn(fish, cam, false);
                    continue;
                }

                // 朝向由速度方向决定：水平方向固定，垂直方向随起伏速度平滑变化；不跨竖直方向，不翻面跳变。
                float screenVx = fish.Direction * speed;
                float screenVy = fish.WaveAmplitude * fish.WaveFrequency * waveCos * WaterPlaneSquash;
                float angle = Mathf.Atan2(screenVy, screenVx) * Mathf.Rad2Deg;
                float sway = Mathf.Sin(time * (5f + speed * 6f) + fish.TailPhase);
                bool flip = fish.Direction < 0f;
                fish.Root.localPosition = new Vector3(fish.Position.x, fish.Position.y, DepthBehind);
                fish.Root.localRotation = Quaternion.Euler(0f, 0f, angle + sway * (useArt ? 5f : 3f));
                // 斜着看水面：身体在竖直方向略压扁一点。
                float lengthScale = Mathf.Lerp(0.88f, 1f, Mathf.Abs(screenVx) / Mathf.Max(0.001f, Mathf.Sqrt(screenVx * screenVx + screenVy * screenVy)));
                // 资源图鱼身本来就有宽度（约身长的 1/3），只压扁一点；代码生成的鱼贴图高 0.5，压得多一些。
                float widthScale = useArt ? 0.85f : 0.8f;
                fish.Root.localScale = new Vector3(fish.Size * lengthScale, fish.Size * widthScale * (flip ? -1f : 1f), 1f);
                if (fish.Tail != null)
                {
                    fish.Tail.localRotation = Quaternion.Euler(0f, 0f, sway * 24f * (flip ? -1f : 1f));
                }

                // 出现 / 离开时淡入淡出；鱼影整体随水面光影缓慢明暗变化（平滑正弦，无噪声抖动）。
                float fadeIn = Mathf.Clamp01(fish.Life / 1.2f);
                float fadeOut = Mathf.Clamp01((fish.Duration - fish.Life) / 1.5f);
                float ambience = 0.85f + 0.15f * (0.5f + 0.5f * Mathf.Sin(time * 0.8f + fish.Seed));
                float alpha = fish.Alpha * fadeIn * fadeOut * ambience;
                Color color = new Color(ShadowColor.r, ShadowColor.g, ShadowColor.b, alpha);
                if (useArt)
                {
                    color = new Color(Mathf.Clamp01(color.r / ArtGray), Mathf.Clamp01(color.g / ArtGray), Mathf.Clamp01(color.b / ArtGray), alpha);
                }

                fish.Body.color = color;
                if (fish.TailRenderer != null)
                {
                    fish.TailRenderer.color = color;
                }
            }
        }

        Vector2 CameraLocal()
        {
            Camera cam = Camera.main;
            if (cam == null || canvas == null)
            {
                return Vector2.zero;
            }

            Vector3 local = canvas.InverseTransformPoint(cam.transform.position);
            return new Vector2(local.x, local.y);
        }

        static float ViewHalfWidth()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                return 2.6f;
            }

            return cam.orthographicSize * Mathf.Max(0.3f, cam.aspect);
        }

        // ------------------------------------------------------------ 程序生成的鱼影贴图（白色 + 柔和边缘，由渲染器颜色着色）

        /// <summary>Sticker/fish 的运行时 Sprite：轴心在鱼身中点，1 世界单位 = 鱼身长。资源缺失时返回 null。</summary>
        static Sprite ArtSprite()
        {
            AssetLibrary library = AssetLibrary.Instance;
            Sprite source = library != null ? library.fish : null;
            if (source == null)
            {
                return null;
            }

            Texture2D texture = source.texture;
            if (artSprite == null || artTexture != texture)
            {
                float scale = texture.height / ArtSizePx; // 导入时可能被缩小
                var pivot = new Vector2(ArtCenterX / ArtSizePx, 1f - ArtCenterY / ArtSizePx);
                artSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), pivot,
                    ArtLengthPx * scale, 0, SpriteMeshType.Tight);
                artTexture = texture;
            }

            return artSprite;
        }

        static void EnsureSprites()
        {
            if (bodySprite == null)
            {
                bodySprite = CreateBodySprite();
            }

            if (tailSprite == null)
            {
                tailSprite = CreateTailSprite();
            }
        }

        /// <summary>
        /// 身体（卡通风格）：头朝 +X 的圆滚滚蛋形，鱼头是圆钝的大圆头，向后收成一小段尾柄，两侧一对圆圆的小胸鳍。
        /// 贴图宽 1、高 0.5 世界单位（缩放前），用有向距离场画出柔和的边。
        /// </summary>
        static Sprite CreateBodySprite()
        {
            const int w = 128;
            const int h = 64;
            var tex = NewTexture(w, h);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var p = new Vector2((x + 0.5f) / w, ((y + 0.5f) / h - 0.5f) * 0.5f);

                    // 蛋形身体：前半圆滚滚（大圆头），向后平滑收细到尾柄。
                    float ry = Mathf.Lerp(0.07f, 0.23f, Smooth(0.1f, 0.72f, p.x));
                    float body = EllipseDistance(p - new Vector2(0.56f, 0f), new Vector2(0.42f, ry));
                    // 尾柄：连接尾巴的一小段圆头短棒，和身体圆滑地连在一起。
                    float stem = CapsuleDistance(p, new Vector2(0.08f, 0f), new Vector2(0.2f, 0f), 0.05f);
                    float d = SmoothMin(body, stem, 0.06f);
                    float a = 1f - Smooth(-0.03f, 0.012f, d);

                    // 胸鳍：鱼头后方两侧的小圆片（稍淡）。
                    float fin = Mathf.Min(
                        EllipseDistance(p - new Vector2(0.52f, 0.185f), new Vector2(0.09f, 0.055f)),
                        EllipseDistance(p - new Vector2(0.52f, -0.185f), new Vector2(0.09f, 0.055f)));
                    a = Mathf.Max(a, (1f - Smooth(-0.025f, 0.012f, fin)) * 0.65f);

                    // 中间稍深、边缘更淡，像有厚度的水下影子。
                    float inner = Mathf.Clamp01(-d / 0.12f);
                    a *= Mathf.Lerp(0.8f, 1f, inner);
                    pixels[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        }

        /// <summary>尾巴（卡通风格）：轴心在右端（连接身体），向 -X 张开的圆扇形尾鳍，末端中间圆圆地凹进去。</summary>
        static Sprite CreateTailSprite()
        {
            const int w = 44;
            const int h = 64;
            const float width = 0.34f;
            float height = width * h / w;
            var tex = NewTexture(w, h);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // q.x：0 = 连接处，向尾鳍末端增大；q.y：上下。
                    var q = new Vector2((1f - (x + 0.5f) / w) * width, ((y + 0.5f) / h - 0.5f) * height);
                    float fan = EllipseDistance(q - new Vector2(0.19f, 0f), new Vector2(0.15f, 0.2f));
                    float stem = CapsuleDistance(q, new Vector2(0f, 0f), new Vector2(0.08f, 0f), 0.05f);
                    float d = SmoothMin(fan, stem, 0.08f);
                    // 末端中间圆圆的凹口。
                    float notch = EllipseDistance(q - new Vector2(0.36f, 0f), new Vector2(0.11f, 0.09f));
                    d = Mathf.Max(d, -notch);
                    float a = (1f - Smooth(-0.025f, 0.012f, d)) * Mathf.Lerp(0.95f, 0.75f, Mathf.Clamp01(q.x / width));
                    pixels[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(1f, 0.5f), w / width);
        }

        /// <summary>椭圆的近似有向距离（内部为负）。</summary>
        static float EllipseDistance(Vector2 p, Vector2 r)
        {
            float k = new Vector2(p.x / r.x, p.y / r.y).magnitude;
            return (k - 1f) * Mathf.Min(r.x, r.y);
        }

        /// <summary>线段 a-b 加半径 radius 的胶囊有向距离。</summary>
        static float CapsuleDistance(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
            return (pa - ba * t).magnitude - radius;
        }

        /// <summary>两个形状圆滑合并（k 越大接缝越圆）。</summary>
        static float SmoothMin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }
        /// <summary>和 Shader 的 smoothstep 相同：x 在 e0~e1 之间平滑地从 0 过渡到 1。</summary>
        static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        static Texture2D NewTexture(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "FishShadow",
            };
        }
    }
}
