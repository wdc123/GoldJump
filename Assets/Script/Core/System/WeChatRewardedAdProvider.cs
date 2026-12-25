using System;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace GoldJump
{
    /// <summary>
    /// 微信小游戏激励视频广告 Provider（真实广告流程，仅 UNITY_WEBGL 且非编辑器下生效）。
    /// 负责把微信 WXRewardedVideoAd 的 加载 / 展示 / 关闭 / 错误 回调封装成 IRewardedAdProvider 的
    /// “只回调一次”的 onComplete：
    ///   - 只有 OnClose 回调里 isEnded == true（完整观看）才回调 true；
    ///   - 用户中途关闭（isEnded == false）、加载失败、展示失败、播放出错、加载/展示/关闭超时，一律回调 false；
    ///   - 每次请求结束后都会清理状态并在短暂延迟后自动重新加载，保证下一次请求可用、不会卡死；
    ///   - 所有回调异常都被捕获，业务侧不会因为 SDK 异常而卡在等待状态。
    /// </summary>
    public class WeChatRewardedAdProvider : MonoBehaviour, IRewardedAdProvider
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        const float LoadTimeoutSeconds = 8f;
        const float ShowStartTimeoutSeconds = 8f;
        const float CloseTimeoutSeconds = 120f;
        const float RetryCooldownSeconds = 3f;
        const float ReloadDelaySeconds = 0.25f;

        enum Phase
        {
            None,
            LoadingForShow,
            Showing,
            WaitingClose,
        }

        static WeChatRewardedAdProvider instance;

        WXRewardedVideoAd ad;
        string adUnitId;
        bool initialized;
        bool loaded;
        bool loading;
        int loadRequestId;
        float loadStartTime;
        float lastLoadFailTime = -999f;
        float reloadAt;
        Phase phase = Phase.None;
        float phaseStartTime;
        Action<bool> pendingCallback;
        string pendingPlacement;

        /// <summary>创建（或复用已存在的）微信激励视频 Provider；adUnitId 来自 ConstConfig.rewardedAdUnitId。</summary>
        public static WeChatRewardedAdProvider Create(string unitId)
        {
            if (instance != null)
            {
                if (string.IsNullOrEmpty(instance.adUnitId) && !string.IsNullOrEmpty(unitId))
                {
                    instance.adUnitId = unitId.Trim();
                    instance.InitAd();
                }

                return instance;
            }

            var go = new GameObject("WeChatRewardedAdProvider");
            DontDestroyOnLoad(go);
            var provider = go.AddComponent<WeChatRewardedAdProvider>();
            provider.adUnitId = string.IsNullOrEmpty(unitId) ? string.Empty : unitId.Trim();
            instance = provider;
            provider.InitAd();
            return provider;
        }

        void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        void InitAd()
        {
            if (initialized)
            {
                return;
            }

            if (string.IsNullOrEmpty(adUnitId))
            {
                Debug.LogWarning("[WeChatAd] rewardedAdUnitId 为空，真实激励视频不可用。请先在 Excel/ConstConfig.xlsx 中填写 rewardedAdUnitId。");
                return;
            }

            try
            {
                ad = WX.CreateRewardedVideoAd(new WXCreateRewardedVideoAdParam
                {
                    adUnitId = adUnitId,
                    multiton = false,
                });

                if (ad == null)
                {
                    Debug.LogWarning("[WeChatAd] 创建激励视频广告失败：ad == null");
                    return;
                }

                ad.OnClose(OnAdClose);
                ad.OnError(OnAdError);
                initialized = true;
                // 启动后立刻预加载，玩家死亡/点道具时大概率已经就绪。
                StartBackgroundLoad();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WeChatAd] 创建激励视频广告异常：" + e.Message);
                ad = null;
                initialized = false;
            }
        }

        public bool IsReady(string placement)
        {
            if (ad == null || phase != Phase.None)
            {
                return false;
            }

            // 还没加载好时顺手补一次后台加载（失败过会遵守冷却时间）。
            if (!loaded && !loading)
            {
                StartBackgroundLoad();
            }

            return loaded && !loading && phase == Phase.None;
        }

        public void Show(string placement, Action<bool> onComplete)
        {
            if (onComplete == null)
            {
                return;
            }

            if (ad == null || phase != Phase.None)
            {
                // 未初始化 / 已有请求进行中：直接失败，不进入等待状态。
                SafeInvoke(onComplete, false);
                return;
            }

            pendingCallback = onComplete;
            pendingPlacement = placement;

            if (loaded)
            {
                phase = Phase.Showing;
                phaseStartTime = Time.unscaledTime;
                BeginShow();
                return;
            }

            phase = Phase.LoadingForShow;
            phaseStartTime = Time.unscaledTime;
            if (!loading)
            {
                if (!StartLoad())
                {
                    Finish(false, "广告加载失败");
                }
            }
            // 如果后台加载已经在进行，等待它的回调；Update 里统一做加载超时保护。
        }

        void StartBackgroundLoad()
        {
            if (ad == null || loaded || loading || phase != Phase.None)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now < reloadAt || now - lastLoadFailTime < RetryCooldownSeconds)
            {
                return;
            }

            StartLoad();
        }

        bool StartLoad()
        {
            if (ad == null)
            {
                return false;
            }

            loading = true;
            loaded = false;
            loadStartTime = Time.unscaledTime;
            int requestId = ++loadRequestId;

            try
            {
                ad.Load(
                    res => OnLoadSuccess(requestId),
                    err => OnLoadFail(requestId));
                return true;
            }
            catch (Exception e)
            {
                loading = false;
                lastLoadFailTime = Time.unscaledTime;
                reloadAt = Time.unscaledTime + RetryCooldownSeconds;
                Debug.LogWarning("[WeChatAd] 加载激励视频广告异常：" + e.Message);
                return false;
            }
        }

        void OnLoadSuccess(int requestId)
        {
            if (requestId != loadRequestId)
            {
                return;
            }

            loading = false;
            loaded = true;

            if (phase == Phase.LoadingForShow)
            {
                // 玩家等待的加载完成了：立刻展示。
                phase = Phase.Showing;
                phaseStartTime = Time.unscaledTime;
                BeginShow();
            }
        }

        void OnLoadFail(int requestId)
        {
            if (requestId != loadRequestId)
            {
                return;
            }

            loading = false;
            loaded = false;
            lastLoadFailTime = Time.unscaledTime;
            reloadAt = Time.unscaledTime + RetryCooldownSeconds;

            if (phase == Phase.LoadingForShow)
            {
                Finish(false, "广告加载失败");
            }
        }

        void BeginShow()
        {
            if (ad == null || !loaded || pendingCallback == null)
            {
                Finish(false, "广告未就绪");
                return;
            }

            try
            {
                // Show 的成功回调只代表“广告成功展示”，是否发奖励要等 OnClose 的 isEnded。
                ad.Show(
                    res =>
                    {
                        if (phase == Phase.Showing)
                        {
                            phase = Phase.WaitingClose;
                            phaseStartTime = Time.unscaledTime;
                        }
                    },
                    err =>
                    {
                        if (phase == Phase.Showing || phase == Phase.WaitingClose)
                        {
                            Finish(false, "广告展示失败");
                        }
                    });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[WeChatAd] 展示激励视频广告异常：" + e.Message);
                Finish(false, "广告展示异常");
            }
        }

        void OnAdClose(WXRewardedVideoAdOnCloseResponse res)
        {
            bool ended = res != null && res.isEnded;
            if (phase == Phase.Showing || phase == Phase.WaitingClose)
            {
                Finish(ended, ended ? "完整观看" : "中途退出");
            }
            else
            {
                // 没有进行中的请求也收到了关闭事件：只重置状态并准备下一次加载。
                loaded = false;
                loading = false;
                loadRequestId++;
                reloadAt = Time.unscaledTime + ReloadDelaySeconds;
            }
        }

        void OnAdError(WXADErrorResponse err)
        {
            if (phase == Phase.LoadingForShow || phase == Phase.Showing || phase == Phase.WaitingClose)
            {
                Finish(false, "广告出错");
                return;
            }

            // 后台加载期间的错误：标记失败，等待冷却后自动重试。
            loading = false;
            loaded = false;
            loadRequestId++;
            lastLoadFailTime = Time.unscaledTime;
            reloadAt = Time.unscaledTime + RetryCooldownSeconds;
        }

        void Finish(bool success, string reason)
        {
            Action<bool> callback = pendingCallback;
            string placement = pendingPlacement;
            pendingCallback = null;
            pendingPlacement = null;

            // 先彻底复位状态，再回调业务：即使业务回调里马上又发起下一次请求也不会冲突。
            phase = Phase.None;
            loaded = false;
            loading = false;
            loadRequestId++;
            reloadAt = Time.unscaledTime + ReloadDelaySeconds;

            if (callback != null)
            {
                Debug.Log("[WeChatAd] 激励视频结束，placement=" + placement + "，success=" + success + "，reason=" + reason);
            }

            SafeInvoke(callback, success);
        }

        static void SafeInvoke(Action<bool> callback, bool success)
        {
            if (callback == null)
            {
                return;
            }

            try
            {
                callback(success);
            }
            catch (Exception e)
            {
                Debug.LogError("[WeChatAd] 广告回调执行异常：" + e);
            }
        }

        void Update()
        {
            float now = Time.unscaledTime;

            if (phase == Phase.LoadingForShow)
            {
                if (!loading)
                {
                    Finish(false, "广告加载失败");
                }
                else if (now - loadStartTime > LoadTimeoutSeconds)
                {
                    Finish(false, "广告加载超时");
                }
            }
            else if (phase == Phase.Showing)
            {
                if (now - phaseStartTime > ShowStartTimeoutSeconds)
                {
                    Finish(false, "广告展示超时");
                }
            }
            else if (phase == Phase.WaitingClose)
            {
                if (now - phaseStartTime > CloseTimeoutSeconds)
                {
                    Finish(false, "广告播放超时");
                }
            }

            // 每次结束后延迟一点时间自动重新加载，方便下一次直接可用。
            if (phase == Phase.None && ad != null && !loaded && !loading && now >= reloadAt
                && now - lastLoadFailTime >= RetryCooldownSeconds)
            {
                StartLoad();
            }
        }
#else
        // 编辑器 / 非微信平台没有微信小游戏广告 SDK：真实广告不可用（adEnabled=false 时走模拟广告）。
        public static WeChatRewardedAdProvider Create(string unitId)
        {
            return null;
        }

        public bool IsReady(string placement)
        {
            return false;
        }

        public void Show(string placement, Action<bool> onComplete)
        {
            if (onComplete != null)
            {
                onComplete(false);
            }
        }
#endif
    }
}
