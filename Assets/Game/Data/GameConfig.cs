using System;
using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>台子形状：1 圆形，2 正方形（贴图呈 45° 菱形），3 等边三角形（尖朝下）。</summary>
    public enum PlatformType
    {
        Circle = 1,
        Square = 2,
        Triangle = 3,
    }

    /// <summary>
    /// 全局配置。字段名与 能跳多远.txt / Resources/Config/GlobalConfig.json 一致。
    /// 所有尺寸、距离单位均为“设计像素”，运行时除以 PixelsPerUnit 转成世界单位。
    /// </summary>
    [Serializable]
    public class GlobalConfig
    {
        public string gameVersion = "V1.5.0";

        [Header("平台池")]
        public int batchGenCount = 10;
        public int initShowCount = 2;
        public int poolSupplementThreshold = 2;

        [Header("复活")]
        public int singleGameReviveMax = 2;

        [Header("金色平台")]
        public string goldPlatformPath = "pf_1";
        public float goldPlatformFixedSize = 120f;
        public float normalPlatformMinSize = 60f;

        [Header("计分")]
        public int centerBonusScore = 2;
        public int baseScorePerJump = 1;
        public float comboMultiply = 0.2f;
        public int comboMaxLimit = 5;

        [Header("平台生成")]
        public float directionRightWeight = 0.5f;
        public float directionUpWeight = 0.5f;
        public float jumpDistanceMin = 80f;
        public float jumpDistanceMax = 220f;
        public float horizontalOffsetRange = 40f;
        public float verticalOffsetRange = 40f;
        // 相邻台子边缘之间的最小间隙（世界单位）。中心距离 = 两台外接半径之和 + 该值，保证台子不重叠且边缘至少间隔该值。
        public float platformMinDistance = 1f;

        [Header("分段默认值（未匹配 BarrierConfig 时使用）")]
        public float defaultScaleReduceValue = 0.02f;
        public float defaultGoldProbability = 0.1f;

        [Header("增益")]
        public int stepDoubleCount = 5;
        public float timeDoubleSec = 8f;
        public bool sureNextJumpEnable = true;

        [Header("操作/物理（扩展参数）")]
        public float maxChargeTime = 1.15f;
        public float minChargeDistance = 20f;
        public float maxChargeDistance = 300f;
        public float jumpDurationMin = 0.42f;
        public float jumpDurationMax = 0.62f;
        public float jumpArcHeight = 1.1f;
        public float fallGravity = 28f;
        public float centerRadiusRatio = 0.34f;

        [Header("镜头（等距 3D）")]
        public float cameraOrthoSize = 3.5f;
        public float cameraFollowLerp = 5f;
        public float cameraLookAhead = 0.9f;
        public float cameraLookUp = 0.2f;
        public float cameraOffsetX = 9f;
        public float cameraOffsetY = 8f;
        public float cameraOffsetZ = -9f;

        [Header("等距场景表现")]
        public float platformBodyHeight = 0.9f;
        public int platformLayerCount = 5;
        public float groundY = -0.9f;
        public float pawnScale = 1.5f;
        public float lightEulerX = 50f;
        public float lightEulerY = 35f;
        public float lightIntensity = 0.9f;
        public float shadowStrength = 0.5f;

        [Header("表现")]
        public float platformPopTime = 0.18f;
        public float toastSeconds = 1.1f;

        [Header("广告（模拟）")]
        public float adSimulateSeconds = 1.6f;
        public bool adSimulateFail = false;

        public static GlobalConfig CreateDefault()
        {
            return new GlobalConfig();
        }
    }

    /// <summary>分段难度。startStep/endStep 为闭区间，按当前步数匹配。</summary>
    [Serializable]
    public class BarrierConfig
    {
        public int Id;
        public int startStep;
        public int endStep;
        public float scaleReduceValue;
        public float goldProbability;
    }

    /// <summary>台子资源池配置。Typ 对应 PlatformType，Weight 为抽中权重。</summary>
    [Serializable]
    public class PlatformConfig
    {
        public int Id;
        public string PhotoPath;
        public int Typ;
        public float BaseSize;
        public float Weight;
    }

    [Serializable]
    internal class BarrierConfigList
    {
        public BarrierConfig[] items;
    }

    [Serializable]
    internal class PlatformConfigList
    {
        public PlatformConfig[] items;
    }

    /// <summary>从 Resources/Config 读取 JSON；文件缺失或损坏时回退到内置默认值。</summary>
    public static class ConfigLoader
    {
        public const float PixelsPerUnit = 100f;

        public static GlobalConfig LoadGlobal()
        {
            var asset = Resources.Load<TextAsset>("Config/GlobalConfig");
            if (asset == null)
            {
                Debug.LogWarning("[Config] 未找到 Resources/Config/GlobalConfig.json，使用内置默认配置。");
                return GlobalConfig.CreateDefault();
            }

            try
            {
                var config = JsonUtility.FromJson<GlobalConfig>(asset.text);
                if (config == null)
                {
                    return GlobalConfig.CreateDefault();
                }

                Validate(config);
                return config;
            }
            catch (Exception e)
            {
                Debug.LogError("[Config] GlobalConfig 解析失败，使用默认配置：" + e.Message);
                return GlobalConfig.CreateDefault();
            }
        }

        public static List<BarrierConfig> LoadBarriers()
        {
            var asset = Resources.Load<TextAsset>("Config/BarrierConfig");
            if (asset != null)
            {
                try
                {
                    var wrapper = JsonUtility.FromJson<BarrierConfigList>(asset.text);
                    if (wrapper != null && wrapper.items != null && wrapper.items.Length > 0)
                    {
                        return new List<BarrierConfig>(wrapper.items);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("[Config] BarrierConfig 解析失败，使用默认分段：" + e.Message);
                }
            }

            return CreateDefaultBarriers();
        }

        public static List<PlatformConfig> LoadPlatforms()
        {
            var asset = Resources.Load<TextAsset>("Config/PlatformConfig");
            if (asset != null)
            {
                try
                {
                    var wrapper = JsonUtility.FromJson<PlatformConfigList>(asset.text);
                    if (wrapper != null && wrapper.items != null && wrapper.items.Length > 0)
                    {
                        return new List<PlatformConfig>(wrapper.items);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("[Config] PlatformConfig 解析失败，使用默认台子池：" + e.Message);
                }
            }

            return CreateDefaultPlatforms();
        }

        public static List<BarrierConfig> CreateDefaultBarriers()
        {
            return new List<BarrierConfig>
            {
                new BarrierConfig { Id = 1, startStep = 0, endStep = 9, scaleReduceValue = 0.01f, goldProbability = 0.08f },
                new BarrierConfig { Id = 2, startStep = 10, endStep = 24, scaleReduceValue = 0.02f, goldProbability = 0.12f },
                new BarrierConfig { Id = 3, startStep = 25, endStep = 999999, scaleReduceValue = 0.03f, goldProbability = 0.18f },
            };
        }

        public static List<PlatformConfig> CreateDefaultPlatforms()
        {
            return new List<PlatformConfig>
            {
                new PlatformConfig { Id = 1, PhotoPath = "pf_1", Typ = 1, BaseSize = 140f, Weight = 20f },
                new PlatformConfig { Id = 2, PhotoPath = "pf_2", Typ = 2, BaseSize = 140f, Weight = 20f },
                new PlatformConfig { Id = 3, PhotoPath = "pf_3", Typ = 3, BaseSize = 140f, Weight = 20f },
            };
        }

        public static BarrierConfig FindBarrier(List<BarrierConfig> barriers, int step)
        {
            if (barriers == null)
            {
                return null;
            }

            for (int i = 0; i < barriers.Count; i++)
            {
                var item = barriers[i];
                if (item != null && step >= item.startStep && step <= item.endStep)
                {
                    return item;
                }
            }

            return null;
        }

        public static float ComputePlatformSize(GlobalConfig config, List<BarrierConfig> barriers,
            BarrierConfig currentBarrier, float baseSize, int step)
        {
            float reduction;
            if (currentBarrier == null || barriers == null || barriers.Count == 0)
            {
                // 没有匹配分段时使用全局默认缩小比例。
                reduction = Mathf.Max(0f, config.defaultScaleReduceValue) * Mathf.Max(0, step);
            }
            else
            {
                // 累计扣减：每个已经走过的分段按自己的比例缩小，避免跨段时尺寸突然回弹。
                reduction = 0f;
                for (int i = 0; i < barriers.Count; i++)
                {
                    BarrierConfig item = barriers[i];
                    if (item == null || step <= item.startStep)
                    {
                        continue;
                    }

                    int elapsed = Mathf.Min(step, item.endStep) - item.startStep;
                    if (elapsed > 0)
                    {
                        reduction += Mathf.Max(0f, item.scaleReduceValue) * elapsed;
                    }
                }
            }

            float size = baseSize * (1f - reduction);
            return Mathf.Max(config.normalPlatformMinSize, size);
        }

        public static float GetGoldProbability(GlobalConfig config, BarrierConfig barrier)
        {
            return barrier != null ? barrier.goldProbability : config.defaultGoldProbability;
        }

        public static float GetDirectionRightWeight(GlobalConfig config)
        {
            float right = Mathf.Max(0f, config.directionRightWeight);
            float up = Mathf.Max(0f, config.directionUpWeight);
            float total = right + up;
            return total <= 0f ? 0.5f : right / total;
        }

        static void Validate(GlobalConfig c)
        {
            if (c.batchGenCount < 1) c.batchGenCount = 10;
            if (c.initShowCount < 1) c.initShowCount = 2;
            if (c.initShowCount > c.batchGenCount) c.initShowCount = c.batchGenCount;
            if (c.poolSupplementThreshold < 0) c.poolSupplementThreshold = 2;
            if (c.singleGameReviveMax < 0) c.singleGameReviveMax = 0;
            if (c.comboMaxLimit < 1) c.comboMaxLimit = 5;
            if (c.centerBonusScore < 0) c.centerBonusScore = 0;
            if (c.baseScorePerJump < 1) c.baseScorePerJump = 1;
            if (c.comboMultiply < 0f) c.comboMultiply = 0.2f;
            if (c.goldPlatformFixedSize < 20f) c.goldPlatformFixedSize = 120f;
            if (c.normalPlatformMinSize < 10f) c.normalPlatformMinSize = 60f;
            if (c.jumpDistanceMin < 10f) c.jumpDistanceMin = 80f;
            if (c.jumpDistanceMax <= c.jumpDistanceMin) c.jumpDistanceMax = c.jumpDistanceMin + 140f;
            if (c.horizontalOffsetRange < 0f) c.horizontalOffsetRange = 0f;
            if (c.verticalOffsetRange < 0f) c.verticalOffsetRange = 0f;
            if (c.platformMinDistance < 0f) c.platformMinDistance = 0f;
            if (c.defaultScaleReduceValue < 0f) c.defaultScaleReduceValue = 0f;
            if (c.defaultGoldProbability < 0f || c.defaultGoldProbability > 1f) c.defaultGoldProbability = 0.1f;
            if (c.stepDoubleCount < 1) c.stepDoubleCount = 5;
            if (c.timeDoubleSec < 0.1f) c.timeDoubleSec = 8f;
            if (c.maxChargeTime < 0.1f) c.maxChargeTime = 1.15f;
            if (c.minChargeDistance < 0f) c.minChargeDistance = 20f;
            if (c.maxChargeDistance <= 0f) c.maxChargeDistance = 300f;
            if (c.maxChargeDistance < c.minChargeDistance) c.maxChargeDistance = c.minChargeDistance + 280f;
            if (c.maxChargeDistance < c.jumpDistanceMax) c.maxChargeDistance = c.jumpDistanceMax;
            if (c.jumpDurationMin < 0.05f) c.jumpDurationMin = 0.42f;
            if (c.jumpDurationMax < c.jumpDurationMin) c.jumpDurationMax = c.jumpDurationMin + 0.2f;
            if (c.jumpArcHeight < 0.05f) c.jumpArcHeight = 1.1f;
            if (c.fallGravity < 1f) c.fallGravity = 28f;
            if (c.centerRadiusRatio <= 0f || c.centerRadiusRatio > 0.9f) c.centerRadiusRatio = 0.34f;
            if (c.cameraOrthoSize < 2f) c.cameraOrthoSize = 5f;
            if (c.cameraFollowLerp < 0.1f) c.cameraFollowLerp = 5f;
            if (c.cameraLookAhead < 0f) c.cameraLookAhead = 0.9f;
            if (c.cameraLookUp < 0f) c.cameraLookUp = 0.2f;
            if (c.cameraOffsetX == 0f && c.cameraOffsetZ == 0f)
            {
                c.cameraOffsetX = 9f;
                c.cameraOffsetY = 8f;
                c.cameraOffsetZ = -9f;
            }

            if (c.cameraOffsetY < 1f) c.cameraOffsetY = 8f;
            if (c.platformBodyHeight < 0.2f) c.platformBodyHeight = 0.9f;
            if (c.platformLayerCount < 1) c.platformLayerCount = 5;
            if (c.platformLayerCount > 10) c.platformLayerCount = 10;
            if (c.groundY > -0.1f) c.groundY = -0.9f;
            if (c.pawnScale < 0.5f) c.pawnScale = 1.5f;
            if (c.lightIntensity < 0.1f) c.lightIntensity = 0.9f;
            if (c.shadowStrength < 0f || c.shadowStrength > 1f) c.shadowStrength = 0.5f;
            if (c.platformPopTime < 0.01f) c.platformPopTime = 0.18f;
            if (c.toastSeconds < 0.1f) c.toastSeconds = 1.1f;
            if (c.adSimulateSeconds < 0.2f) c.adSimulateSeconds = 1.6f;
            if (c.directionRightWeight < 0f) c.directionRightWeight = 0f;
            if (c.directionUpWeight < 0f) c.directionUpWeight = 0f;
            if (c.directionRightWeight + c.directionUpWeight <= 0f)
            {
                c.directionRightWeight = 0.5f;
                c.directionUpWeight = 0.5f;
            }
        }
    }
}

