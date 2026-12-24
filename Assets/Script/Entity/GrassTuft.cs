using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GoldJump
{
    /// <summary>
    /// 台子中心的一捆小青草（实体）：若干片细长草叶，从根部深绿渐变到叶尖嫩绿。
    /// 平放在台面中心（台面高度 y=0），大小随台子的中心判定圆缩放。
    /// 小羊跳到中心时由 GrassEatAction 播放被吃掉的动画后隐藏。
    /// </summary>
    public class GrassTuft : MonoBehaviour
    {
        /// <summary>草丛半径占中心判定圆半径的比例。</summary>
        const float RadiusRatio = 1.1f;
        /// <summary>草丛高度占中心判定圆半径的比例。</summary>
        public const float HeightRatio = 2.0f;
        /// <summary>草叶数量。</summary>
        const int BladeCount = 28;
        /// <summary>排在台子贴图（0）和小羊影子（1）之后绘制，盖在台面和影子上。</summary>
        const int SortingOrder = 34;

        static readonly Color RootColor = new Color(0.16f, 0.42f, 0.14f, 1f);
        static readonly Color TipColor = new Color(0.60f, 0.88f, 0.34f, 1f);

        static Mesh sharedMesh;

        /// <summary>是否已经被吃掉。</summary>
        public bool Eaten { get; private set; }

        /// <summary>
        /// 人眼判断一丛草“在哪”时看的高度（占草高的比例）：主要看靠近台面的下半段，取下方 1/4 处。
        /// 取 0（草根对准中心）时草丛看起来偏上，取 0.5（半高对准中心）时看起来偏下。
        /// </summary>
        public const float VisualAnchorRatio = 0.25f;

        /// <summary>
        /// 草根（中心点）相对台面几何中心的偏移（单位同 centerRadius），让草丛在画面上看起来正好在台面中间：
        /// 草从台面往上长，草丛下方 1/4 处（VisualAnchorRatio）在屏幕上比草根高 a·h·cos(俯角)；
        /// 草根沿“朝向相机”的方向移动 d，在屏幕上下移 d·sin(俯角)。两者相等时该处落在台面几何中心上，
        /// 即 d = a·h / tan(俯角)，h = centerRadius × HeightRatio。几何中心在屏幕上就是台面投影的中心，三种形状通用。
        /// </summary>
        /// <param name="centerRadius">中心判定圆半径（决定草高）</param>
        /// <param name="toCameraLogical">逻辑平面里朝向相机的方向（屏幕向下）</param>
        /// <param name="cameraPitchTan">相机俯角的正切</param>
        public static Vector2 RootOffset(float centerRadius, Vector2 toCameraLogical, float cameraPitchTan)
        {
            if (centerRadius <= 0f || cameraPitchTan <= 0f || toCameraLogical.sqrMagnitude < 1e-6f)
            {
                return Vector2.zero;
            }

            return toCameraLogical.normalized * (centerRadius * HeightRatio * VisualAnchorRatio / cameraPitchTan);
        }

        /// <summary>
        /// 在 parent 下创建草丛。worldCenter 为台面中心（世界坐标，y=0），centerRadiusWorld 为中心判定圆半径。
        /// parent 可以是会移动 / 形变的节点（如台子下落动画的 Visual），草丛会跟着一起动。
        /// </summary>
        public static GrassTuft Create(Transform parent, Vector3 worldCenter, float centerRadiusWorld)
        {
            var go = new GameObject("GrassTuft");
            go.transform.SetParent(parent, false);
            go.transform.position = worldCenter + Vector3.up * 0.002f;
            go.transform.rotation = Quaternion.identity;
            Vector3 parentScale = parent.lossyScale;
            float r = centerRadiusWorld * RadiusRatio;
            float h = centerRadiusWorld * HeightRatio;
            go.transform.localScale = new Vector3(
                r / Mathf.Max(0.0001f, parentScale.x),
                h / Mathf.Max(0.0001f, parentScale.y),
                r / Mathf.Max(0.0001f, parentScale.z));

            go.AddComponent<MeshFilter>().sharedMesh = SharedMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = IsoMaterials.Grass;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = SortingOrder;

            return go.AddComponent<GrassTuft>();
        }

        /// <summary>被小羊吃掉：播放消失动画，之后隐藏。重复调用无效。</summary>
        public void Eat()
        {
            if (Eaten)
            {
                return;
            }

            Eaten = true;
            GrassEatAction.Play(this);
        }

        /// <summary>
        /// 单位草丛网格：半径 1、高度 1，根部在 y=0。每片草叶由两片交叉的细长三角形组成，
        /// 从任何角度看都不会变成一条线；草叶从中心向外微微倾斜。所有台子共用一份。
        /// </summary>
        static Mesh SharedMesh
        {
            get
            {
                if (sharedMesh == null)
                {
                    sharedMesh = BuildMesh();
                }

                return sharedMesh;
            }
        }

        static Mesh BuildMesh()
        {
            var random = new System.Random(20261219);
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();

            for (int i = 0; i < BladeCount; i++)
            {
                float angle = (float)(random.NextDouble() * Mathf.PI * 2f);
                float dist = Mathf.Sqrt((float)random.NextDouble()) * 0.45f;
                var root = new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                float height = 0.55f + (float)random.NextDouble() * 0.45f;
                float width = 0.12f + (float)random.NextDouble() * 0.08f;
                // 叶尖向外倾斜，再加一点随机扰动，看起来更自然。
                Vector3 outward = dist > 0.01f ? root.normalized : new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float lean = 0.15f + (float)random.NextDouble() * 0.3f;
                var tip = root + outward * lean + Vector3.up * height;
                Color tipColor = Color.Lerp(TipColor, RootColor, (float)random.NextDouble() * 0.25f);

                float yaw = (float)(random.NextDouble() * Mathf.PI);
                AddBlade(vertices, colors, triangles, root, tip, width, yaw, tipColor);
                AddBlade(vertices, colors, triangles, root, tip, width, yaw + Mathf.PI * 0.5f, tipColor);
            }

            var mesh = new Mesh { name = "GrassTuft" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddBlade(List<Vector3> vertices, List<Color> colors, List<int> triangles,
            Vector3 root, Vector3 tip, float width, float yaw, Color tipColor)
        {
            var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * (width * 0.5f);
            int index = vertices.Count;
            vertices.Add(root - side);
            vertices.Add(root + side);
            vertices.Add(tip);
            colors.Add(RootColor);
            colors.Add(RootColor);
            colors.Add(tipColor);
            triangles.Add(index);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
        }
    }
}
