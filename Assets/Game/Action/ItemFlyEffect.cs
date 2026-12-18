using System;
using UnityEngine;
using UnityEngine.UI;

namespace GoldJump
{
    /// <summary>
    /// 道具飞入道具格：图标带金色光晕从屏幕上的某点（金色台子）冒出、向上弹起、空中浮动，
    /// 再沿弧线飞进目标图标位置并缩小到图标大小，到达后回调 onArrive 并自行销毁。
    /// 全部在画布本地坐标里计算，Overlay / Camera 两种画布模式都适用；使用不受 timeScale 影响的时间。
    /// </summary>
    public class ItemFlyEffect : MonoBehaviour
    {
        const float FlyIconSize = 150f;
        const float EmergeTime = 0.42f;
        const float HoverTime = 0.38f;
        const float FlyTime = 0.55f;
        const float EmergeHeight = 230f;
        static readonly Color GlowColor = new Color(1f, 0.82f, 0.32f, 0.85f);

        RectTransform canvasRoot;
        RectTransform flyer;
        RectTransform glowRect;
        Image glow;
        RectTransform target;
        float targetScale;
        Vector3 source;
        Vector3 risen;
        Vector3 flyFrom;
        float elapsed;
        Action onArrive;

        /// <param name="canvasRoot">画布根节点</param>
        /// <param name="icon">道具图标</param>
        /// <param name="sourceScreenPoint">起点（屏幕坐标），如金色台子中心</param>
        /// <param name="target">终点（道具格里的图标）</param>
        /// <param name="targetSize">终点图标边长（设计像素）</param>
        /// <param name="onArrive">飞到后回调</param>
        public static ItemFlyEffect Spawn(RectTransform canvasRoot, Sprite icon, Vector3 sourceScreenPoint,
            RectTransform target, float targetSize, Action onArrive)
        {
            RectTransform flyer = UiFactory.CreateRect("ItemFlyer", canvasRoot);
            flyer.anchorMin = flyer.anchorMax = new Vector2(0.5f, 0.5f);
            flyer.pivot = new Vector2(0.5f, 0.5f);
            flyer.sizeDelta = new Vector2(FlyIconSize, FlyIconSize);
            flyer.SetAsLastSibling();

            RectTransform glowRect = UiFactory.CreateRect("Glow", flyer);
            UiFactory.Stretch(glowRect, -70f, -70f, -70f, -70f);
            var glow = glowRect.gameObject.AddComponent<Image>();
            glow.sprite = SpriteFactory.Glow;
            glow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, 0f);
            glow.raycastTarget = false;

            RectTransform iconRect = UiFactory.CreateRect("Icon", flyer);
            UiFactory.Stretch(iconRect);
            var image = iconRect.gameObject.AddComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;

            Canvas canvas = canvasRoot.GetComponentInParent<Canvas>();
            Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 sourceLocal;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, sourceScreenPoint, uiCamera, out sourceLocal);

            var effect = flyer.gameObject.AddComponent<ItemFlyEffect>();
            effect.canvasRoot = canvasRoot;
            effect.flyer = flyer;
            effect.glowRect = glowRect;
            effect.glow = glow;
            effect.target = target;
            effect.targetScale = targetSize / FlyIconSize;
            effect.source = sourceLocal;
            effect.risen = effect.source + Vector3.up * EmergeHeight;
            effect.onArrive = onArrive;
            flyer.localPosition = effect.source;
            flyer.localScale = Vector3.one * 0.15f;
            return effect;
        }

        void Update()
        {
            elapsed += Time.unscaledDeltaTime;

            if (elapsed < EmergeTime)
            {
                // 1. 从台子里冒出：由小变大、向上弹出。
                float k = elapsed / EmergeTime;
                flyer.localPosition = Vector3.LerpUnclamped(source, risen, Ease.OutBack(k));
                flyer.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, Ease.OutCubic(k));
                glow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, GlowColor.a * k);
                return;
            }

            if (elapsed < EmergeTime + HoverTime)
            {
                // 2. 在空中稍作停留，上下浮动、光晕呼吸。
                float k = (elapsed - EmergeTime) / HoverTime;
                flyer.localScale = Vector3.one;
                flyer.localPosition = risen + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 14f);
                glowRect.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(k * Mathf.PI * 2f));
                glow.color = GlowColor;
                flyFrom = flyer.localPosition;
                return;
            }

            if (target == null)
            {
                Destroy(gameObject);
                return;
            }

            // 3. 沿弧线飞进道具格，边飞边缩小到格子图标大小，光晕淡出。
            float f = Mathf.Clamp01((elapsed - EmergeTime - HoverTime) / FlyTime);
            float e = Ease.InOutCubic(f);
            Vector3 to = canvasRoot.InverseTransformPoint(target.position);
            Vector3 control = new Vector3(Mathf.Lerp(flyFrom.x, to.x, 0.25f) + (flyFrom.x - to.x) * 0.35f,
                Mathf.Max(flyFrom.y, to.y) + 120f, 0f);
            flyer.localPosition = Ease.Bezier(flyFrom, control, to, e);
            flyer.localScale = Vector3.one * Mathf.Lerp(1f, targetScale, e);
            flyer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(e * Mathf.PI) * 12f);
            glow.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, GlowColor.a * (1f - e));

            if (f >= 1f)
            {
                Action callback = onArrive;
                onArrive = null;
                Destroy(gameObject);
                if (callback != null)
                {
                    callback();
                }
            }
        }
    }
}
