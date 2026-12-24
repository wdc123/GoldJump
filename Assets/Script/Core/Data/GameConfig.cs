using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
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
    /// 关卡配置（关卡制）。每行是一关，每关独立从关首河岸台起跳、到关尾河岸台结束：
    /// pfTotalNum 为这一关的总台子数量（含关首河岸台和关尾河岸台）。
    /// 关首/关尾河岸台固定为正方形、不缩小、不会变金色；关首河岸台陆地铺在后方，关尾河岸台陆地铺在前方。
    /// 每块普通台子按 shrinkProbability 判断是否缩小，缩小时直接在
    /// [scaleReduceMin, scaleReduceMax] 中随机一个值作为这块台子的缩小比例（不跨台子累加）。
    /// energyMax 为本关能量条上限：小羊每次得分都会为能量条充能，充满后下一个出现的普通台子变为金色台子
    /// （下一个台子是终点河岸台时不再出现金色台子）；金色台子只由能量条产生，不按概率、也不配置固定金台。
    /// </summary>
    [Serializable]
    public class BarrierConfig
    {
        public int Id;
        /// <summary>关卡名字，刻在起点沙岸的石碑上（LevelStele）。</summary>
        public string Name;
        public int pfTotalNum;
        public float scaleReduceMin;
        public float scaleReduceMax;
        public float shrinkProbability;
        public int energyMax;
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

    /// <summary>配置错误：配置文件缺失、解析失败、缺字段或数值不合法。</summary>
    public class ConfigException : Exception
    {
        public ConfigException(string message) : base(message)
        {
        }
    }

    /// <summary>从 Resources/Config 读取 JSON。文件缺失、解析失败或配置不合法时抛出 ConfigException，不使用兜底值。</summary>
    public static class ConfigLoader
    {
        public const float PixelsPerUnit = 100f;

        /// <summary>
        /// 读取常量配置 Resources/Config/ConstConfig.json（由 Excel/ConstConfig.xlsx 经 python tool.py config 导出）。
        /// 文件缺失、解析失败、缺字段或数值不合法时直接抛出 ConfigException，不使用任何兜底值。
        /// </summary>
        public static ConstConfig LoadConst()
        {
            string text = LoadText("ConstConfig");
            ConstConfig config;
            try
            {
                config = JsonUtility.FromJson<ConstConfig>(text);
            }
            catch (Exception e)
            {
                throw Fail("ConstConfig.json 解析失败：" + e.Message);
            }

            if (config == null)
            {
                throw Fail("ConstConfig.json 内容为空");
            }

            var errors = new List<string>();
            foreach (string field in ConstConfig.FieldNames)
            {
                if (!Regex.IsMatch(text, "\"" + Regex.Escape(field) + "\"\\s*:"))
                {
                    errors.Add("缺少常量 " + field);
                }
            }

            Validate(config, errors);
            ThrowIfAny("ConstConfig", errors);
            return config;
        }

        public static List<BarrierConfig> LoadBarriers()
        {
            List<BarrierConfig> list = LoadList<BarrierConfigList, BarrierConfig>("BarrierConfig", w => w.items);
            var errors = new List<string>();
            ValidateBarriers(list, errors);
            ThrowIfAny("BarrierConfig", errors);
            return list;
        }

        public static List<PlatformConfig> LoadPlatforms(ConstConfig config)
        {
            List<PlatformConfig> list = LoadList<PlatformConfigList, PlatformConfig>("PlatformConfig", w => w.items);
            var errors = new List<string>();
            ValidatePlatforms(list, config, errors);
            ThrowIfAny("PlatformConfig", errors);
            return list;
        }

        public static List<BuffConfig> LoadBuffs()
        {
            List<BuffConfig> list = LoadList<BuffConfigList, BuffConfig>("BuffConfig", w => w.items);
            var errors = new List<string>();
            for (int i = 0; i < list.Count; i++)
            {
                BuffConfig buff = list[i];
                if (buff.Type < (int)BuffType.Revive || buff.Type > (int)BuffType.StepDouble)
                {
                    errors.Add("Id=" + buff.Id + " 的 Type=" + buff.Type + " 不合法（1 复活 / 2 百分百跳跃 / 3 限时积分翻倍 / 4 步数积分翻倍）");
                }

                if ((buff.Type == (int)BuffType.TimeDouble || buff.Type == (int)BuffType.StepDouble) && buff.Value <= 0f)
                {
                    errors.Add("Id=" + buff.Id + " 的 Value 必须大于 0（限时秒数 / 步数）");
                }
            }

            ThrowIfAny("BuffConfig", errors);
            return list;
        }

        /// <summary>道具表：每个道具的 BuffId 必须能在 BuffConfig 里找到。</summary>
        public static List<ItemConfig> LoadItems(List<BuffConfig> buffs)
        {
            List<ItemConfig> list = LoadList<ItemConfigList, ItemConfig>("ItemConfig", w => w.items);
            var errors = new List<string>();
            for (int i = 0; i < list.Count; i++)
            {
                ItemConfig item = list[i];
                if (FindBuff(buffs, item.BuffId) == null)
                {
                    errors.Add("Id=" + item.Id + " 的 BuffId=" + item.BuffId + " 在 BuffConfig 里不存在");
                }

                if (string.IsNullOrEmpty(item.PhotoPath))
                {
                    errors.Add("Id=" + item.Id + " 没有填写 PhotoPath");
                }
            }

            ThrowIfAny("ItemConfig", errors);
            return list;
        }

        // ---------------------------------------------------------------- 读取与报错

        static string LoadText(string name)
        {
            var asset = Resources.Load<TextAsset>("Config/" + name);
            if (asset == null)
            {
                throw Fail("未找到 Resources/Config/" + name + ".json，请在项目根目录运行 python tool.py config");
            }

            return asset.text;
        }

        static List<TItem> LoadList<TWrapper, TItem>(string name, Func<TWrapper, TItem[]> items)
        {
            string text = LoadText(name);
            TWrapper wrapper;
            try
            {
                wrapper = JsonUtility.FromJson<TWrapper>(text);
            }
            catch (Exception e)
            {
                throw Fail(name + ".json 解析失败：" + e.Message);
            }

            TItem[] array = wrapper != null ? items(wrapper) : null;
            if (array == null || array.Length == 0)
            {
                throw Fail(name + ".json 没有任何配置行");
            }

            var list = new List<TItem>(array.Length);
            for (int i = 0; i < array.Length; i++)
            {
                if (array[i] == null)
                {
                    throw Fail(name + ".json 第 " + (i + 1) + " 行为空");
                }

                list.Add(array[i]);
            }

            return list;
        }

        static ConfigException Fail(string message)
        {
            return new ConfigException("[Config] " + message);
        }

        static void ThrowIfAny(string table, List<string> errors)
        {
            if (errors.Count == 0)
            {
                return;
            }

            throw Fail(table + " 配置有误（改 Excel/" + table + ".xlsx 后运行 python tool.py config）：\n  - "
                       + string.Join("\n  - ", errors));
        }

        static void Require(List<string> errors, bool ok, string message)
        {
            if (!ok)
            {
                errors.Add(message);
            }
        }

        static void ValidateBarriers(List<BarrierConfig> list, List<string> errors)
        {
            var ids = new HashSet<int>();
            for (int i = 0; i < list.Count; i++)
            {
                BarrierConfig b = list[i];
                string id = "Id=" + b.Id + " ";
                Require(errors, b.Id > 0, "关卡 Id 必须大于 0");
                Require(errors, ids.Add(b.Id), id + "关卡 Id 重复");
                Require(errors, b.pfTotalNum >= 2,
                    id + "pfTotalNum 必须 ≥ 2（每关至少包含关首河岸台和关尾河岸台）");
                Require(errors, b.scaleReduceMin >= 0f, id + "scaleReduceMin 不能小于 0");
                Require(errors, b.scaleReduceMax >= b.scaleReduceMin, id + "scaleReduceMax 不能小于 scaleReduceMin");
                Require(errors, b.scaleReduceMax < 1f, id + "scaleReduceMax 必须小于 1");
                Require(errors, b.shrinkProbability >= 0f && b.shrinkProbability <= 1f, id + "shrinkProbability 必须在 0~1");
                Require(errors, b.shrinkProbability <= 0f || b.scaleReduceMax > 0f,
                    id + "shrinkProbability 大于 0 时 scaleReduceMax 必须大于 0");
                Require(errors, b.energyMax >= 0, id + "energyMax 不能小于 0（0 表示关闭能量条功能）");
            }
        }

        static void ValidatePlatforms(List<PlatformConfig> list, ConstConfig config, List<string> errors)
        {
            bool hasSquare = false;
            bool hasWeighted = false;
            for (int i = 0; i < list.Count; i++)
            {
                PlatformConfig pc = list[i];
                string id = "Id=" + pc.Id + " ";
                bool typeOk = pc.Typ >= 1 && pc.Typ <= 3;
                Require(errors, typeOk, id + "Typ 必须是 1 圆形 / 2 正方形 / 3 等边三角形");
                Require(errors, !string.IsNullOrEmpty(pc.PhotoPath), id + "没有填写 PhotoPath");
                Require(errors, pc.Length > 0f, id + "Length 必须大于 0");
                Require(errors, pc.Radius > 0f, id + "Radius 必须大于 0");
                Require(errors, pc.Weight >= 0f, id + "Weight 不能小于 0");
                if (typeOk && pc.Length > 0f)
                {
                    // 中心判定圆不能超过台面内切圆（圆 = 半径，正方形 = 边长/2，等边三角形 = 边长/(2√3)）。
                    float inscribed = InscribedRadius((PlatformType)pc.Typ, pc.Length);
                    Require(errors, pc.Radius <= inscribed,
                        id + "Radius=" + pc.Radius + " 超出台面内切圆半径 " + inscribed.ToString("0.##"));

                    // 中心点移到视觉中心（见 GrassTuft.RootOffset）后，判定圆仍不能超出台面。
                    var type = (PlatformType)pc.Typ;
                    Vector2 offset = VisualCenterOffset(config, pc.Radius);
                    float room = PlatformShape.DistanceToEdge(type, pc.Length, pc.Angle, offset);
                    Require(errors, pc.Radius <= room,
                        id + "中心点移到视觉中心（往屏幕下方 " + offset.magnitude.ToString("0.#") + "）后，Radius=" + pc.Radius
                        + " 超出台面（最大 " + room.ToString("0.##") + "），请调小 Radius 或调大 Length");
                }

                if (pc.Weight > 0f)
                {
                    hasWeighted = true;
                    hasSquare |= pc.Typ == (int)PlatformType.Square;
                }
            }

            Require(errors, hasWeighted, "至少要有一个 Weight > 0 的台子");
            Require(errors, hasSquare, "开始台固定为正方形，至少要有一个 Typ=2 且 Weight > 0 的台子");
        }

        /// <summary>相机俯角的正切：cameraOffsetY / 水平距离。</summary>
        public static float CameraPitchTan(ConstConfig config)
        {
            float horizontal = Mathf.Sqrt(config.cameraOffsetX * config.cameraOffsetX + config.cameraOffsetZ * config.cameraOffsetZ);
            return config.cameraOffsetY / horizontal;
        }

        /// <summary>
        /// 逻辑平面里沿“远离相机”方向移动 1 世界单位时，在屏幕竖直方向（地形画布局部 Y）上的投影长度。
        /// 相机俯角为 θ 时等于 sinθ = cameraOffsetY / 相机到目标距离。
        /// </summary>
        public static float ScreenUpPerLogical(ConstConfig config)
        {
            float length = Mathf.Sqrt(config.cameraOffsetX * config.cameraOffsetX
                + config.cameraOffsetY * config.cameraOffsetY
                + config.cameraOffsetZ * config.cameraOffsetZ);
            return length > 0.0001f ? config.cameraOffsetY / length : 1f;
        }

        /// <summary>台子中心点（判定圆、小青草、小羊站立点）相对几何中心的偏移（单位同 centerRadius），见 GrassTuft.RootOffset。</summary>
        public static Vector2 VisualCenterOffset(ConstConfig config, float centerRadius)
        {
            return GrassTuft.RootOffset(centerRadius, ToCameraLogical(config), CameraPitchTan(config));
        }

        /// <summary>逻辑平面里“朝向相机”的方向（即屏幕向下的方向），由相机偏移 cameraOffsetX / cameraOffsetZ 决定。</summary>
        public static Vector2 ToCameraLogical(ConstConfig config)
        {
            Vector2 logical = IsoWorld.ToLogical(new Vector3(config.cameraOffsetX, 0f, config.cameraOffsetZ));
            return logical.normalized;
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

        public static BarrierConfig FindBarrierById(List<BarrierConfig> barriers, int id)
        {
            if (barriers == null)
            {
                return null;
            }

            for (int i = 0; i < barriers.Count; i++)
            {
                var item = barriers[i];
                if (item != null && item.Id == id)
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>
        /// 按当前步数对应分段的缩小概率和缩小比例范围，生成该台子是否缩小以及本台的缩小比例。
        /// </summary>
        public static bool TryRollShrink(BarrierConfig barrier, out float shrinkAmount)
        {
            shrinkAmount = 0f;
            if (barrier == null)
            {
                return false;
            }

            float probability = barrier.shrinkProbability;
            if (probability <= 0f || UnityEngine.Random.value >= probability)
            {
                return false;
            }

            shrinkAmount = UnityEngine.Random.Range(barrier.scaleReduceMin, barrier.scaleReduceMax);
            return shrinkAmount > 0f;
        }

        /// <summary>
        /// 根据缩小比例计算台子外接圆半径（设计像素，不累加，直接按本次比例缩放）。baseOuterRadius 由 PlatformConfig 的 Typ + Length 推导，
        /// normalPlatformMinSize 是最小外直径，因此外接半径下限为 normalPlatformMinSize / 2。
        /// </summary>
        public static float ComputeShrunkOuterRadius(ConstConfig config, float baseOuterRadius, float reduction)
        {
            float radius = baseOuterRadius * Mathf.Max(0.1f, 1f - Mathf.Max(0f, reduction));
            float minRadius = config.normalPlatformMinSize * 0.5f;
            return Mathf.Max(minRadius, radius);
        }

        /// <summary>指定形状台子的出现概率权重（不做归一化）。</summary>
        public static float GetPlatformTypeProbability(ConstConfig config, PlatformType type)
        {
            switch (type)
            {
                case PlatformType.Square:
                    return config.squarePlatformProbability;
                case PlatformType.Triangle:
                    return config.trianglePlatformProbability;
                default:
                    return config.circlePlatformProbability;
            }
        }

        public static float GetDirectionRightWeight(ConstConfig config)
        {
            return config.directionRightWeight / (config.directionRightWeight + config.directionUpWeight);
        }

        /// <summary>检查常量是否合法，不合法的写进 errors（不修改任何值）。</summary>
        static void Validate(ConstConfig c, List<string> errors)
        {
            Require(errors, c.batchGenCount >= 1, "batchGenCount 必须 ≥ 1");
            Require(errors, c.initShowCount >= 1 && c.initShowCount <= c.batchGenCount, "initShowCount 必须在 1 ~ batchGenCount");
            Require(errors, c.poolSupplementThreshold >= 0, "poolSupplementThreshold 不能小于 0");
            Require(errors, c.itemSlotCount >= 1 && c.itemSlotCount <= 6, "itemSlotCount 必须在 1~6");
            Require(errors, c.comboMaxLimit >= 1, "comboMaxLimit 必须 ≥ 1");
            Require(errors, c.scoreDoubleMaxStacks >= 1 && c.scoreDoubleMaxStacks <= 20, "scoreDoubleMaxStacks 必须在 1~20");
            Require(errors, c.centerBonusScore >= 0, "centerBonusScore 不能小于 0");
            Require(errors, c.baseScorePerJump >= 1, "baseScorePerJump 必须 ≥ 1");
            Require(errors, c.comboMultiply >= 0f, "comboMultiply 不能小于 0");
            Require(errors, !string.IsNullOrEmpty(c.goldPlatformPath), "goldPlatformPath 不能为空");
            Require(errors, c.goldPlatformFixedSize >= 20f, "goldPlatformFixedSize 必须 ≥ 20");
            Require(errors, c.goldPlatformTyp >= 1 && c.goldPlatformTyp <= 3, "goldPlatformTyp 必须是 1/2/3");
            Require(errors, c.normalPlatformMinSize >= 10f, "normalPlatformMinSize 必须 ≥ 10");
            Require(errors, c.jumpDistanceMin >= 10f, "jumpDistanceMin 必须 ≥ 10");
            Require(errors, c.jumpDistanceMax > c.jumpDistanceMin, "jumpDistanceMax 必须大于 jumpDistanceMin");
            Require(errors, c.horizontalOffsetRange >= 0f, "horizontalOffsetRange 不能小于 0");
            Require(errors, c.verticalOffsetRange >= 0f, "verticalOffsetRange 不能小于 0");
            Require(errors, c.platformMinDistance >= 0f, "platformMinDistance 不能小于 0");
            Require(errors, c.startPlatformScale > 0.1f, "startPlatformScale 必须大于 0.1");
            Require(errors, c.stepDoubleCount >= 1, "stepDoubleCount 必须 ≥ 1");
            Require(errors, c.timeDoubleSec >= 0.1f, "timeDoubleSec 必须 ≥ 0.1");
            Require(errors, c.maxChargeTime >= 0.1f, "maxChargeTime 必须 ≥ 0.1");
            Require(errors, c.minChargeDistance >= 0f, "minChargeDistance 不能小于 0");
            Require(errors, c.maxChargeDistance > c.minChargeDistance, "maxChargeDistance 必须大于 minChargeDistance");
            Require(errors, c.maxChargeDistance >= c.jumpDistanceMax, "maxChargeDistance 不能小于 jumpDistanceMax（否则蓄满也跳不到最远的台子）");
            Require(errors, c.jumpDurationMin >= 0.05f, "jumpDurationMin 必须 ≥ 0.05");
            Require(errors, c.jumpDurationMax >= c.jumpDurationMin, "jumpDurationMax 不能小于 jumpDurationMin");
            Require(errors, c.jumpArcHeight >= 0.05f, "jumpArcHeight 必须 ≥ 0.05");
            Require(errors, c.fallGravity >= 1f, "fallGravity 必须 ≥ 1");
            Require(errors, c.cameraOrthoSize >= 2f, "cameraOrthoSize 必须 ≥ 2");
            Require(errors, c.cameraFollowLerp >= 0.1f, "cameraFollowLerp 必须 ≥ 0.1");
            Require(errors, c.cameraLookUp >= 0f, "cameraLookUp 不能小于 0");
            Require(errors, c.cameraOffsetX != 0f || c.cameraOffsetZ != 0f, "cameraOffsetX 和 cameraOffsetZ 不能同时为 0");
            Require(errors, c.cameraOffsetY >= 1f, "cameraOffsetY 必须 ≥ 1");
            Require(errors, c.groundY <= -0.1f, "groundY 必须 ≤ -0.1（河面要在台面下方）");
            Require(errors, c.pawnScale >= 0.5f, "pawnScale 必须 ≥ 0.5");
            Require(errors, c.pawnBlinkIntervalMin >= 0.5f, "pawnBlinkIntervalMin 必须 ≥ 0.5");
            Require(errors, c.pawnBlinkIntervalMax >= c.pawnBlinkIntervalMin, "pawnBlinkIntervalMax 不能小于 pawnBlinkIntervalMin");
            Require(errors, c.pawnBlinkTime >= 0.03f && c.pawnBlinkTime < c.pawnBlinkIntervalMin,
                "pawnBlinkTime 必须 ≥ 0.03 且小于 pawnBlinkIntervalMin");
            Require(errors, c.riverExtraDepth >= 0f && c.riverExtraDepth <= 1.5f, "riverExtraDepth 必须在 0 ~ 1.5 之间");
            Require(errors, c.startShoreGap >= 0f && c.startShoreGap <= 3f, "startShoreGap 必须在 0 ~ 3 之间");
            Require(errors, c.endShoreGap >= 0f && c.endShoreGap <= 3f, "endShoreGap 必须在 0 ~ 3 之间");
            Require(errors, c.fishCount >= 0 && c.fishCount <= 30, "fishCount 必须在 0 ~ 30 之间");
            Color fishColor;
            Require(errors, c.fishCount <= 0 || (!string.IsNullOrEmpty(c.fishColor) && ColorUtility.TryParseHtmlString(c.fishColor.Trim(), out fishColor)),
                "fishColor 必须是十六进制颜色，如 #0A292F");
            Require(errors, c.fishAlphaMin >= 0f && c.fishAlphaMax <= 1f && c.fishAlphaMin <= c.fishAlphaMax, "fishAlphaMin / fishAlphaMax 必须在 0 ~ 1 且最小值不大于最大值");
            Require(errors, c.fishSizeMin > 0f && c.fishSizeMin <= c.fishSizeMax, "fishSizeMin 必须 > 0 且不大于 fishSizeMax");
            Require(errors, c.fishSpeedSmall >= 0f && c.fishSpeedLarge >= 0f, "fishSpeedSmall / fishSpeedLarge 不能小于 0");
            Require(errors, c.fishLifeMin >= 2.5f && c.fishLifeMin <= c.fishLifeMax, "fishLifeMin 必须 ≥ 2.5（淡入淡出要 2.7 秒）且不大于 fishLifeMax");
            Require(errors, c.lightIntensity >= 0.1f, "lightIntensity 必须 ≥ 0.1");
            Require(errors, c.shadowStrength >= 0f && c.shadowStrength <= 1f, "shadowStrength 必须在 0~1");
            Require(errors, c.bgmVolume >= 0f && c.bgmVolume <= 1f, "bgmVolume 必须在 0~1");
            Require(errors, c.sfxVolume >= 0f && c.sfxVolume <= 1f, "sfxVolume 必须在 0~1");
            Require(errors, c.platformPopTime >= 0.01f, "platformPopTime 必须 ≥ 0.01");
            Require(errors, c.platformDropHeight >= 0f, "platformDropHeight 不能小于 0");
            Require(errors, c.platformDropTime >= 0.05f, "platformDropTime 必须 ≥ 0.05");
            Require(errors, c.waterImpactStrength >= 0f, "waterImpactStrength 不能小于 0");
            Require(errors, c.toastSeconds >= 0.1f, "toastSeconds 必须 ≥ 0.1");
            Require(errors, c.adSimulateSeconds >= 0.2f, "adSimulateSeconds 必须 ≥ 0.2");
            Require(errors, c.circlePlatformProbability >= 0f && c.squarePlatformProbability >= 0f
                            && c.trianglePlatformProbability >= 0f, "三种台子出现概率不能小于 0");
            Require(errors, c.circlePlatformProbability + c.squarePlatformProbability + c.trianglePlatformProbability > 0f,
                "三种台子出现概率不能全为 0");
            Require(errors, c.directionRightWeight >= 0f && c.directionUpWeight >= 0f, "方向权重不能小于 0");
            Require(errors, c.directionRightWeight + c.directionUpWeight > 0f, "directionRightWeight 和 directionUpWeight 不能全为 0");
        }
    }
}

