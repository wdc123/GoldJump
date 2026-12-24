using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 小青草被吃掉：先向小羊方向微微一缩，再迅速压低、收拢到台面里，播完后隐藏草丛并自行移除。
    /// </summary>
    public class GrassEatAction : MonoBehaviour
    {
        const float Duration = 0.28f;

        Vector3 baseScale;
        float elapsed;

        public static void Play(GrassTuft grass)
        {
            if (grass == null)
            {
                return;
            }

            var action = grass.gameObject.AddComponent<GrassEatAction>();
            action.baseScale = grass.transform.localScale;
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Duration);

            // 前 30%：轻微一弹（被咬住）；之后高度快速降到 0，宽度收拢到 40%。
            float pop = t < 0.3f ? Mathf.Sin(t / 0.3f * Mathf.PI) * 0.12f : 0f;
            float shrink = t < 0.3f ? 0f : Ease.InOutCubic((t - 0.3f) / 0.7f);
            float height = (1f + pop) * (1f - shrink);
            float width = (1f - pop * 0.5f) * Mathf.Lerp(1f, 0.4f, shrink);
            transform.localScale = new Vector3(baseScale.x * width, baseScale.y * Mathf.Max(0.001f, height),
                baseScale.z * width);

            if (t >= 1f)
            {
                gameObject.SetActive(false);
                Destroy(this);
            }
        }
    }
}
