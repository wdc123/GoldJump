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
        public string gameVersion = "V1.0.1";

        [Header("平台池")]
        public int batchGenCount = 10;
        public int initShowCount = 2;
        public int poolSupplementThreshold = 2;

        [Header("道具栏")]
        public int itemSlotCount = 3;

        [Header("金色平台")]
        public string goldPlatformPath = "pf/pf_gold";
        // 金色台子固定尺寸：外接圆直径（设计像素），不受分段缩小影响；正方形菱形摆放时等于屏幕宽度。
        public float goldPlatformFixedSize = 120f;
        // 金色台子形状：1 圆形 / 2 正方形 / 3 等边三角形；角度含义同 PlatformConfig.Angle。
        public int goldPlatformTyp = 2;
        public float goldPlatformAngle = 45f;
        public float normalPlatformMinSize = 60f;

        [Header("计分")]
        public int centerBonusScore = 2;
        public int baseScorePerJump = 1;
        public float comboMultiply = 0.2f;
        public int comboMaxLimit = 5;
        // 积分翻倍（步数/限时）最多叠加的层数，得分倍率 = 2^层数。
        public int scoreDoubleMaxStacks = 8;

        [Header("平台生成")]
        // 三种形状台子的出现概率：生成时先按这三项概率选出形状，再在该形状的 PlatformConfig 里按 Weight 随机。
        // 三项不要求严格相加为 1，抽取时会按可用形状（有 Weight > 0 的配置）的概率总和归一化；全部为 0 时等概率。
        public float circlePlatformProbability = 0.34f;
        public float squarePlatformProbability = 0.33f;
        public float trianglePlatformProbability = 0.33f;
        public float directionRightWeight = 0.5f;
        public float directionUpWeight = 0.5f;
        public float jumpDistanceMin = 80f;
        public float jumpDistanceMax = 220f;
        public float horizontalOffsetRange = 40f;
        public float verticalOffsetRange = 40f;
        // 相邻台子边缘之间的最小间隙（世界单位）。中心距离 = 两台外接半径之和 + 该值，保证台子不重叠且边缘至少间隔该值。
        public float platformMinDistance = 1f;
        // 开始台尺寸倍率（相对 PlatformConfig.Length / Radius）。
        public float startPlatformScale = 1.1f;
        // PlatformConfig 缺失/无效时的回退尺寸（设计像素）：外接圆半径与中心判定圆半径。
        public float defaultPlatformOuterRadius = 70f;
        public float defaultPlatformInnerRadius = 30f;

        [Header("增益")]
        public int stepDoubleCount = 5;
        public float timeDoubleSec = 8f;

        [Header("操作/物理（扩展参数）")]
        public float maxChargeTime = 1.15f;
        public float minChargeDistance = 20f;
        public float maxChargeDistance = 300f;
        public float jumpDurationMin = 0.42f;
        public float jumpDurationMax = 0.62f;
        public float jumpArcHeight = 1.1f;
        public float fallGravity = 28f;

        [Header("镜头（等距 3D）")]
        public float cameraOrthoSize = 3.5f;
        public float cameraFollowLerp = 5f;
        public float cameraLookUp = 0.2f;
        public float cameraOffsetX = 9f;
        public float cameraOffsetY = 8f;
        public float cameraOffsetZ = -9f;

        [Header("等距场景表现")]
        // 地面高度：放在所有平台贴图底部之下；棋子坠落时停在该地面高度上，不再穿透地面。
        public float groundY = -0.8f;
        // 棋子整体大小倍率，同时作用于内置 3D 棋子和棋子贴图。
        public float pawnScale = 1.5f;
        // 棋子贴图资源路径（Resources/UI 下，如 "pawn_1"；为空或找不到时使用内置 3D 棋子）。
        public string pawnResourcePath = "";
        public float lightEulerX = 50f;
        public float lightEulerY = 35f;
        public float lightIntensity = 0.9f;
        public float shadowStrength = 0.5f;

        [Header("表现")]
        public float platformPopTime = 0.18f;
        public float toastSeconds = 1.1f;

        [Header("音频（资源名，Resources/Audio 下；为空或找不到时不播放）")]
        public string bgmPath = "bgm";
        public string chargeSfxPath = "sfx_charge";
        public string jumpSfxPath = "sfx_jump";
        public string scoreSfxPath = "sfx_score";
        public string centerScoreSfxPath = "sfx_center";
        public string deathSfxPath = "sfx_death";
        public float bgmVolume = 0.6f;
        public float sfxVolume = 1f;

        [Header("广告")]
        /// <summary>广告开关：true 时使用道具 / 复活需要完整观看激励视频后才发放奖励；false 时不播广告，直接发放。</summary>
        public bool adEnabled = true;
        public float adSimulateSeconds = 1.6f;
        public bool adSimulateFail = false;

        public static GlobalConfig CreateDefault()
        {
            return new GlobalConfig();
        }
    }

    /// <summary>
    /// 分段难度。startStep/endStep 为闭区间，按当前步数匹配。
    /// 每个步数先生成一次缩小判定：按 shrinkProbability 判断是否缩小，缩小时在
    /// [scaleReduceMin, scaleReduceMax] 中随机一个值作为本次累计缩小比例增量。
    /// </summary>
    [Serializable]
    public class BarrierConfig
    {
        public int Id;
        public int startStep;
        public int endStep;
        public float scaleReduceMin;
        public float scaleReduceMax;
        public float shrinkProbability;
        public float goldProbability;
    }

    /// <summary>
    /// 台子资源池配置。Typ 对应 PlatformType，Weight 为抽中权重。尺寸单位为设计像素。
    /// PhotoPath：Resources/UI 下的贴图资源路径（如 pf/pf_1_1）；
    /// Radius：顶部台面中心判定圆半径；
    /// Length：圆形为半径，正方形 / 等边三角形为边长；
    /// Angle：摆放角度（度），台面的边与 x 轴（屏幕水平方向）的夹角，圆形忽略。
    /// </summary>
    [Serializable]
    public class PlatformConfig
    {
        public int Id;
        public string PhotoPath;
        public int Typ;
        public float Radius;
        public float Length;
        public float Angle;
        public float Weight;
    }

    /// <summary>道具配置。PhotoPath 为 Resources/UI 下的图标资源路径（如 item/item_1）；BuffId 对应 BuffConfig.Id。</summary>
    [Serializable]
    public class ItemConfig
    {
        public int Id;
        public string Desc;
        public string PhotoPath;
        public int BuffId;
    }

    /// <summary>增益/道具效果配置。Type 对应 BuffType：1 复活、2 百分百跳跃、3 限时积分翻倍、4 步数积分翻倍；Value 为效果数值。</summary>
    [Serializable]
    public class BuffConfig
    {
        public int Id;
        public string Name;
        public int Type;
        public float Value;
        public string Desc;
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

    [Serializable]
    internal class ItemConfigList
    {
        public ItemConfig[] items;
    }

    [Serializable]
    internal class BuffConfigList
    {
        public BuffConfig[] items;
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
                        var list = new List<BarrierConfig>(wrapper.items);
                        ValidateBarriers(list);
                        return list;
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
                        var list = new List<PlatformConfig>(wrapper.items);
                        ValidatePlatforms(list);
                        return list;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("[Config] PlatformConfig 解析失败，使用默认台子池：" + e.Message);
                }
            }

            return CreateDefaultPlatforms();
        }

        public static List<ItemConfig> LoadItems()
        {
            var asset = Resources.Load<TextAsset>("Config/ItemConfig");
            if (asset != null)
            {
                try
                {
                    var wrapper = JsonUtility.FromJson<ItemConfigList>(asset.text);
                    if (wrapper != null && wrapper.items != null && wrapper.items.Length > 0)
                    {
                        return new List<ItemConfig>(wrapper.items);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("[Config] ItemConfig 解析失败，使用默认道具池：" + e.Message);
                }
            }
            else
            {
                Debug.LogWarning("[Config] 未找到 Resources/Config/ItemConfig.json，使用内置默认道具池。");
            }

            return CreateDefaultItems();
        }

        public static List<BuffConfig> LoadBuffs(GlobalConfig config)
        {
            var asset = Resources.Load<TextAsset>("Config/BuffConfig");
            if (asset != null)
            {
                try
                {
                    var wrapper = JsonUtility.FromJson<BuffConfigList>(asset.text);
                    if (wrapper != null && wrapper.items != null && wrapper.items.Length > 0)
                    {
                        return new List<BuffConfig>(wrapper.items);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError("[Config] BuffConfig 解析失败，使用默认增益：" + e.Message);
                }
            }
            else
            {
                Debug.LogWarning("[Config] 未找到 Resources/Config/BuffConfig.json，使用内置默认增益。");
            }

            return CreateDefaultBuffs(config);
        }

        public static List<BarrierConfig> CreateDefaultBarriers()
        {
            return new List<BarrierConfig>
            {
                new BarrierConfig { Id = 1, startStep = 0, endStep = 9, scaleReduceMin = 0.01f, scaleReduceMax = 0.03f, shrinkProbability = 0.5f, goldProbability = 0.08f },
                new BarrierConfig { Id = 2, startStep = 10, endStep = 24, scaleReduceMin = 0.02f, scaleReduceMax = 0.06f, shrinkProbability = 0.5f, goldProbability = 0.12f },
                new BarrierConfig { Id = 3, startStep = 25, endStep = 999999, scaleReduceMin = 0.03f, scaleReduceMax = 0.09f, shrinkProbability = 0.5f, goldProbability = 0.18f },
            };
        }

        public static List<PlatformConfig> CreateDefaultPlatforms()
        {
            return new List<PlatformConfig>
            {
                new PlatformConfig { Id = 1, PhotoPath = "pf/pf_1_1", Typ = 1, Radius = 10f, Length = 70f, Angle = 0f, Weight = 20f },
                new PlatformConfig { Id = 2, PhotoPath = "pf/pf_2_1", Typ = 2, Radius = 10f, Length = 99f, Angle = 45f, Weight = 20f },
                new PlatformConfig { Id = 3, PhotoPath = "pf/pf_3_1", Typ = 3, Radius = 10f, Length = 121f, Angle = 60f, Weight = 20f },
            };
        }

        public static List<ItemConfig> CreateDefaultItems()
        {
            return new List<ItemConfig>
            {
                new ItemConfig { Id = 1, PhotoPath = "item/item_1", Desc = "复活一次，回到上一平台", BuffId = 1 },
                new ItemConfig { Id = 2, PhotoPath = "item/item_2", Desc = "跳到下一个平台中心", BuffId = 2 },
                new ItemConfig { Id = 3, PhotoPath = "item/item_3", Desc = "一段时间内得分翻倍", BuffId = 3 },
                new ItemConfig { Id = 4, PhotoPath = "item/item_4", Desc = "N步内得分翻倍", BuffId = 4 },
            };
        }

        public static List<BuffConfig> CreateDefaultBuffs(GlobalConfig config)
        {
            int stepCount = config != null ? Mathf.Max(1, config.stepDoubleCount) : 5;
            float timeSec = config != null ? Mathf.Max(0.1f, config.timeDoubleSec) : 8f;
            return new List<BuffConfig>
            {
                new BuffConfig { Id = 1, Name = "复活", Type = (int)BuffType.Revive, Value = 1f, Desc = "使用后立即复活并回到上一个成功平台，保留分数与增益" },
                new BuffConfig { Id = 2, Name = "100%跳跃", Type = (int)BuffType.SureJump, Value = 1f, Desc = "使用后系统帮助跳到下一个平台中心" },
                new BuffConfig { Id = 3, Name = "限时积分翻倍", Type = (int)BuffType.TimeDouble, Value = timeSec, Desc = timeSec.ToString("0.#") + "秒内得分翻倍（可叠加）" },
                new BuffConfig { Id = 4, Name = "步数积分翻倍", Type = (int)BuffType.StepDouble, Value = stepCount, Desc = "后续" + stepCount + "次有效跳跃得分翻倍（可叠加）" },
            };
        }

        /// <summary>台子配置的贴图资源名；为空时返回 fallback。</summary>
        public static string PickPhotoPath(PlatformConfig pc, string fallback)
        {
            if (pc == null || string.IsNullOrEmpty(pc.PhotoPath))
            {
                return fallback;
            }

            return pc.PhotoPath.Trim();
        }

        static void ValidateBarriers(List<BarrierConfig> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                BarrierConfig item = list[i];
                if (item == null)
                {
                    continue;
                }

                if (item.endStep < item.startStep)
                {
                    item.endStep = item.startStep;
                }

                item.scaleReduceMin = Mathf.Max(0f, item.scaleReduceMin);
                item.scaleReduceMax = Mathf.Max(item.scaleReduceMin, item.scaleReduceMax);
                item.shrinkProbability = Mathf.Clamp01(item.shrinkProbability);
                item.goldProbability = Mathf.Clamp01(item.goldProbability);
            }
        }

        static void ValidatePlatforms(List<PlatformConfig> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                PlatformConfig pc = list[i];
                if (pc == null)
                {
                    continue;
                }

                if (pc.Length <= 0f)
                {
                    pc.Length = 70f;
                }

                // 中心判定圆不能超过台面内切圆（圆 = 半径，正方形 = 边长/2，等边三角形 = 边长/(2√3)）。
                float inscribed = InscribedRadius((PlatformType)pc.Typ, pc.Length);
                if (pc.Radius <= 0f)
                {
                    pc.Radius = inscribed * 0.4f;
                }

                if (pc.Radius > inscribed)
                {
                    Debug.LogWarning("[Config] PlatformConfig Id=" + pc.Id + " 中心半径 Radius=" + pc.Radius
                                     + " 超出台面内切圆半径 " + inscribed.ToString("0.##") + "，已截断。");
                    pc.Radius = inscribed;
                }

                if (pc.Weight < 0f)
                {
                    pc.Weight = 0f;
                }
            }
        }

        /// <summary>台面内切圆半径（设计像素）。</summary>
        public static float InscribedRadius(PlatformType type, float length)
        {
            switch (type)
            {
                case PlatformType.Square:
                    return length * 0.5f;
                case PlatformType.Triangle:
                    return length / (2f * 1.73205081f);
                default:
                    return length;
            }
        }

        public static BuffConfig FindBuff(List<BuffConfig> buffs, int id)
        {
            if (buffs == null)
            {
                return null;
            }

            for (int i = 0; i < buffs.Count; i++)
            {
                if (buffs[i] != null && buffs[i].Id == id)
                {
                    return buffs[i];
                }
            }

            return null;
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

        /// <summary>
        /// 按当前步数对应分段的缩小概率和缩小比例范围，生成该步是否缩小以及本次缩小比例增量。
        /// </summary>
        public static bool TryRollShrink(BarrierConfig barrier, out float shrinkAmount)
        {
            shrinkAmount = 0f;
            if (barrier == null)
            {
                return false;
            }

            float probability = Mathf.Clamp01(barrier.shrinkProbability);
            if (probability <= 0f || UnityEngine.Random.value >= probability)
            {
                return false;
            }

            float min = Mathf.Max(0f, Mathf.Min(barrier.scaleReduceMin, barrier.scaleReduceMax));
            float max = Mathf.Max(min, Mathf.Max(barrier.scaleReduceMin, barrier.scaleReduceMax));
            shrinkAmount = UnityEngine.Random.Range(min, max);
            return shrinkAmount > 0f;
        }

        /// <summary>
        /// 根据累计缩小比例计算台子外接圆半径（设计像素）。baseOuterRadius 由 PlatformConfig 的 Typ + Length 推导，
        /// normalPlatformMinSize 是最小外直径，因此外接半径下限为 normalPlatformMinSize / 2。
        /// </summary>
        public static float ComputeShrunkOuterRadius(GlobalConfig config, float baseOuterRadius, float accumulatedReduction)
        {
            float radius = baseOuterRadius * Mathf.Max(0.1f, 1f - Mathf.Max(0f, accumulatedReduction));
            float minRadius = Mathf.Max(10f, config.normalPlatformMinSize) * 0.5f;
            return Mathf.Max(minRadius, radius);
        }

        public static float GetGoldProbability(BarrierConfig barrier)
        {
            return barrier != null ? barrier.goldProbability : 0f;
        }

        /// <summary>指定形状台子的出现概率权重（负数按 0 处理，不做归一化）。</summary>
        public static float GetPlatformTypeProbability(GlobalConfig config, PlatformType type)
        {
            if (config == null)
            {
                return 0f;
            }

            switch (type)
            {
                case PlatformType.Square:
                    return Mathf.Max(0f, config.squarePlatformProbability);
                case PlatformType.Triangle:
                    return Mathf.Max(0f, config.trianglePlatformProbability);
                default:
                    return Mathf.Max(0f, config.circlePlatformProbability);
            }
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
            if (c.itemSlotCount < 1) c.itemSlotCount = 3;
            if (c.itemSlotCount > 6) c.itemSlotCount = 6;
            if (c.comboMaxLimit < 1) c.comboMaxLimit = 5;
            if (c.scoreDoubleMaxStacks < 1) c.scoreDoubleMaxStacks = 8;
            if (c.scoreDoubleMaxStacks > 20) c.scoreDoubleMaxStacks = 20;
            if (c.centerBonusScore < 0) c.centerBonusScore = 0;
            if (c.baseScorePerJump < 1) c.baseScorePerJump = 1;
            if (c.comboMultiply < 0f) c.comboMultiply = 0.2f;
            if (c.goldPlatformFixedSize < 20f) c.goldPlatformFixedSize = 120f;
            if (c.goldPlatformTyp < 1 || c.goldPlatformTyp > 3) c.goldPlatformTyp = 2;
            if (c.normalPlatformMinSize < 10f) c.normalPlatformMinSize = 60f;
            if (c.jumpDistanceMin < 10f) c.jumpDistanceMin = 80f;
            if (c.jumpDistanceMax <= c.jumpDistanceMin) c.jumpDistanceMax = c.jumpDistanceMin + 140f;
            if (c.horizontalOffsetRange < 0f) c.horizontalOffsetRange = 0f;
            if (c.verticalOffsetRange < 0f) c.verticalOffsetRange = 0f;
            if (c.platformMinDistance < 0f) c.platformMinDistance = 0f;
            if (c.startPlatformScale <= 0.1f) c.startPlatformScale = 1.1f;
            if (c.defaultPlatformOuterRadius <= 0f) c.defaultPlatformOuterRadius = 70f;
            if (c.defaultPlatformInnerRadius <= 0f) c.defaultPlatformInnerRadius = 30f;
            if (c.defaultPlatformInnerRadius > c.defaultPlatformOuterRadius)
                c.defaultPlatformInnerRadius = c.defaultPlatformOuterRadius;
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
            if (c.cameraOrthoSize < 2f) c.cameraOrthoSize = 5f;
            if (c.cameraFollowLerp < 0.1f) c.cameraFollowLerp = 5f;
            if (c.cameraLookUp < 0f) c.cameraLookUp = 0.2f;
            if (c.cameraOffsetX == 0f && c.cameraOffsetZ == 0f)
            {
                c.cameraOffsetX = 9f;
                c.cameraOffsetY = 8f;
                c.cameraOffsetZ = -9f;
            }

            if (c.cameraOffsetY < 1f) c.cameraOffsetY = 8f;
            if (c.groundY > -0.1f) c.groundY = -0.8f;
            if (c.pawnScale < 0.5f) c.pawnScale = 1.5f;
            if (c.pawnResourcePath == null) c.pawnResourcePath = "";
            c.bgmVolume = Mathf.Clamp01(c.bgmVolume);
            c.sfxVolume = Mathf.Clamp01(c.sfxVolume);
            if (c.lightIntensity < 0.1f) c.lightIntensity = 0.9f;
            if (c.shadowStrength < 0f || c.shadowStrength > 1f) c.shadowStrength = 0.5f;
            if (c.platformPopTime < 0.01f) c.platformPopTime = 0.18f;
            if (c.toastSeconds < 0.1f) c.toastSeconds = 1.1f;
            if (c.adSimulateSeconds < 0.2f) c.adSimulateSeconds = 1.6f;
            if (c.circlePlatformProbability < 0f) c.circlePlatformProbability = 0f;
            if (c.squarePlatformProbability < 0f) c.squarePlatformProbability = 0f;
            if (c.trianglePlatformProbability < 0f) c.trianglePlatformProbability = 0f;
            if (c.circlePlatformProbability + c.squarePlatformProbability + c.trianglePlatformProbability <= 0f)
            {
                c.circlePlatformProbability = 0.34f;
                c.squarePlatformProbability = 0.33f;
                c.trianglePlatformProbability = 0.33f;
            }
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

