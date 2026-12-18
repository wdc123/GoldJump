using System;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 台子从天而降动作：下一个台子出现时，整块台子贴图从画面上方加速落下，落水瞬间触发回调
    /// （由调用方播放水浪冲击 / 水花，见 RiverWater.AddImpact / WaterSplashEffect），
    /// 随后带阻尼回弹和轻微压扁回正，播完后自行移除。
    /// </summary>
    public class PlatformDropAction : MonoBehaviour
    {
        const float BounceDuration = 0.38f;

        Transform visual;
        Vector3 finalPosition;
        Vector3 baseScale;
        float dropHeight;
        float duration;
        float elapsed;
        float bounceElapsed;
        bool impacted;
        Action onImpact;

        public static PlatformDropAction Play(GameObject host, Transform visual, float dropHeight, float duration,
            Action onImpact)
        {
            var action = host.AddComponent<PlatformDropAction>();
            action.visual = visual;
            action.finalPosition = visual.position;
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
            if (visual == null)
            {
                Destroy(this);
                return;
            }

            if (!impacted)
            {
                elapsed += dt;
                float t = Mathf.Clamp01(elapsed / duration);
                ApplyFall(t * t); // 重力加速下落：位移与时间平方成正比
                if (t >= 1f)
                {
                    impacted = true;
                    bounceElapsed = 0f;
                    visual.position = finalPosition;
                    Action callback = onImpact;
                    onImpact = null;
                    if (callback != null)
                    {
                        callback();
                    }
                }
            }

            if (impacted)
            {
                bounceElapsed += dt;
                float bt = Mathf.Clamp01(bounceElapsed / BounceDuration);
                if (bt >= 1f)
                {
                    visual.localScale = baseScale;
                    visual.position = finalPosition;
                    Destroy(this);
                    return;
                }

                // 落水后的阻尼回弹：先压扁再回正，同时带一点向上弹起。
                float decay = Mathf.Exp(-6.5f * bt);
                float squash = decay * Mathf.Sin(bt * Mathf.PI * 3f) * 0.09f;
                visual.localScale = new Vector3(
                    baseScale.x * (1f + squash * 0.7f),
                    baseScale.y * (1f - squash),
                    baseScale.z);
                float hop = Mathf.Abs(decay * Mathf.Sin(bt * Mathf.PI * 4f)) * 0.1f;
                visual.position = finalPosition + Vector3.up * hop;
            }
        }

        void ApplyFall(float fall01)
        {
            visual.position = finalPosition + Vector3.up * (dropHeight * (1f - fall01));
        }
    }
}
