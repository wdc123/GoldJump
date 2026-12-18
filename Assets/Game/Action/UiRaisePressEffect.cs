using UnityEngine;
using UnityEngine.EventSystems;

namespace GoldJump
{
    /// <summary>
    /// UI 按钮按压凸起效果：手指按下时按钮平滑放大并向上抬起，松开后回落恢复原状。
    /// 挂在 Button 同一个物体上，不影响 Button 自身的点击回调。
    /// </summary>
    public class UiRaisePressEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        RectTransform rect;
        Vector3 baseScale = Vector3.one;
        Vector2 basePosition;
        float pressedScale = 1.08f;
        float raiseDistance = 14f;
        float amount;
        bool pressed;

        public static UiRaisePressEffect Attach(GameObject target, float pressedScale, float raiseDistance)
        {
            var effect = target.AddComponent<UiRaisePressEffect>();
            effect.rect = target.transform as RectTransform;
            effect.pressedScale = pressedScale;
            effect.raiseDistance = raiseDistance;
            if (effect.rect != null)
            {
                effect.baseScale = effect.rect.localScale;
                effect.basePosition = effect.rect.anchoredPosition;
            }

            return effect;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            pressed = false;
        }

        void OnDisable()
        {
            pressed = false;
            amount = 0f;
            Apply();
        }

        void Update()
        {
            float target = pressed ? 1f : 0f;
            float k = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            amount = Mathf.Lerp(amount, target, k);
            Apply();
        }

        void Apply()
        {
            if (rect == null)
            {
                return;
            }

            float eased = amount * amount * (3f - 2f * amount);
            rect.localScale = baseScale * Mathf.LerpUnclamped(1f, pressedScale, eased);
            rect.anchoredPosition = basePosition + Vector2.up * (raiseDistance * eased);
        }
    }
}
