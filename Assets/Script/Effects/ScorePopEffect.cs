using UnityEngine;
using UnityEngine.UI;

namespace GoldJump
{
    /// <summary>
    /// 加分飘字：落地加分时在棋子头顶飘出“+N”，向上飘起后淡出，播完自行销毁。
    /// 跳到中心时按连击数取 ComboStyle 的颜色（绿、蓝、紫、金、橙、红），连击越高字越大、弹出越有力、飘得越高；
    /// 没跳到中心为白色字。文字跟随一个固定的世界坐标点（落地时的头顶），镜头移动时不会和棋子错开。
    /// </summary>
    public class ScorePopEffect : MonoBehaviour
    {
        const float PopTime = 0.15f;
        const float HoldTime = 0.35f;
        const float FadeTime = 0.5f;
        const float Rise = 110f;

        static readonly Color NormalColor = Color.white;
        static readonly Color NormalOutline = new Color(0.12f, 0.20f, 0.28f, 0.85f);

        RectTransform canvasRoot;
        RectTransform rect;
        CanvasGroup group;
        Camera worldCamera;
        Camera uiCamera;
        Vector3 worldAnchor;
        float rise;
        float popScale;
        float elapsed;

        /// <param name="canvasRoot">画布根节点</param>
        /// <param name="worldCamera">游戏相机</param>
        /// <param name="worldAnchor">世界坐标：棋子头顶</param>
        /// <param name="gain">本次加分</param>
        /// <param name="combo">本次落地后的连击数：0 表示没跳到中心（白字），≥1 按连击档位着色</param>
        /// <param name="comboMax">连击上限（ConstConfig.comboMaxLimit），决定效果强度</param>
        public static ScorePopEffect Spawn(RectTransform canvasRoot, Camera worldCamera, Vector3 worldAnchor, int gain,
            int combo, int comboMax)
        {
            bool center = combo > 0;
            float strength = center ? ComboStyle.Strength(combo, comboMax) : 0f;
            int fontSize = center ? Mathf.RoundToInt(Mathf.Lerp(62f, 92f, strength)) : 54;
            Text label = UiFactory.Label(canvasRoot, "ScorePop", "+" + gain, fontSize,
                center ? ComboStyle.ColorOf(combo) : NormalColor);
            UiFactory.SetAnchor(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(400f, 90f));
            label.fontStyle = FontStyle.Bold;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.raycastTarget = false;
            UiFactory.AddOutline(label, center ? ComboStyle.OutlineOf(combo) : NormalOutline,
                center ? Mathf.Lerp(3f, 5f, strength) : 3f);

            var effect = label.gameObject.AddComponent<ScorePopEffect>();
            effect.canvasRoot = canvasRoot;
            effect.rect = label.rectTransform;
            effect.group = label.gameObject.AddComponent<CanvasGroup>();
            effect.group.blocksRaycasts = false;
            effect.worldCamera = worldCamera;
            Canvas canvas = canvasRoot.GetComponentInParent<Canvas>();
            effect.uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            effect.worldAnchor = worldAnchor;
            effect.rise = Rise * (1f + 0.5f * strength);
            effect.popScale = 1f + 0.35f * strength;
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

            rect.anchoredPosition = local + Vector2.up * (rise * Ease.OutCubic(Mathf.Clamp01(elapsed / total)));
            // 弹出：先冲到 popScale 再回落到 1，连击越高冲得越大。
            float pop = Ease.OutBack(Mathf.Clamp01(elapsed / PopTime));
            float settle = Mathf.Clamp01((elapsed - PopTime) / HoldTime);
            rect.localScale = Vector3.one * (pop * Mathf.Lerp(popScale, 1f, Ease.OutCubic(settle)));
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
