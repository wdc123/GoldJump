using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 台子弹出动作：台子显示时，各部件从略小（并略扁）的尺寸以缓出曲线弹到原尺寸，播完后自行移除。
    /// </summary>
    public class PlatformPopAction : MonoBehaviour
    {
        struct Target
        {
            public Transform Transform;
            public Vector3 FinalScale;
            public Vector3 StartFactor;
        }

        /// <summary>台身的起始比例：水平方向 0.82、竖直方向 0.88。</summary>
        public static readonly Vector3 BodyStartFactor = new Vector3(0.82f, 0.88f, 0.82f);

        readonly List<Target> targets = new List<Target>();
        float duration = 0.18f;
        float elapsed;

        public static PlatformPopAction Play(GameObject host, float duration)
        {
            var action = host.AddComponent<PlatformPopAction>();
            action.duration = Mathf.Max(0.02f, duration);
            return action;
        }

        /// <summary>加入一个要弹出的部件：以它当前的缩放为最终尺寸，立即缩到起始尺寸。</summary>
        public PlatformPopAction Add(Transform part, Vector3 startFactor)
        {
            if (part == null)
            {
                return this;
            }

            var target = new Target { Transform = part, FinalScale = part.localScale, StartFactor = startFactor };
            targets.Add(target);
            part.localScale = Vector3.Scale(target.FinalScale, startFactor);
            return this;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                if (target.Transform == null)
                {
                    continue;
                }

                Vector3 factor = Vector3.Lerp(target.StartFactor, Vector3.one, eased);
                target.Transform.localScale = Vector3.Scale(target.FinalScale, factor);
            }

            if (t >= 1f)
            {
                Destroy(this);
            }
        }
    }
}
