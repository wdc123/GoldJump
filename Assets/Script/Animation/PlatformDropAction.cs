using System;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 台子从天而降动作（代码驱动兜底版）：下一个台子出现时，整块台子从画面上方加速落下，落水瞬间触发回调
    /// （由调用方播放水波冲击 / 水花），之后台子停在原位保持静止，不再回弹或晃动，播完自行移除。
    /// 默认配置下台子下落使用动画文件 Animator/PlatformDrop.anim（关键帧事件 OnDropImpact 调用 PlatformView.OnDropImpact），
    /// 只有改了下落高度 / 时长配置或缺少动画资源时才使用本脚本。
    /// </summary>
    public class PlatformDropAction : MonoBehaviour
    {
        Transform dropOffset;
        Transform visual;
        Vector3 finalPosition;
        Vector3 baseScale;
        float dropHeight;
        float duration;
        float elapsed;
        bool impacted;
        Action onImpact;

        public static PlatformDropAction Play(GameObject host, Transform dropOffset, Transform visual, float dropHeight,
            float duration, Action onImpact)
        {
            var action = host.AddComponent<PlatformDropAction>();
            action.dropOffset = dropOffset;
            action.visual = visual;
            action.finalPosition = dropOffset.position;
            action.baseScale = visual.localScale;
            action.dropHeight = Mathf.Max(0f, dropHeight);
            action.duration = Mathf.Max(0.05f, duration);
            action.onImpact = onImpact;
            action.ApplyFall(0f);
            return action;
        }

        void Update()
        {
            Tick(Time.deltaTime);
        }

        void Tick(float dt)
        {
            if (dropOffset == null)
            {
                Destroy(this);
                return;
            }

            if (impacted)
            {
                return;
            }

            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / duration);
            ApplyFall(t * t); // 重力加速下落：位移与时间平方成正比
            if (t >= 1f)
            {
                impacted = true;
                dropOffset.position = finalPosition;
                if (visual != null)
                {
                    visual.localScale = baseScale;
                }

                Action callback = onImpact;
                onImpact = null;
                if (callback != null)
                {
                    callback();
                }

                Destroy(this);
            }
        }

        void ApplyFall(float fall01)
        {
            dropOffset.position = finalPosition + Vector3.up * (dropHeight * (1f - fall01));
        }
    }
}
