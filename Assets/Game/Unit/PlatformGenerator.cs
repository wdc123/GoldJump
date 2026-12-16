using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 后台预生成平台池。池中只保存数据；平台转为“可视”时才创建 GameObject。
    /// </summary>
    public class PlatformGenerator
    {
        readonly GlobalConfig config;
        readonly List<BarrierConfig> barriers;
        readonly List<PlatformConfig> platformConfigs;

        readonly List<PlatformData> pool = new List<PlatformData>();
        readonly List<PlatformData> active = new List<PlatformData>();

        // 画面只展示“上一个 / 当前 / 下一个”三块台子。
        const int VisibleNeighborCount = 1;

        Transform root;
        int currentActiveIndex;
        int nextIndex;
        // 当 nextIndex 在 BarrierConfig 中没有匹配的分段时置为 true，之后不再生成新平台（通关）。
        bool generationFinished;
        // 当前累计的台子缩小比例：每生成一个平台先按该步分段的缩小概率判定是否缩小，
        // 若缩小则在 [scaleReduceMin, scaleReduceMax] 中随机一个值累加进来。
        float accumulatedShrink;

        public PlatformGenerator(GlobalConfig config, List<BarrierConfig> barriers, List<PlatformConfig> platformConfigs)
        {
            this.config = config;
            this.barriers = barriers;
            this.platformConfigs = platformConfigs;
        }

        public PlatformData Current
        {
            get { return currentActiveIndex >= 0 && currentActiveIndex < active.Count ? active[currentActiveIndex] : null; }
        }

        public PlatformData NextTarget
        {
            get { return currentActiveIndex + 1 < active.Count ? active[currentActiveIndex + 1] : null; }
        }

        public int PoolCount
        {
            get { return pool.Count; }
        }

        public int VisibleCount
        {
            get { return active.Count; }
        }

        public int CurrentStep
        {
            get { return currentActiveIndex; }
        }

        public void Initialize(Transform platformRoot)
        {
            root = platformRoot;
            pool.Clear();
            active.Clear();
            currentActiveIndex = 0;
            nextIndex = 0;
            generationFinished = false;
            accumulatedShrink = 0f;

            PlatformData start = CreateStartPlatform();
            active.Add(start);

            GenerateBatch();
            PullFromPool(); // 先准备好“下一个”平台的数据
            RefreshVisibleWindow();
            EnsureSupplement();
        }

        /// <summary>成功落到下一台后调用：推进当前台、准备下一台数据、刷新三台窗口并按阈值补充池子。</summary>
        public PlatformData Advance()
        {
            if (currentActiveIndex + 1 < active.Count)
            {
                currentActiveIndex++;
            }

            PullFromPool();
            EnsureSupplement();
            RefreshVisibleWindow();
            return Current;
        }

        /// <summary>
        /// 让“上一个 / 当前 / 下一个”保持可见（开局没有上一个时显示当前和下一个），
        /// 窗口外更早的台子等离开屏幕后再由 CullOffscreen 销毁。
        /// </summary>
        void RefreshVisibleWindow()
        {
            int from = Mathf.Max(0, currentActiveIndex - VisibleNeighborCount);
            int to = Mathf.Min(active.Count - 1, currentActiveIndex + VisibleNeighborCount);

            for (int i = from; i <= to; i++)
            {
                PlatformData data = active[i];
                if (data != null && data.View == null)
                {
                    data.Reveal(root, config);
                }
            }

            // 这里只负责把窗口内的台子显示出来，不再立即销毁窗口外的台子。
            // 窗口外的台子交给 CullOffscreen 在它真正离开屏幕之后再销毁，避免在玩家看得见的地方凭空消失。
        }

        /// <summary>
        /// 销毁已经离开屏幕、且在“上一个 / 当前 / 下一个”窗口之外的台子。
        /// 由 GameManager 在相机更新后每帧调用，保证台子不会在画面里被突兀删除。
        /// </summary>
        public void CullOffscreen(Camera camera)
        {
            if (camera == null)
            {
                return;
            }

            int keepFrom = Mathf.Max(0, currentActiveIndex - VisibleNeighborCount);
            for (int i = 0; i < keepFrom && i < active.Count; i++)
            {
                PlatformData data = active[i];
                if (data == null || data.View == null)
                {
                    continue;
                }

                if (IsOffscreen(camera, data))
                {
                    Object.Destroy(data.View);
                    data.View = null;
                }
            }
        }

        static bool IsOffscreen(Camera camera, PlatformData data)
        {
            Vector3 viewport = camera.WorldToViewportPoint(IsoWorld.ToWorld(data.Center));
            if (viewport.z <= 0f)
            {
                return true;
            }

            // 按台子尺寸换算成视口边距，再留一点额外余量，确保整块台子完全离开屏幕才销毁。
            float ortho = Mathf.Max(0.01f, camera.orthographicSize);
            float aspect = Mathf.Max(0.01f, camera.aspect);
            float padY = data.HalfSizeWorld / ortho;
            float padX = data.HalfSizeWorld / (ortho * aspect);
            const float basePad = 0.12f;

            return viewport.x < -(basePad + padX) || viewport.x > 1f + basePad + padX
                || viewport.y < -(basePad + padY) || viewport.y > 1f + basePad + padY;
        }

        /// <summary>从池头取出一个平台数据加入可视序列；是否真正显示由 RefreshVisibleWindow 决定。</summary>
        void PullFromPool()
        {
            if (pool.Count == 0)
            {
                GenerateBatch();
            }

            if (pool.Count == 0)
            {
                return;
            }

            PlatformData data = pool[0];
            pool.RemoveAt(0);
            active.Add(data);
        }

        void EnsureSupplement()
        {
            if (pool.Count <= config.poolSupplementThreshold)
            {
                GenerateBatch();
            }
        }

        void GenerateBatch()
        {
            if (generationFinished)
            {
                return;
            }

            int count = Mathf.Max(1, config.batchGenCount);
            for (int i = 0; i < count; i++)
            {
                // BarrierConfig 里没有对应步数的分段时不再生成平台，玩家走完最后一块有效平台后通关。
                BarrierConfig barrier = ConfigLoader.FindBarrier(barriers, nextIndex);
                if (barrier == null)
                {
                    generationFinished = true;
                    break;
                }

                PlatformData previous = LastGenerated();
                PlatformData data = CreatePlatform(previous, nextIndex, barrier);
                nextIndex++;
                pool.Add(data);
            }
        }

        PlatformData LastGenerated()
        {
            if (pool.Count > 0)
            {
                return pool[pool.Count - 1];
            }

            return active[active.Count - 1];
        }

        PlatformData CreateStartPlatform()
        {
            // 开始台固定用方块，因此从配置里优先挑一个正方形台子的资源，保证贴图和落点判定一致。
            PlatformConfig pc = PickPlatformConfig(PlatformType.Square);
            PlatformType type = PlatformType.Square;
            float baseOuter = pc != null ? pc.Radius_Big : config.defaultPlatformOuterRadius;
            float baseInner = pc != null ? pc.Radius_Small : config.defaultPlatformInnerRadius;
            float startScale = config.startPlatformScale > 0.1f ? config.startPlatformScale : 1.1f;
            float outerRadius = baseOuter * startScale;
            float innerRadius = ConfigLoader.ComputeInnerRadius(baseInner, baseOuter, outerRadius);
            return new PlatformData
            {
                Index = 0,
                Step = 0,
                Center = Vector2.zero,
                OuterRadiusPx = outerRadius,
                InnerRadiusPx = innerRadius,
                Type = type,
                PhotoPath = ConfigLoader.PickPhotoPath(pc, "pf_2"),
                IsGold = false,
            };
        }

        PlatformData CreatePlatform(PlatformData previous, int step, BarrierConfig barrier)
        {
            PlatformConfig pc = PickPlatformConfig();
            PlatformType type = ToPlatformType(pc != null ? pc.Typ : 1);

            // 先按当前步数所在分段的缩小概率判断本次是否缩小；若缩小，再从该分段的缩小比例范围内随机一个值累加。
            float shrinkAmount;
            if (ConfigLoader.TryRollShrink(barrier, out shrinkAmount))
            {
                accumulatedShrink = Mathf.Min(0.9f, accumulatedShrink + shrinkAmount);
            }

            bool gold = Random.value < ConfigLoader.GetGoldProbability(barrier);
            float outerRadius;
            float innerRadius;
            string photoPath;
            if (gold)
            {
                // 金色平台固定尺寸，不受分段缩小比例影响；外直径由 goldPlatformFixedSize 决定。
                type = PlatformType.Circle;
                photoPath = config.goldPlatformPath;
                outerRadius = config.goldPlatformFixedSize * 0.5f;
                float innerCfg = pc != null ? pc.Radius_Small : config.defaultPlatformInnerRadius;
                float outerCfg = pc != null ? pc.Radius_Big : config.defaultPlatformOuterRadius;
                innerRadius = ConfigLoader.ComputeInnerRadius(innerCfg, outerCfg, outerRadius);
            }
            else
            {
                // 普通台子从该配置的 PhotoPath 数组中随机获取贴图资源路径。
                photoPath = ConfigLoader.PickPhotoPath(pc, "pf_1");
                float baseOuter = pc != null ? pc.Radius_Big : config.defaultPlatformOuterRadius;
                float baseInner = pc != null ? pc.Radius_Small : config.defaultPlatformInnerRadius;
                outerRadius = ConfigLoader.ComputeShrunkOuterRadius(config, baseOuter, accumulatedShrink);
                innerRadius = ConfigLoader.ComputeInnerRadius(baseInner, baseOuter, outerRadius);
            }

            Vector2 center = GeneratePosition(previous, outerRadius, type);
            return new PlatformData
            {
                Index = step,
                Step = step,
                Center = center,
                OuterRadiusPx = outerRadius,
                InnerRadiusPx = innerRadius,
                Type = type,
                PhotoPath = photoPath,
                IsGold = gold,
            };
        }

        Vector2 GeneratePosition(PlatformData previous, float newOuterRadiusPx, PlatformType newType)
        {
            Vector2 previousCenter = previous.Center;

            // 两个台子边缘之间的最小间隙由 platformMinDistance（世界单位）控制。
            // 换成中心距离 = 两台外半径之和 + 最小边缘间隙，保证台子不重叠且边缘至少间隔该值。
            float radiusPrevious = previous.OuterRadiusWorld;
            float radiusNew = newOuterRadiusPx / ConfigLoader.PixelsPerUnit;
            float minCenterDistance = radiusPrevious + radiusNew + config.platformMinDistance;

            float minWorld = config.jumpDistanceMin / ConfigLoader.PixelsPerUnit;
            float maxWorld = config.jumpDistanceMax / ConfigLoader.PixelsPerUnit;
            if (maxWorld < minWorld)
            {
                maxWorld = minWorld;
            }

            float rightWeight = ConfigLoader.GetDirectionRightWeight(config);
            float horizontal = config.horizontalOffsetRange / ConfigLoader.PixelsPerUnit;
            float vertical = config.verticalOffsetRange / ConfigLoader.PixelsPerUnit;

            Vector2 candidate = previousCenter;
            Vector2 fallback = previousCenter;

            // 先按配置方向/距离随机；若与最近台子重叠则重试。
            for (int attempt = 0; attempt < 18; attempt++)
            {
                bool goRight = Random.value < rightWeight;
                // 距离在 [最小, 最大] 之间随机，但不小于上面算出的不重叠 / 最小距离。
                float distance = Mathf.Max(Random.Range(minWorld, maxWorld), minCenterDistance);
                Vector2 offset;

                if (goRight)
                {
                    float dy = Random.Range(-vertical, vertical);
                    float dx = Mathf.Sqrt(Mathf.Max(0f, distance * distance - dy * dy));
                    offset = new Vector2(dx, dy);
                }
                else
                {
                    float dx = Random.Range(-horizontal, horizontal);
                    float dy = Mathf.Sqrt(Mathf.Max(0f, distance * distance - dx * dx));
                    offset = new Vector2(dx, dy);
                }

                candidate = previousCenter + offset;
                fallback = candidate;

                if (!Overlaps(candidate, newOuterRadiusPx))
                {
                    return candidate;
                }
            }

            return fallback;
        }

        bool Overlaps(Vector2 center, float outerRadiusPx)
        {
            int checkCount = Mathf.Min(2, active.Count + pool.Count);
            for (int i = 0; i < checkCount; i++)
            {
                PlatformData other = i < pool.Count
                    ? pool[pool.Count - 1 - i]
                    : active[active.Count - 1 - (i - pool.Count)];

                if (other == null)
                {
                    continue;
                }

                float minDistance = (outerRadiusPx + other.OuterRadiusPx) * 0.85f / ConfigLoader.PixelsPerUnit;
                if (Vector2.Distance(center, other.Center) < minDistance)
                {
                    return true;
                }
            }

            return false;
        }

        PlatformConfig PickPlatformConfig()
        {
            if (platformConfigs == null || platformConfigs.Count == 0)
            {
                return null;
            }

            float total = 0f;
            for (int i = 0; i < platformConfigs.Count; i++)
            {
                total += Mathf.Max(0f, platformConfigs[i].Weight);
            }

            if (total <= 0f)
            {
                return platformConfigs[Random.Range(0, platformConfigs.Count)];
            }

            float roll = Random.value * total;
            for (int i = 0; i < platformConfigs.Count; i++)
            {
                roll -= Mathf.Max(0f, platformConfigs[i].Weight);
                if (roll <= 0f)
                {
                    return platformConfigs[i];
                }
            }

            return platformConfigs[platformConfigs.Count - 1];
        }

        /// <summary>按形状从配置里抽取台子，用于开始台等需要固定形状的场景。</summary>
        PlatformConfig PickPlatformConfig(PlatformType type)
        {
            if (platformConfigs == null || platformConfigs.Count == 0)
            {
                return null;
            }

            float total = 0f;
            for (int i = 0; i < platformConfigs.Count; i++)
            {
                PlatformConfig pc = platformConfigs[i];
                if (pc != null && ToPlatformType(pc.Typ) == type)
                {
                    total += Mathf.Max(0f, pc.Weight);
                }
            }

            if (total <= 0f)
            {
                for (int i = 0; i < platformConfigs.Count; i++)
                {
                    PlatformConfig pc = platformConfigs[i];
                    if (pc != null && ToPlatformType(pc.Typ) == type)
                    {
                        return pc;
                    }
                }

                return null;
            }

            float roll = Random.value * total;
            for (int i = 0; i < platformConfigs.Count; i++)
            {
                PlatformConfig pc = platformConfigs[i];
                if (pc == null || ToPlatformType(pc.Typ) != type)
                {
                    continue;
                }

                roll -= Mathf.Max(0f, pc.Weight);
                if (roll <= 0f)
                {
                    return pc;
                }
            }

            return null;
        }

        static PlatformType ToPlatformType(int value)
        {
            switch (value)
            {
                case 2:
                    return PlatformType.Square;
                case 3:
                    return PlatformType.Triangle;
                default:
                    return PlatformType.Circle;
            }
        }
    }
}
