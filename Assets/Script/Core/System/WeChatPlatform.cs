using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace GoldJump
{
    /// <summary>
    /// 微信小游戏平台能力：初始化微信 SDK（同时保证导出时微信运行库不被裁剪）、转发分享。
    /// 中文字体使用随包的游戏字体（UiFactory.GameFontPath），不依赖微信系统字体。
    /// 编辑器和非 WebGL 平台下不调用微信接口。
    /// </summary>
    public static class WeChatPlatform
    {
        /// <summary>是否运行在微信小游戏里（编辑器里为 false）。</summary>
        public static bool IsWeChat
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        static ConstConfig config;
        static System.Func<int> bestScore;

        /// <param name="constConfig">分享标题 shareTitle 取自常量配置</param>
        /// <param name="getBestScore">分享时读取当前历史最高分，用来替换标题里的 {score}</param>
        public static void Init(ConstConfig constConfig, System.Func<int> getBestScore)
        {
            config = constConfig;
            bestScore = getBestScore;
#if UNITY_WEBGL && !UNITY_EDITOR
            WX.InitSDK(code =>
            {
                Debug.Log("[WeChat] SDK 初始化完成，code=" + code);
                EnableShareMenu();

                // 注册微信真实激励视频广告 Provider（adEnabled = true 时 AdService 走这条真实广告流程）。
                if (AdService.Provider == null)
                {
                    AdService.Provider = WeChatRewardedAdProvider.Create(config != null ? config.rewardedAdUnitId : null);
                }
            });
#endif
        }

        /// <summary>分享标题：ConstConfig.shareTitle，其中 {score} 替换为历史最高分。</summary>
        static string ShareTitle()
        {
            int score = bestScore != null ? bestScore() : 0;
            return config.shareTitle.Replace("{score}", score.ToString());
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>打开右上角菜单里的“转发给朋友”“分享到朋友圈”，并设置转发内容。</summary>
        static void EnableShareMenu()
        {
            WX.ShowShareMenu(new ShowShareMenuOption
            {
                withShareTicket = false,
                menus = new[] { "shareAppMessage", "shareTimeline" },
            });

            // 右上角“转发”：回调里返回最新的标题（最高分可能已经变化）。
            WX.OnShareAppMessage(new WXShareAppMessageParam { title = ShareTitle() },
                reply => reply(new WXShareAppMessageParam { title = ShareTitle() }));
        }
#endif

        /// <summary>
        /// 游戏内“分享”按钮：拉起微信转发给朋友。不填图片时微信自动截取当前画面作为分享图。
        /// 返回 false 表示当前环境不支持（编辑器）。
        /// </summary>
        public static bool Share()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WX.ShareAppMessage(new ShareAppMessageOption { title = ShareTitle() });
            return true;
#else
            Debug.Log("[WeChat] 编辑器内不支持分享，标题：" + ShareTitle());
            return false;
#endif
        }
    }
}
