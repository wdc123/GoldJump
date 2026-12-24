using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 后台预生成平台池。池中只保存数据；平台转为“可视”时才创建 GameObject。
    /// </summary>
    public class PlatformGenerator
    {
        readonly ConstConfig config;
        readonly List<BarrierConfig> barriers;
        readonly List<PlatformConfig> platformConfigs;

        readonly List<PlatformData> pool = new List<PlatformData>();
        readonly List<PlatformData> active = new List<PlatformData>();

        // 画面只展示“上一个 / 当前 / 下一个”三块台子。
        const int VisibleNeighborCount = 1;

        Transform root;
        int currentActiveIndex;
        int nextIndex;
        int levelIndex;
        BarrierConfig currentLevel;
        // 本关台子（nextIndex 达到 pfTotalNum）全部生成完后置为 true，之后不再生成新平台（本关结束）。
        bool generationFinished;

        public PlatformGenerator(ConstConfig config, List<BarrierConfig> barriers, List<PlatformConfig> platformConfigs)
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

        /// <summary>本关的关首河岸台（起点）。</summary>
        public PlatformData LevelStart
        {
            get { return active.Count > 0 ? active[0] : null; }
        }

        /// <summary>本关的关尾河岸台（终点）。</summary>
        public PlatformData LevelEnd
        {
            get
            {
                for (int i = pool.Count - 1; i >= 0; i--)
                {
                    if (pool[i] != null && pool[i].IsLevelEnd)
                    {
                        return pool[i];
                    }
                }

                for (int i = active.Count - 1; i >= 0; i--)
                {
                    if (active[i] != null && active[i].IsLevelEnd)
                    {
                        return active[i];
                    }
                }

                return active.Count > 0 ? active[active.Count - 1] : null;
            }
        }

        /// <summary>本关台子总数（BarrierConfig.pfTotalNum，含关首关尾河岸台）。</summary>
        public int LevelTotalSteps
        {
            get { return currentLevel != null ? Mathf.Max(2, currentLevel.pfTotalNum) : 0; }
        }

        /// <summary>本关已生成的全部台子数据（active + pool），供地形铺设计算范围。</summary>
        public List<PlatformData> AllPlatforms
        {
            get
            {
                var all = new List<PlatformData>(active.Count + pool.Count);
                all.AddRange(active);
                all.AddRange(pool);
                return all;
            }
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

        /// <summary>关卡总数。</summary>
        public int TotalLevelCount
        {
            get { return barriers != null ? barriers.Count : 0; }
        }

        /// <summary>当前这一局的关卡 Id。</summary>
        public int CurrentLevelId
        {
            get
            {
                if (currentLevel != null)
                {
                    return currentLevel.Id;
                }

                return barriers != null && barriers.Count > 0 ? barriers[0].Id : 1;
            }
        }

        /// <summary>
        /// 初始化指定关卡：创建关首河岸台（小羊起点），并生成该关后续台子（关尾河岸台是本关最后一块）。
        /// startLevelIndex 为 0 起始的关卡下标（对应 BarrierConfig 数据行顺序）。
        /// </summary>
        public void Initialize(Transform platformRoot, int startLevelIndex)
        {
            root = platformRoot;
            pool.Clear();
            active.Clear();
            currentActiveIndex = 0;
            nextIndex = 0;
            generationFinished = false;
            if (barriers == null || barriers.Count == 0)
            {
                levelIndex = 0;
                currentLevel = null;
                return;
            }

            levelIndex = Mathf.Clamp(startLevelIndex, 0, barriers.Count - 1);
            currentLevel = barriers[levelIndex];

            // 起始台就是本关的关首河岸台，后续生成的台子从本关序号 1 开始。
            PlatformData start = CreateStartPlatform(currentLevel);
            active.Add(start);
            nextIndex = 1;

            // 关卡开始时就把本关所有台子数据都生成好（最多 894 块），并提前创建终点河岸台的显示，
            // 这样终点陆地从本关一开始就已经在远处加载完成，相机靠近时自然进入画面，不会突然闪现。
            while (!generationFinished)
            {
                int before = pool.Count;
                GenerateBatch();
                if (pool.Count == before && nextIndex >= Mathf.Max(2, currentLevel.pfTotalNum))
                {
                    generationFinished = true;
                }
            }

            PullFromPool(); // 先准备好“下一个”平台的数据
            RefreshVisibleWindow();
            EnsureSupplement();
        }

        /// <summary>
        /// 成功落到下一台后调用：推进当前台、准备下一台数据、刷新三台窗口并按阈值补充池子。
        /// energyFull 为 true 时，如果下一个出现的台子不是河岸台（终点），把它变成金色台子（能量条充能奖励）。
        /// </summary>
        public PlatformData Advance(bool energyFull)
        {
            if (currentActiveIndex + 1 < active.Count)
            {
                currentActiveIndex++;
            }

            PullFromPool();
            EnsureSupplement();
            if (energyFull && currentActiveIndex + 1 < active.Count)
            {
                PlatformData next = active[currentActiveIndex + 1];
                if (next != null && next.View == null && !next.IsBank && !next.IsGold)
                {
                    ConvertToGold(next);
                }
            }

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
            // 河岸台周围还有一圈岸边、芦苇和荷叶，剔除时留出更大的余量，避免岸景在屏幕边缘被提前销毁。
            float padWorld = data.HalfSizeWorld * (data.IsBank ? 2.2f : 1f);
            float padY = padWorld / ortho;
            float padX = padWorld / (ortho * aspect);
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

            if (currentLevel == null)
            {
                generationFinished = true;
                return;
            }

            int count = config.batchGenCount;
            int total = Mathf.Max(2, currentLevel.pfTotalNum);
            for (int i = 0; i < count; i++)
            {
                // 本关 pfTotalNum 块台子（关首河岸台已建好，序号 1 ~ pfTotalNum-1）全部生成完后不再生成。
                if (nextIndex >= total)
                {
                    generationFinished = true;
                    break;
                }

                int indexInLevel = nextIndex;
                PlatformData previous = LastGenerated();
                PlatformData data = CreatePlatform(previous, nextIndex, currentLevel, indexInLevel);
                nextIndex++;
                if (data.IsBank && data.View == null && root != null)
                {
                    // 终点河岸台体积很大（整片前方陆地），如果等成为“下一块台子”时再弹出，会像突然冒出来一样。
                    // 生成时就提前显示在远处，相机靠近时对岸会自然进入画面；弹出动画在远处播完。
                    data.Reveal(root, config);
                }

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

        PlatformData CreateStartPlatform(BarrierConfig level)
        {
            // 开始台固定用方块，因此从配置里优先挑一个正方形台子的资源，保证贴图和落点判定一致。
            // 它同时是本关的关首河岸台（河岸效果，陆地铺在台子后方）。
            PlatformConfig pc = PickPlatformConfig(PlatformType.Square);
            PlatformType type = PlatformType.Square;
            float startScale = config.startPlatformScale;
            PlatformData start = BuildData(0, Vector2.zero, type, pc.Length * startScale, pc.Radius * startScale, pc.Angle,
                pc.PhotoPath.Trim());
            start.IsStart = true;
            start.IsBank = true;
            start.LevelId = level != null ? level.Id : 1;
            start.IndexInLevel = 0;
            start.IsLevelEnd = level != null && level.pfTotalNum <= 1;
            return start;
        }

        PlatformData BuildData(int step, Vector2 center, PlatformType type, float lengthPx, float centerRadiusPx,
            float angle, string photoPath)
        {
            // 台子的中心点（判定圆、小青草、小羊站立点）移到视觉中心：草丛在画面上正好位于台面中间（GrassTuft.RootOffset）；
            // 判定圆不能超出移动后的位置到台面边缘的距离。
            Vector2 centerOffset = ConfigLoader.VisualCenterOffset(config, centerRadiusPx);
            float maxRadius = PlatformShape.DistanceToEdge(type, lengthPx, angle, centerOffset);
            return new PlatformData
            {
                Index = step,
                Step = step,
                Center = center,
                CenterOffsetPx = centerOffset,
                LengthPx = lengthPx,
                Angle = angle,
                OuterRadiusPx = PlatformShape.CircumRadius(type, lengthPx),
                InnerRadiusPx = Mathf.Clamp(centerRadiusPx, 0f, maxRadius),
                Type = type,
                PhotoPath = photoPath,
                // 所有台子生成时一律是普通台子；只有能量条充满后 Advance -> ConvertToGold 才会把下一个台子变成金色。
                IsGold = false,
            };
        }

        PlatformData CreatePlatform(PlatformData previous, int step, BarrierConfig barrier, int indexInLevel)
        {
            int total = Mathf.Max(2, barrier.pfTotalNum);
            bool levelEnd = indexInLevel >= total - 1;
            bool levelStart = indexInLevel <= 0;
            if (levelStart || levelEnd)
            {
                return CreateBankPlatform(previous, step, barrier, indexInLevel, levelEnd);
            }

            PlatformConfig pc = PickPlatformConfig();
            PlatformType type = ToPlatformType(pc.Typ);

            // 按本关配置判定本次是否缩小：缩小比例直接取配置范围 [scaleReduceMin, scaleReduceMax] 内的值，
            // 不跨平台累加（每块台子都相对基础尺寸按本次比例缩小）。
            float shrinkAmount;
            if (!ConfigLoader.TryRollShrink(barrier, out shrinkAmount))
            {
                shrinkAmount = 0f;
            }

            // 普通台子生成时一律不是金色；金色台子只在能量条充满后由 Advance -> ConvertToGold 产生。
            float baseLength = pc.Length;
            float baseRadius = pc.Radius;
            float baseOuter = PlatformShape.CircumRadius(type, baseLength);

            // 直接按本次关卡的缩小比例缩小外接半径（不累加，并保证不小于 normalPlatformMinSize），
            // 边长/半径与中心圆同比例缩放。
            string photoPath = pc.PhotoPath.Trim();
            float outer = ConfigLoader.ComputeShrunkOuterRadius(config, baseOuter, shrinkAmount);
            float scale = outer / baseOuter;
            float length = baseLength * scale;
            float centerRadius = baseRadius * scale;
            float angle = pc.Angle;

            float outerRadius = PlatformShape.CircumRadius(type, length);
            // 普通台子只会生成在河流里：屏幕竖直位置必须在干草岸线（关首台中心线，屏幕 Y = 0）之上，
            // 且与台面投影完整留在河里（底部不压到干草陆地）。青草岸线取关尾台中心线，位于本关最后生成，
            // 且每一步都强制屏幕 Y 递增，因此所有普通台子也都在青草岸线之下。
            float topFaceHalfHeight = PlatformShape.ScreenWidth(type, length / ConfigLoader.PixelsPerUnit, angle)
                * PlatformShape.TopFaceHeightRatio * 0.5f;
            // SceneLand.HayBankHeight 是干草岸线处泥土剖面带的高度（可见河面从它的顶边开始）。
            float minScreenY = SceneLand.HayBankHeight + topFaceHalfHeight + 0.08f;
            Vector2 center = GeneratePosition(previous, outerRadius, type, minScreenY);
            PlatformData data = BuildData(step, center, type, length, centerRadius, angle, photoPath);
            data.LevelId = barrier.Id;
            data.IndexInLevel = indexInLevel;
            data.IsLevelEnd = levelEnd;
            return data;
        }

        /// <summary>
        /// 把已经生成好位置、但还没显示的普通台子原地变成金色台子（能量条充满奖励）。
        /// 中心位置不变，只替换形状 / 尺寸 / 贴图和中心判定圆，保证后续台子相对位置不受影响。
        /// </summary>
        void ConvertToGold(PlatformData data)
        {
            if (data == null || data.IsGold || data.IsBank)
            {
                return;
            }

            // 中心判定圆比例沿用抽到的台子配置（Radius / 外接半径），按金台固定外接圆直径换算。
            float innerRatio = data.OuterRadiusPx > 0.0001f ? data.InnerRadiusPx / data.OuterRadiusPx : 0.5f;
            PlatformType goldType = ToPlatformType(config.goldPlatformTyp);
            float goldOuter = config.goldPlatformFixedSize * 0.5f;
            float length = PlatformShape.LengthFromCircumRadius(goldType, goldOuter);
            float centerRadius = goldOuter * innerRatio;
            float angle = config.goldPlatformAngle;
            Vector2 centerOffset = ConfigLoader.VisualCenterOffset(config, centerRadius);
            float maxRadius = PlatformShape.DistanceToEdge(goldType, length, angle, centerOffset);

            data.Type = goldType;
            data.LengthPx = length;
            data.Angle = angle;
            data.OuterRadiusPx = goldOuter;
            data.InnerRadiusPx = Mathf.Clamp(centerRadius, 0f, maxRadius);
            data.CenterOffsetPx = centerOffset;
            data.PhotoPath = config.goldPlatformPath.Trim();
            data.IsGold = true;
            data.GoldRewardConsumed = false;
        }

        /// <summary>
        /// 河岸台（每关第一块 / 最后一块台子）：固定正方形（菱形摆放）、按 startPlatformScale 放大、不缩小、不变金色。
        /// </summary>
        PlatformData CreateBankPlatform(PlatformData previous, int step, BarrierConfig barrier, int indexInLevel, bool levelEnd)
        {
            PlatformConfig pc = PickPlatformConfig(PlatformType.Square);
            PlatformType type = PlatformType.Square;
            float scale = config.startPlatformScale;
            float length = pc.Length * scale;
            float centerRadius = pc.Radius * scale;
            float outerRadius = PlatformShape.CircumRadius(type, length);
            // 关尾河岸台中心线就是青草岸线；只要求屏幕 Y 严格高于上一块台子，保证它是整关最高点。
            Vector2 center = GeneratePosition(previous, outerRadius, type, IsoWorld.ScreenUp(previous.Center) + 0.05f);
            PlatformData data = BuildData(step, center, type, length, centerRadius, pc.Angle, pc.PhotoPath.Trim());
            data.IsBank = true;
            data.LevelId = barrier.Id;
            data.IndexInLevel = indexInLevel;
            data.IsLevelEnd = levelEnd;
            return data;
        }

        Vector2 GeneratePosition(PlatformData previous, float newOuterRadiusPx, PlatformType newType, float minScreenY)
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
                // 屏幕投影必须高于 minScreenY（在河流范围内、且逐块向上），否则换一个随机位置重试。
                if (IsoWorld.ScreenUp(candidate) < minScreenY)
                {
                    continue;
                }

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
        /// 抽取台子配置：先按 ConstConfig 的三种形状概率（circle/square/trianglePlatformProbability）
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
