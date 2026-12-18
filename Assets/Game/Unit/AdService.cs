using System;
using System.Collections;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 激励视频广告中间层。
    /// 微信小游戏真实接入时实现 IRewardedAdProvider 并赋给 AdService.Provider 即可，
    /// 游戏逻辑只依赖 IsReady / ShowRewarded 两个接口。
    /// </summary>
    public interface IRewardedAdProvider
    {
        bool IsReady(string placement);
        void Show(string placement, Action<bool> onComplete);
    }

    public class AdService : MonoBehaviour
    {
        public static IRewardedAdProvider Provider;

        GlobalConfig config;
        GameUI ui;
        bool running;

        public void Init(GlobalConfig globalConfig, GameUI gameUi)
        {
            config = globalConfig;
            ui = gameUi;
        }

        /// <summary>GlobalConfig.adEnabled：关闭时不播放广告，所有奖励直接发放。</summary>
        public bool Enabled
        {
            get { return config == null || config.adEnabled; }
        }

        public bool IsReady(string placement)
        {
            if (!Enabled)
            {
                return true;
            }

            if (Provider != null)
            {
                return Provider.IsReady(placement);
            }

            return !running;
        }

        public void ShowRewarded(string placement, Action<bool> onComplete)
        {
            if (!Enabled)
            {
                // 广告关闭：视为已完整观看，直接发放奖励。
                if (onComplete != null)
                {
                    onComplete(true);
                }

                return;
            }

            if (running)
            {
                if (onComplete != null)
                {
                    onComplete(false);
                }

                return;
            }

            if (Provider != null)
            {
                if (!Provider.IsReady(placement))
                {
                    if (onComplete != null)
                    {
                        onComplete(false);
                    }

                    return;
                }

                running = true;
                bool invoked = false;
                Provider.Show(placement, success =>
                {
                    if (invoked)
                    {
                        return;
                    }

                    invoked = true;
                    running = false;
                    if (onComplete != null)
                    {
                        onComplete(success);
                    }
                });
                return;
            }

            StartCoroutine(SimulateAd(placement, onComplete));
        }

        IEnumerator SimulateAd(string placement, Action<bool> onComplete)
        {
            running = true;
            const string title = "激励视频";
            string subtitle = placement == "revive" ? "观看完整广告后复活" : "观看完整广告后使用道具";
            ui.ShowAd(title, subtitle + "\n（当前为模拟广告，真实广告播放完成才发放奖励）");

            float duration = Mathf.Max(0.3f, config != null ? config.adSimulateSeconds : 1.6f);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                ui.SetAdProgress(Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            bool success = config == null || !config.adSimulateFail;
            ui.HideAd();
            running = false;
            Debug.Log("[Ad] 模拟激励视频结束，placement=" + placement + "，success=" + success);

            if (onComplete != null)
            {
                onComplete(success);
            }
        }
    }
}
