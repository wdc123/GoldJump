using UnityEngine;
using UnityEngine.UI;

namespace GoldJump
{
    /// <summary>
    /// 加分飘字：落地加分时在棋子头顶飘出“+N”，向上飘起后淡出，播完自行销毁。
    /// 跳到中心时为金黄色字，否则为白色字。文字跟随一个固定的世界坐标点（落地时的头顶），镜头移动时不会和棋子错开。
    /// </summary>
    public class ScorePopEffect : MonoBehaviour
    {
        const float PopTime = 0.15f;
        const float HoldTime = 0.35f;
        const float FadeTime = 0.5f;
        const float Rise = 110f;

        static readonly Color CenterColor = new Color(1f, 0.80f, 0.18f, 1f);
        static readonly Color CenterOutline = new Color(0.45f, 0.24f, 0.02f, 0.95f);
        static readonly Color NormalColor = Color.white;
        static readonly Color NormalOutline = new Color(0.12f, 0.20f, 0.28f, 0.85f);

        RectTransform canvasRoot;
        RectTransform rect;
        CanvasGroup group;
        Camera worldCamera;
        Camera uiCamera;
        Vector3 worldAnchor;
        float elapsed;

        /// <param name="canvasRoot">画布根节点</param>
        /// <param name="worldCamera">游戏相机</param>
        /// <param name="worldAnchor">世界坐标：棋子头顶</param>
        /// <param name="gain">本次加分</param>
        /// <param name="center">是否跳到中心</param>
        public static ScorePopEffect Spawn(RectTransform canvasRoot, Camera worldCamera, Vector3 worldAnchor, int gain,
            bool center)
        {
            int fontSize = center ? 64 : 54;
            Text label = UiFactory.Label(canvasRoot, "ScorePop", "+" + gain, fontSize, center ? CenterColor : NormalColor);
            UiFactory.SetAnchor(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(400f, 90f));
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            UiFactory.AddOutline(label, center ? CenterOutline : NormalOutline, 3f);

            var effect = label.gameObject.AddComponent<ScorePopEffect>();
            effect.canvasRoot = canvasRoot;
            effect.rect = label.rectTransform;
            effect.group = label.gameObject.AddComponent<CanvasGroup>();
            effect.group.blocksRaycasts = false;
            effect.worldCamera = worldCamera;
            Canvas canvas = canvasRoot.GetComponentInParent<Canvas>();
            effect.uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            effect.worldAnchor = worldAnchor;
            effect.Tick(0f);
            return effect;
        }

        void Update()
        {
            Tick(Time.unscaledDeltaTime);
        }

        void Tick(float dt)
        {
            elapsed += dt;
            float total = PopTime + HoldTime + FadeTime;

            Vector2 local = Vector2.zero;
            if (worldCamera != null)
            {
                Vector3 screen = worldCamera.WorldToScreenPoint(worldAnchor);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, screen, uiCamera, out local);
            }

            rect.anchoredPosition = local + Vector2.up * (Rise * Ease.OutCubic(Mathf.Clamp01(elapsed / total)));
            rect.localScale = Vector3.one * Ease.OutBack(Mathf.Clamp01(elapsed / PopTime));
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
