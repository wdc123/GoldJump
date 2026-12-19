using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 连击表现：颜色按连击数依次为 绿、蓝、紫、金、橙、红（第 6 次及以上都是红），
    /// 强度随连击数从 0 增长到 1（达到 comboMaxLimit 时为 1）。脚底中心光效（CenterHitEffect）和头顶飘字（ScorePopEffect）共用。
    /// </summary>
    public static class ComboStyle
    {
        static readonly Color[] Colors =
        {
            new Color(0.36f, 0.88f, 0.36f, 1f), // 绿
            new Color(0.26f, 0.62f, 1.00f, 1f), // 蓝
            new Color(0.72f, 0.42f, 1.00f, 1f), // 紫
            new Color(1.00f, 0.82f, 0.20f, 1f), // 金
            new Color(1.00f, 0.55f, 0.12f, 1f), // 橙
            new Color(1.00f, 0.24f, 0.22f, 1f), // 红
        };

        /// <summary>颜色档位数（6）。</summary>
        public static int LevelCount
        {
            get { return Colors.Length; }
        }

        /// <summary>连击档位：第 1 次连击为 0（绿），第 6 次及以上为 5（红）。</summary>
        public static int Level(int combo)
        {
            return Mathf.Clamp(combo - 1, 0, Colors.Length - 1);
        }

        public static Color ColorOf(int combo)
        {
            return Colors[Level(combo)];
        }

        /// <summary>描边色：同色相压暗。</summary>
        public static Color OutlineOf(int combo)
        {
            Color c = ColorOf(combo) * 0.42f;
            c.a = 0.95f;
            return c;
        }

        /// <summary>效果强度 0~1：第 1 次连击为 0，达到连击上限 comboMax 时为 1。</summary>
        public static float Strength(int combo, int comboMax)
        {
            if (comboMax <= 1)
            {
                return 1f;
            }

            return Mathf.Clamp01((combo - 1f) / (comboMax - 1f));
        }
    }
}
