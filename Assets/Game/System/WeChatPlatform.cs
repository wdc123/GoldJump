using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace GoldJump
{
    /// <summary>
    /// 微信小游戏平台初始化：初始化微信 SDK（同时保证导出时微信运行库不被裁剪）。
    /// 中文字体使用随包的游戏字体（UiFactory.GameFontPath），不依赖微信系统字体：
    /// 系统字体在开发者工具、iOS 18 上不可用，且需要额外配置 CDN 后备字体。
    /// 编辑器和非 WebGL 平台下不做任何事。
    /// </summary>
    public static class WeChatPlatform
    {
        public static void Init()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WX.InitSDK(code => Debug.Log("[WeChat] SDK 初始化完成，code=" + code));
#endif
        }
    }
}
