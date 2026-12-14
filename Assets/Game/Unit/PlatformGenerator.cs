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
        /// 只让“上一个 / 当前 / 下一个”保持可见（开局没有上一个时显示当前和下一个）。
        /// 其余台子只保留数据，销毁 GameObject，避免画面堆叠和无限局对象累积。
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

            for (int i = 0; i < active.Count; i++)
            {
                if (i >= from && i <= to)
                {
                    continue;
                }

                PlatformData data = active[i];
                if (data != null && data.View != null)
                {
                    Object.Destroy(data.View);
                    data.View = null;
                }
            }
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
            int count = Mathf.Max(1, config.batchGenCount);
            for (int i = 0; i < count; i++)
            {
                PlatformData previous = LastGenerated();
                PlatformData data = CreatePlatform(previous, nextIndex);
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
            float size = (pc != null ? pc.BaseSize : 140f) * 1.1f;
            return new PlatformData
            {
                Index = 0,
                Step = 0,
                Center = Vector2.zero,
                SizePx = size,
                Type = type,
                PhotoPath = pc != null ? pc.PhotoPath : "pf_2",
                IsGold = false,
            };
        }

        PlatformData CreatePlatform(PlatformData previous, int step)
        {
            BarrierConfig barrier = ConfigLoader.FindBarrier(barriers, step);
            PlatformConfig pc = PickPlatformConfig();
            PlatformType type = ToPlatformType(pc != null ? pc.Typ : 1);

            bool gold = Random.value < ConfigLoader.GetGoldProbability(config, barrier);
            float size;
            string photoPath;
            if (gold)
            {
                type = PlatformType.Circle;
                photoPath = config.goldPlatformPath;
                size = config.goldPlatformFixedSize;
            }
            else
            {
                photoPath = pc != null ? pc.PhotoPath : "pf_1";
                float baseSize = pc != null ? pc.BaseSize : 140f;
                size = ConfigLoader.ComputePlatformSize(config, barriers, barrier, baseSize, step);
            }

            Vector2 center = GeneratePosition(previous, size);
            return new PlatformData
            {
                Index = step,
                Step = step,
                Center = center,
                SizePx = size,
                Type = type,
                PhotoPath = photoPath,
                IsGold = gold,
            };
        }

        Vector2 GeneratePosition(PlatformData previous, float newSizePx)
        {
            Vector2 previousCenter = previous.Center;
            float rightWeight = ConfigLoader.GetDirectionRightWeight(config);
            Vector2 candidate = previousCenter;
            Vector2 fallback = previousCenter;

            // 先按配置方向/距离随机；若与最近台子重叠则重试。
            for (int attempt = 0; attempt < 18; attempt++)
            {
                bool goRight = Random.value < rightWeight;
                float distancePx = Random.Range(config.jumpDistanceMin, config.jumpDistanceMax);
                Vector2 offset;

                if (goRight)
                {
                    float dy = Random.Range(-config.verticalOffsetRange, config.verticalOffsetRange);
                    float dx = Mathf.Sqrt(Mathf.Max(1f, distancePx * distancePx - dy * dy));
                    offset = new Vector2(dx, dy);
                }
                else
                {
                    float dx = Random.Range(-config.horizontalOffsetRange, config.horizontalOffsetRange);
                    float dy = Mathf.Sqrt(Mathf.Max(1f, distancePx * distancePx - dx * dx));
                    offset = new Vector2(dx, dy);
                }

                candidate = previousCenter + offset / ConfigLoader.PixelsPerUnit;
                fallback = candidate;

                if (!Overlaps(candidate, newSizePx))
                {
                    return candidate;
                }
            }

            return fallback;
        }

        bool Overlaps(Vector2 center, float sizePx)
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

                float minDistance = (sizePx + other.SizePx) * 0.5f * 0.85f / ConfigLoader.PixelsPerUnit;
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
