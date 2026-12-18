using UnityEngine;

namespace GoldJump
{
    /// <summary>道具格收到道具时弹一下（放大再回弹），使用不受 timeScale 影响的时间，播完自行移除。</summary>
    public class PunchScaleAction : MonoBehaviour
    {
        const float Duration = 0.3f;
        const float Amount = 0.16f;
        float elapsed;

        public static void Play(Transform target)
        {
            if (target == null)
            {
                return;
            }

            var existing = target.GetComponent<PunchScaleAction>();
            if (existing != null)
            {
                existing.elapsed = 0f;
                return;
            }

            target.gameObject.AddComponent<PunchScaleAction>();
        }

        /// <summary>立即停止并恢复原尺寸。</summary>
        public static void Stop(Transform target)
        {
            if (target == null)
            {
                return;
            }

            var existing = target.GetComponent<PunchScaleAction>();
            if (existing != null)
            {
                Destroy(existing);
            }

            target.localScale = Vector3.one;
        }

        void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(elapsed / Duration);
            transform.localScale = Vector3.one * (1f + Amount * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.5f));
            if (k >= 1f)
            {
                transform.localScale = Vector3.one;
                Destroy(this);
            }
        }
    }
}
