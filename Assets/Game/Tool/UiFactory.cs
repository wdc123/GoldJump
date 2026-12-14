using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GoldJump
{
    /// <summary>运行时搭建 UGUI 的小工具集，避免场景里手动拖引用。</summary>
    public static class UiFactory
    {
        static Font _font;
        static Sprite _rounded;

        public static Font Font
        {
            get
            {
                if (_font == null)
                {
                    _font = CreateFont();
                }

                return _font;
            }
        }

        public static Sprite RoundedSprite
        {
            get
            {
                if (_rounded == null)
                {
                    _rounded = CreateRoundedSprite();
                }

                return _rounded;
            }
        }

        public static GameObject CreateCanvas(string name)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = false;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                UnityEngine.Object.DontDestroyOnLoad(eventSystem);
            }

            return go;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            return rect;
        }

        public static void Stretch(RectTransform rect, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        public static void SetAnchor(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        public static Image Panel(Transform parent, string name, Vector2 size, Vector2 anchor, Vector2 pivot,
            Vector2 anchoredPosition, Color color, bool rounded = true)
        {
            var rect = CreateRect(name, parent);
            SetAnchor(rect, anchor, pivot, anchoredPosition, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            if (rounded)
            {
                image.sprite = RoundedSprite;
                image.type = Image.Type.Sliced;
            }

            return image;
        }

        public static Image FullScreen(Transform parent, string name, Color color)
        {
            var rect = CreateRect(name, parent);
            Stretch(rect);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return image;
        }

        public static Text Label(Transform parent, string name, string text, int fontSize, Color color,
            TextAnchor alignment = TextAnchor.MiddleCenter, bool shadow = false)
        {
            var rect = CreateRect(name, parent);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.fontSize = fontSize;
            label.text = text;
            label.color = color;
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = true;
            label.raycastTarget = false;
            label.lineSpacing = 1.05f;

            if (shadow)
            {
                var effect = rect.gameObject.AddComponent<Shadow>();
                effect.effectColor = new Color(0f, 0f, 0f, 0.55f);
                effect.effectDistance = new Vector2(2f, -2f);
            }

            return label;
        }

        public static Button CreateButton(Transform parent, string name, string labelText, Vector2 size,
            Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition, Color background, Action onClick,
            int fontSize = 40)
        {
            Image image = Panel(parent, name, size, anchor, pivot, anchoredPosition, background, true);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 1f, 1f, 0.88f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            Text label = Label(image.transform, "Label", labelText, fontSize, Color.white, TextAnchor.MiddleCenter, true);
            Stretch(label.rectTransform, 18f, 18f, 8f, 8f);
            return button;
        }

        public static void AddOutline(Text text, Color color, float distance = 2f)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
        }

        static Font CreateFont()
        {
            string[] preferred =
            {
                "Microsoft YaHei", "Microsoft YaHei UI", "微软雅黑",
                "PingFang SC", "Heiti SC", "Hiragino Sans GB",
                "Noto Sans CJK SC", "Source Han Sans CN", "SimHei", "宋体", "Arial Unicode MS",
            };

            try
            {
                string[] installed = Font.GetOSInstalledFontNames();
                if (installed != null)
                {
                    for (int i = 0; i < preferred.Length; i++)
                    {
                        for (int j = 0; j < installed.Length; j++)
                        {
                            if (string.Equals(installed[j], preferred[i], StringComparison.OrdinalIgnoreCase))
                            {
                                return Font.CreateDynamicFontFromOSFont(preferred[i], 42);
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UI] 读取系统字体失败，使用内置字体：" + e.Message);
            }

            Font fallback = null;
            try
            {
                fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            catch
            {
                // ignored
            }

            if (fallback == null)
            {
                try
                {
                    fallback = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                catch
                {
                    // ignored
                }
            }

            return fallback;
        }

        static Sprite CreateRoundedSprite()
        {
            const int size = 64;
            const int radius = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "Generated_UI_Rounded";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Max(radius - x, x - (size - 1 - radius)), 0f);
                    float dy = Mathf.Max(Mathf.Max(radius - y, y - (size - 1 - radius)), 0f);
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var border = new Vector4(radius + 1, radius + 1, radius + 1, radius + 1);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
