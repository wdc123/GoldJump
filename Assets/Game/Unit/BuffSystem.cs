using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    public enum BuffType
    {
        StepDouble = 0,
        TimeDouble = 1,
        SureNextJump = 2,
    }

    public class BuffOption
    {
        public BuffType Type;
        public string Title;
        public string Description;
    }

    public static class BuffCatalog
    {
        /// <summary>金色台子弹窗里的可选项。sureNextJumpEnable 关闭时不显示“下一步必定成功”。</summary>
        public static List<BuffOption> BuildOptions(GlobalConfig config)
        {
            var options = new List<BuffOption>
            {
                new BuffOption
                {
                    Type = BuffType.StepDouble,
                    Title = "步数积分翻倍",
                    Description = "后续 " + config.stepDoubleCount + " 次有效跳跃得分翻倍（可叠加）",
                },
                new BuffOption
                {
                    Type = BuffType.TimeDouble,
                    Title = "限时积分翻倍",
                    Description = config.timeDoubleSec.ToString("0.#") + " 秒内得分翻倍（可叠加）",
                },
            };

            if (config.sureNextJumpEnable)
            {
                options.Add(new BuffOption
                {
                    Type = BuffType.SureNextJump,
                    Title = "下一步必定成功",
                    Description = "下一次跳跃强制落地，不会坠落（仅生效一次）",
                });
            }

            // 洗牌
            for (int i = options.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                BuffOption tmp = options[i];
                options[i] = options[j];
                options[j] = tmp;
            }

            return options;
        }
    }
}
