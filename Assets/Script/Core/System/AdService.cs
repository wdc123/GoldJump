using System;
using System.Collections;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 激励视频广告提供方接口。真实广告（微信小游戏）实现它并赋给 <see cref="AdService.Provider"/>。
    /// Show 只允许在 IsReady 返回 true 后调用；回调 onComplete 必须且只会回调一次：
    /// 完整观看传 true，加载失败 / 播放失败 / 中途关闭 / 超时等一切异常情况传 false。
    /// </summary>
    public interface IRewardedAdProvider
    {
        bool IsReady(string placement);
        void Show(string placement, Action<bool> onComplete);
    }

    /// <summary>
    /// 激励视频广告中间层（游戏逻辑只依赖 IsReady / ShowRewarded）：
    ///   - ConstConfig.adEnabled = false：走模拟广告流程（倒计时进度条，完整看完才发奖励；adSimulateFail 可模拟失败）；
    ///   - ConstConfig.adEnabled = true ：走真实广告流程（AdService.Provider，微信小游戏下由 WeChatPlatform 注册
    ///     WeChatRewardedAdProvider）；Provider 未注册 / 未就绪 / 抛异常 / 回调丢失超时，一律回调 false，绝不发奖励也不卡死。
    /// 同一时间只允许一个广告请求；每次请求回调保证只触发一次。
    /// </summary>
    public class AdService : MonoBehaviour
    {
        /// <summary>真实广告兜底超时（秒）：Provider 自身也有加载/展示/关闭超时，这里再兜一层，避免任何情况下 running 卡死。</summary>
        const float RealAdHardTimeoutSeconds = 110f;

        public static IRewardedAdProvider Provider;

        ConstConfig config;
        GameUI ui;
        bool running;

        // 真实广告进行中的请求信息（用于兜底超时和保证回调只触发一次）。
        Action<bool> pendingCallback;
        float pendingStartTime;
        string pendingPlacement;

        public void Init(ConstConfig constConfig, GameUI gameUi)
        {
            config = constConfig;
            ui = gameUi;
        }

        /// <summary>是否使用真实激励视频广告：ConstConfig.adEnabled = true 时走真实广告，false 时走模拟广告。</summary>
        public bool Enabled
        {
            get { return config.adEnabled; }
        }

        /// <summary>当前是否处于真实广告模式（adEnabled = true）。</summary>
        public bool UseRealAd
        {
            get { return Enabled; }
        }

        public bool IsReady(string placement)
        {
            if (running)
            {
                return false;
            }

            if (!Enabled)
            {
                // 模拟广告流程：只要当前没有正在播放的模拟广告就可用。
                return true;
            }

            if (Provider == null)
            {
                return false;
            }

            try
            {
                return Provider.IsReady(placement);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Ad] 检查真实广告就绪状态异常：" + e.Message);
                return false;
            }
        }

        public void ShowRewarded(string placement, Action<bool> onComplete)
        {
            if (running)
            {
                Debug.LogWarning("[Ad] 已有广告正在播放，忽略重复请求：" + placement);
                InvokeCallback(onComplete, false);
                return;
            }

            // adEnabled = false：模拟广告流程（同样需要完整看完模拟广告才发奖励）。
            if (!Enabled)
            {
                StartCoroutine(SimulateAd(placement, onComplete));
                return;
            }

            // adEnabled = true：真实激励视频广告流程。
            if (Provider == null)
            {
                Debug.LogWarning("[Ad] adEnabled=true 但未注册真实广告 Provider（微信小游戏外无法播放真实广告），本次不发放奖励。");
                InvokeCallback(onComplete, false);
                return;
            }

            bool ready;
            try
            {
                ready = Provider.IsReady(placement);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Ad] 真实广告 IsReady 异常：" + e.Message);
                ready = false;
            }

            if (!ready)
            {
                Debug.LogWarning("[Ad] 真实广告未就绪，本次不发放奖励：placement=" + placement);
                InvokeCallback(onComplete, false);
                return;
            }

            running = true;
            pendingCallback = onComplete;
            pendingStartTime = Time.unscaledTime;
            pendingPlacement = placement;

            try
            {
                Provider.Show(placement, success => CompleteRealAd(success, success ? "完整观看" : "未完整观看或播放失败"));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Ad] 真实广告 Show 异常：" + e.Message);
                CompleteRealAd(false, "广告异常");
            }
        }

        void Update()
        {
            // 真实广告兜底：Provider 回调丢失时也不能让 running 永远为 true。
            if (!running || !Enabled || pendingCallback == null)
            {
                return;
            }

            if (Time.unscaledTime - pendingStartTime > RealAdHardTimeoutSeconds)
            {
                Debug.LogWarning("[Ad] 真实广告超过兜底时间仍未回调，按失败处理：placement=" + pendingPlacement);
                CompleteRealAd(false, "超时");
            }
        }

        void CompleteRealAd(bool success, string reason)
        {
            if (pendingCallback == null)
            {
                // 已经结束（超时兜底 / 重复回调），直接忽略。
                return;
            }

            Action<bool> callback = pendingCallback;
            string placement = pendingPlacement;
            pendingCallback = null;
            pendingPlacement = null;
            running = false;

            Debug.Log("[Ad] 真实激励视频结束，placement=" + placement + "，success=" + success + "，reason=" + reason);
            // 先恢复内部状态再回调业务：业务回调里即使再次发起广告或抛异常，也不会把状态卡死。
            InvokeCallback(callback, success);
        }

        IEnumerator SimulateAd(string placement, Action<bool> onComplete)
        {
            running = true;
            const string title = "激励视频";
            string subtitle = placement == "revive" ? "观看完整广告后复活" : "观看完整广告后使用道具";
            if (ui != null)
            {
                ui.ShowAd(title, subtitle + "\n（当前为模拟广告，真实广告播放完成才发放奖励）");
            }

            float duration = Mathf.Max(0.05f, config.adSimulateSeconds);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (ui != null)
                {
                    ui.SetAdProgress(Mathf.Clamp01(elapsed / duration));
                }
                yield return null;
            }

            bool success = !config.adSimulateFail;
            if (ui != null)
            {
                ui.HideAd();
            }
            running = false;
            Debug.Log("[Ad] 模拟激励视频结束，placement=" + placement + "，success=" + success);
            InvokeCallback(onComplete, success);
        }

        static void InvokeCallback(Action<bool> callback, bool success)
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
                Debug.LogError("[Ad] 广告奖励回调执行异常：" + e);
            }
        }
    }
}
