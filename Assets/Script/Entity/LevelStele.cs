using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 关首石碑：立在起点沙岸上、关首河岸台右侧（Sticker/stele），碑身正面的方框里竖排刻着本关名字（BarrierConfig.Name）。
    /// 挂在 SceneLand 的地形画布（正对相机的屏幕平面）下，和陆地一起渲染；字用游戏字体（UiFactory.Font）的 TextMesh，
    /// 金黄色的字 + 右下方一层深褐色阴影，像描金的刻字。字在方框里水平、竖直都居中。
    /// </summary>
    public class LevelStele : MonoBehaviour
    {
        /// <summary>石碑整体高度（世界单位）。</summary>
        const float SteleHeight = 1.8f;
        /// <summary>石碑画在陆地（6）和台子水上部分（30）之上、棋子（35）之下。</summary>
        const int SortingOrder = 31;

        // ---- stele.png（2048×2048）实测，像素从左上角起算 ----
        /// <summary>不透明内容的高度（第 172 ~ 1360 行）。</summary>
        const float ArtHeightPx = 1188f;
        /// <summary>立地点：底座中心（第 1030 列、第 1150 行），这一点放在沙岸上。</summary>
        const float GroundX = 1030f;
        const float GroundY = 1150f;
        /// <summary>碑身正面刻字方框（内框平面）的中心和大小：第 950~1145 列、第 490~970 行。</summary>
        const float PanelCenterX = 1045f;
        const float PanelCenterY = 730f;
        const float PanelWidthPx = 185f;
        const float PanelHeightPx = 460f;
        const float ArtSizePx = 2048f;
        /// <summary>不透明内容的左右边界（第 686 ~ 1496 列）和顶边（第 172 行）。</summary>
        const float ArtLeftPx = 686f;
        const float ArtRightPx = 1496f;
        const float ArtTopPx = 172f;

        /// <summary>石碑相对立地点（底座中心）向左 / 向右 / 向上的范围（世界单位），SceneLand 用来把石碑放进开场画面。</summary>
        public const float LeftExtent = (GroundX - ArtLeftPx) / ArtHeightPx * SteleHeight;
        public const float RightExtent = (ArtRightPx - GroundX) / ArtHeightPx * SteleHeight;
        public const float TopExtent = (GroundY - ArtTopPx) / ArtHeightPx * SteleHeight;

        /// <summary>金黄色的字，右下方一层深褐色阴影，看起来像描金的刻字。</summary>
        static readonly Color CarveColor = new Color(1f, 0.82f, 0.22f, 1f);
        static readonly Color HighlightColor = new Color(0.32f, 0.22f, 0.08f, 0.7f);

        TextMesh carve;
        TextMesh highlight;
        float panelWidth;
        float panelHeight;
        bool fitted;
        bool centered;
        Vector3 panelCenter;
        Vector3 shadowOffset;

        /// <summary>
        /// 在地形画布 canvas 下的 (x, groundY) 处（底座中心）立一块石碑，正面刻 levelName。
        /// 资源缺失时返回 null。
        /// </summary>
        public static LevelStele Create(Transform canvas, float x, float groundY, string levelName)
        {
            AssetLibrary library = AssetLibrary.Instance;
            Sprite art = library != null ? library.stele : null;
            if (canvas == null || art == null)
            {
                return null;
            }

            Texture2D texture = art.texture;
            float scale = texture.height / ArtSizePx; // 导入时可能被缩小，按实际纹理尺寸换算像素坐标
            float ppu = ArtHeightPx * scale / SteleHeight;
            var pivot = new Vector2(GroundX / ArtSizePx, 1f - GroundY / ArtSizePx);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), pivot, ppu, 0, SpriteMeshType.Tight);

            var go = new GameObject("LevelStele");
            go.transform.SetParent(canvas, false);
            go.transform.localPosition = new Vector3(x, groundY, 0f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = SortingOrder;

            var stele = go.AddComponent<LevelStele>();
            stele.BuildText(levelName, ppu / scale);
            return stele;
        }

        void BuildText(string levelName, float artPixelsPerUnit)
        {
            if (string.IsNullOrEmpty(levelName))
            {
                return;
            }

            Font font = UiFactory.Font;
            if (font == null)
            {
                return;
            }

            panelWidth = PanelWidthPx / artPixelsPerUnit;
            panelHeight = PanelHeightPx / artPixelsPerUnit;
            var center = new Vector3((PanelCenterX - GroundX) / artPixelsPerUnit, (GroundY - PanelCenterY) / artPixelsPerUnit, 0f);

            // 竖排：每个字一行。
            string vertical = string.Join("\n", ToChars(levelName.Trim()));
            float offset = panelWidth * 0.03f;
            panelCenter = center;
            shadowOffset = new Vector3(offset, -offset, 0f);
            highlight = CreateText("NameHighlight", vertical, font, center + new Vector3(offset, -offset, 0f), HighlightColor, SortingOrder + 1);
            carve = CreateText("Name", vertical, font, center, CarveColor, SortingOrder + 2);
        }

        static string[] ToChars(string text)
        {
            var list = new System.Collections.Generic.List<string>();
            var e = System.Globalization.StringInfo.GetTextElementEnumerator(text);
            while (e.MoveNext())
            {
                list.Add((string)e.Current);
            }

            return list.ToArray();
        }

        TextMesh CreateText(string name, string text, Font font, Vector3 localPosition, Color color, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            var mesh = go.AddComponent<TextMesh>();
            mesh.font = font;
            mesh.fontSize = 64;
            mesh.fontStyle = FontStyle.Bold;
            mesh.characterSize = 0.02f;
            mesh.lineSpacing = 0.95f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = color;
            mesh.text = text;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            renderer.sortingOrder = sortingOrder;
            return mesh;
        }

        /// <summary>文字网格生成后：第一帧按实际大小缩放到刻字方框内（不超过方框宽 80%、高 88%），下一帧按包围盒居中。</summary>
        void LateUpdate()
        {
            if (carve == null || centered)
            {
                return;
            }

            if (fitted)
            {
                // 字体的上下留白不对称，MiddleCenter 锚点不一定在字形正中：按实际网格包围盒再把字挪到方框中心。
                Bounds local = carve.GetComponent<MeshRenderer>().localBounds;
                Vector3 shift = new Vector3(local.center.x, local.center.y, 0f);
                carve.transform.localPosition = panelCenter - shift;
                if (highlight != null)
                {
                    highlight.transform.localPosition = panelCenter - shift + shadowOffset;
                }

                centered = true;
                return;
            }

            Vector3 size = carve.GetComponent<MeshRenderer>().localBounds.size;
            float w = Mathf.Abs(size.x);
            float h = Mathf.Abs(size.y);
            if (w < 1e-4f || h < 1e-4f)
            {
                return;
            }

            float k = Mathf.Min(panelWidth * 0.8f / w, panelHeight * 0.88f / h);
            carve.characterSize *= k;
            if (highlight != null)
            {
                highlight.characterSize *= k;
            }

            fitted = true;
        }
    }
}
