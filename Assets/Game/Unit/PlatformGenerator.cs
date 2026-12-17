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
            float startScale = config.startPlatformScale > 0.1f ? config.startPlatformScale : 1.1f;
            float baseLength = pc != null ? pc.Length : PlatformShape.LengthFromCircumRadius(type, config.defaultPlatformOuterRadius);
            float baseRadius = pc != null ? pc.Radius : config.defaultPlatformInnerRadius;
            float angle = pc != null ? pc.Angle : 45f;
            return BuildData(0, Vector2.zero, type, baseLength * startScale, baseRadius * startScale, angle,
                ConfigLoader.PickPhotoPath(pc, "pf_2_1"), false);
        }

        static PlatformData BuildData(int step, Vector2 center, PlatformType type, float lengthPx, float centerRadiusPx,
            float angle, string photoPath, bool gold)
        {
            float inscribed = ConfigLoader.InscribedRadius(type, lengthPx);
            return new PlatformData
            {
                Index = step,
                Step = step,
                Center = center,
                LengthPx = lengthPx,
                Angle = angle,
                OuterRadiusPx = PlatformShape.CircumRadius(type, lengthPx),
                InnerRadiusPx = Mathf.Clamp(centerRadiusPx, 0f, inscribed),
                Type = type,
                PhotoPath = photoPath,
                IsGold = gold,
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
            float baseLength = pc != null ? pc.Length : PlatformShape.LengthFromCircumRadius(type, config.defaultPlatformOuterRadius);
            float baseRadius = pc != null ? pc.Radius : config.defaultPlatformInnerRadius;
            float baseOuter = PlatformShape.CircumRadius(type, baseLength);
            float length;
            float centerRadius;
            float angle = pc != null ? pc.Angle : 0f;
            string photoPath;
            if (gold)
            {
                // 金色平台固定尺寸（外接圆直径 goldPlatformFixedSize），不受分段缩小比例影响；
                // 形状 / 角度由 goldPlatformTyp / goldPlatformAngle 配置；中心圆按所抽配置的 中心半径/外接半径 比例换算。
                photoPath = config.goldPlatformPath;
                float goldOuter = config.goldPlatformFixedSize * 0.5f;
                centerRadius = baseOuter > 0f ? baseRadius * goldOuter / baseOuter : config.defaultPlatformInnerRadius;
                type = ToPlatformType(config.goldPlatformTyp);
                length = PlatformShape.LengthFromCircumRadius(type, goldOuter);
                angle = config.goldPlatformAngle;
            }
            else
            {
                // 按累计缩小比例缩小外接半径（并保证不小于 normalPlatformMinSize），边长/半径与中心圆同比例缩放。
                photoPath = ConfigLoader.PickPhotoPath(pc, "pf_1_1");
                float outer = ConfigLoader.ComputeShrunkOuterRadius(config, baseOuter, accumulatedShrink);
                float scale = baseOuter > 0f ? outer / baseOuter : 1f;
                length = baseLength * scale;
                centerRadius = baseRadius * scale;
            }

            float outerRadius = PlatformShape.CircumRadius(type, length);
            Vector2 center = GeneratePosition(previous, outerRadius, type);
            return BuildData(step, center, type, length, centerRadius, angle, photoPath, gold);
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

            // 中心距离在 [max(jumpDistanceMin, 不重叠最小距离), jumpDistanceMax] 内均匀随机。
            // 先抬高下限再随机，避免“随机值总小于不重叠距离而被截成固定值”，保证台子间距真正随机。
            float lo = Mathf.Max(minWorld, minCenterDistance);
            float hi = Mathf.Max(lo, maxWorld);
            if (hi - lo < 0.01f)
            {
                Debug.LogWarning("[Platform] jumpDistanceMax 不大于台子不重叠所需的最小中心距离，台子间距无法随机，请调大 jumpDistanceMax 或调小 platformMinDistance。");
            }

            // 先按配置方向/距离随机；若与最近台子重叠则重试。
            for (int attempt = 0; attempt < 18; attempt++)
            {
                bool goRight = Random.value < rightWeight;
                float distance = Random.Range(lo, hi);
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

        /// <summary>
        /// 抽取台子配置：先按 GlobalConfig 的三种形状概率（circle/square/trianglePlatformProbability）
        /// 选出形状，再在该形状对应的全部 PlatformConfig 里按 Weight 权重抽取。
        /// 没有可用配置（Weight &gt; 0）的形状不参与概率计算，剩余形状的概率按总和归一化；
        /// 概率全为 0 时在可用形状中等概率；所有配置权重都为 0 时退化为在所有配置里等概率抽取。
        /// </summary>
        PlatformConfig PickPlatformConfig()
        {
            if (platformConfigs == null || platformConfigs.Count == 0)
            {
                return null;
            }

            var types = new List<PlatformType>(3);
            for (int i = 0; i < platformConfigs.Count; i++)
            {
                PlatformConfig pc = platformConfigs[i];
                if (pc == null || pc.Weight <= 0f)
                {
                    continue;
                }

                PlatformType type = ToPlatformType(pc.Typ);
                if (!types.Contains(type))
                {
                    types.Add(type);
                }
            }

            if (types.Count == 0)
            {
                // 全部权重为 0：退化为在所有配置里等概率抽取。
                return platformConfigs[Random.Range(0, platformConfigs.Count)];
            }

            float totalProbability = 0f;
            for (int i = 0; i < types.Count; i++)
            {
                totalProbability += ConfigLoader.GetPlatformTypeProbability(config, types[i]);
            }

            if (totalProbability <= 0f)
            {
                // 三种形状概率都为 0：在可用形状中等概率抽取。
                return PickPlatformConfig(types[Random.Range(0, types.Count)]);
            }

            float roll = Random.value * totalProbability;
            PlatformType lastAvailable = types[types.Count - 1];
            for (int i = 0; i < types.Count; i++)
            {
                PlatformType type = types[i];
                float probability = ConfigLoader.GetPlatformTypeProbability(config, type);
                if (probability <= 0f)
                {
                    continue;
                }

                roll -= probability;
                if (roll < 0f)
                {
                    return PickPlatformConfig(type);
                }

                lastAvailable = type;
            }

            // 浮点误差兜底：返回最后一个概率 > 0 的可用形状。
            return PickPlatformConfig(lastAvailable);
        }

        /// <summary>在指定形状的配置里按 Weight 权重抽取；权重 &lt;= 0 的配置不会被抽到（除非该形状全部为 0）。</summary>
        PlatformConfig PickPlatformConfig(PlatformType type)
        {
            if (platformConfigs == null || platformConfigs.Count == 0)
            {
                return null;
            }

            float total = 0f;
            PlatformConfig firstOfType = null;
            for (int i = 0; i < platformConfigs.Count; i++)
            {
                PlatformConfig pc = platformConfigs[i];
                if (pc == null || ToPlatformType(pc.Typ) != type)
                {
                    continue;
                }

                if (firstOfType == null)
                {
                    firstOfType = pc;
                }

                if (pc.Weight > 0f)
                {
                    total += pc.Weight;
                }
            }

            if (total <= 0f)
            {
                return firstOfType;
            }

            float roll = Random.value * total;
            PlatformConfig lastPositive = null;
            for (int i = 0; i < platformConfigs.Count; i++)
            {
                PlatformConfig pc = platformConfigs[i];
                if (pc == null || pc.Weight <= 0f || ToPlatformType(pc.Typ) != type)
                {
                    continue;
                }

                lastPositive = pc;
                roll -= pc.Weight;
                if (roll < 0f)
                {
                    return pc;
                }
            }

            // 浮点误差兜底：返回最后一条权重 > 0 的配置。
            return lastPositive;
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
