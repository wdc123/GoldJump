using UnityEngine;
using UnityEngine.UI;

namespace GoldJump
{
    /// <summary>
    /// 获得道具时屏幕中上方飘出的文字（如“恭喜获得神秘道具”）：弹出 → 停留 → 一边上飘一边淡出，播完自行销毁。
    /// 使用不受 timeScale 影响的时间。
    /// </summary>
    public class FloatingTextEffect : MonoBehaviour
    {
        const float PopTime = 0.25f;
        const float HoldTime = 0.7f;
        const float FadeTime = 0.9f;
        const float Rise = 140f;

        RectTransform rect;
        CanvasGroup group;
        Vector2 start;
        float elapsed;

        /// <summary>anchoredY：相对画布中心的高度（设计像素）。</summary>
        public static FloatingTextEffect Spawn(RectTransform canvasRoot, string message, float anchoredY)
        {
            Text label = UiFactory.Label(canvasRoot, "GainText", message, 64, new Color(1f, 0.86f, 0.36f, 1f));
            UiFactory.SetAnchor(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, anchoredY), new Vector2(1000f, 110f));
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            UiFactory.AddOutline(label, new Color(0.45f, 0.24f, 0.02f, 0.95f), 3f);
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.3f);
            shadow.effectDistance = new Vector2(0f, -6f);

            var effect = label.gameObject.AddComponent<FloatingTextEffect>();
            effect.rect = label.rectTransform;
            effect.group = label.gameObject.AddComponent<CanvasGroup>();
            effect.group.blocksRaycasts = false;
            effect.start = effect.rect.anchoredPosition;
            effect.rect.localScale = Vector3.zero;
            return effect;
        }

        void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float total = PopTime + HoldTime + FadeTime;
            rect.localScale = Vector3.one * Ease.OutBack(Mathf.Clamp01(elapsed / PopTime));
            rect.anchoredPosition = start + Vector2.up * (Rise * Ease.OutCubic(Mathf.Clamp01(elapsed / total)));
            group.alpha = elapsed < PopTime + HoldTime
                ? 1f
                : 1f - Mathf.Clamp01((elapsed - PopTime - HoldTime) / FadeTime);

            if (elapsed >= total)
            {
                Destroy(gameObject);
            }
        }
    }
}
