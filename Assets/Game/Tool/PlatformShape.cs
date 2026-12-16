using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 台面形状判定。局部坐标以台面中心为原点。
    /// outerRadius 为外半径（台面中心到最远点的距离，世界单位），由 PlatformConfig.Radius_Big 换算；
    /// innerRadius 为内半径（平台中心判定圆半径，世界单位），由 PlatformConfig.Radius_Small 换算。
    /// 棋子中心刚好压在台面边缘也算落在台面上（全部使用 &lt;= 判定）。
    /// </summary>
    public static class PlatformShape
    {
        // 三角形资源图的顶面在图片中朝向/透视各不相同，这里记录每张图实际顶面三角形在屏幕空间中
        // 相对顶面重心、以外半径为 1 归一化的三个顶点（屏幕右/上方向，单位：外半径）。
        // 落点判定直接用这些顶点做屏幕空间三角形判定，保证“看着落在台面角上也一定算落在台面上”。
        static readonly Dictionary<string, Vector2[]> TriangleScreenHits = new Dictionary<string, Vector2[]>
        {
            { "pf_3_1", new[] { new Vector2(-0.6763f, 0.4546f), new Vector2(1.0052f, 0.1669f), new Vector2(-0.3291f, -0.6218f) } },
            { "pf_3_2", new[] { new Vector2(-0.8592f, 0.2357f), new Vector2(0.8913f, 0.3316f), new Vector2(-0.0319f, -0.5676f) } },
            { "pf_3_3", new[] { new Vector2(-1.0257f, 0.0813f), new Vector2(0.7571f, 0.3466f), new Vector2(0.2689f, -0.4281f) } },
        };

        // 视觉顶面判定向外放宽的比例，覆盖圆角边缘，避免视觉上在台面边缘/圆角上却被判坠落。
        const float VisualHitExpand = 1.12f;

        /// <summary>台子落点判定入口：优先使用资源图对应的实际顶面形状，未登记的资源回退到通用形状判定。</summary>
        public static bool Contains(PlatformData platform, Vector2 local)
        {
            if (platform == null)
            {
                return false;
            }

            if (platform.Type == PlatformType.Triangle && !string.IsNullOrEmpty(platform.PhotoPath))
            {
                Vector2[] poly;
                if (TriangleScreenHits.TryGetValue(platform.PhotoPath, out poly))
                {
                    float radius = platform.OuterRadiusWorld;
                    if (radius <= 0f)
                    {
                        return false;
                    }

                    Vector2 screen = LogicalToScreen(local) / (radius * VisualHitExpand);
                    return ContainsPolygon(poly, screen);
                }
            }

            return Contains(platform.Type, local, platform.OuterRadiusWorld);
        }

        /// <summary>把逻辑平面内相对台子中心的偏移投影到相机屏幕平面（右/上，世界单位）。</summary>
        public static Vector2 LogicalToScreen(Vector2 local)
        {
            Vector3 world = IsoWorld.ToWorld(local);
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 right = cam.transform.right;
                Vector3 up = cam.transform.up;
                return new Vector2(
                    world.x * right.x + world.y * right.y + world.z * right.z,
                    world.x * up.x + world.y * up.y + world.z * up.z);
            }

            return new Vector2(0.7071068f * (local.x - local.y), 0.3763f * (local.x + local.y));
        }

        static bool ContainsPolygon(Vector2[] polygon, Vector2 point)
        {
            bool hasPositive = false;
            bool hasNegative = false;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Length];
                float cross = (b.x - a.x) * (point.y - a.y) - (b.y - a.y) * (point.x - a.x);
                if (cross > 0f) hasPositive = true;
                else if (cross < 0f) hasNegative = true;
                if (hasPositive && hasNegative)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool Contains(PlatformType type, Vector2 local, float outerRadius)
        {
            if (outerRadius <= 0f)
            {
                return false;
            }

            switch (type)
            {
                case PlatformType.Circle:
                    // 外半径即圆的半径。
                    return local.sqrMagnitude <= outerRadius * outerRadius;

                case PlatformType.Square:
                    // 轴对齐正方形（半边长 = 外半径 / √2），在等距画面中投影为 45° 菱形，与资源图一致；
                    // 四个顶点到中心距离均为外半径。
                    float halfSide = outerRadius * 0.7071068f;
                    return Mathf.Abs(local.x) <= halfSide && Mathf.Abs(local.y) <= halfSide;

                case PlatformType.Triangle:
                    // 等边三角形旋转 -45°，使其在等距画面中投影为“左上/右上两个角 + 下方一个角”，与资源图一致。
                    return ContainsTriangle(local, outerRadius);

                default:
                    return local.sqrMagnitude <= outerRadius * outerRadius;
            }
        }

        /// <summary>中心圆判定：棋子中心落在以内半径画出的圆内（含边界）。</summary>
        public static bool ContainsCenter(Vector2 local, float innerRadius)
        {
            return local.sqrMagnitude <= innerRadius * innerRadius;
        }

        /// <summary>台子外接圆半径即外半径，用于生成时保证相邻台子不重叠。</summary>
        public static float BoundingRadius(float outerRadius)
        {
            return outerRadius;
        }

        static bool ContainsTriangle(Vector2 p, float outerRadius)
        {
            // 等边三角形，顶点在逻辑平面中的角度为 -15°、105°、225°（外接圆半径 R = outerRadius）。
            // 经 IsoWorld + 相机投影后，屏幕上对应右上、左上、正下方三个顶点。
            Vector2 a = new Vector2(0.9659258f, -0.2588190f) * outerRadius;
            Vector2 b = new Vector2(-0.2588190f, 0.9659258f) * outerRadius;
            Vector2 c = new Vector2(-0.7071068f, -0.7071068f) * outerRadius;

            return SameSide(p, a, b, c) && SameSide(p, b, c, a) && SameSide(p, c, a, b);
        }

        static bool SameSide(Vector2 p, Vector2 a, Vector2 b, Vector2 opposite)
        {
            float crossP = Cross(b - a, p - a);
            float crossO = Cross(b - a, opposite - a);
            return crossP * crossO >= 0f;
        }

        static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }
    }
}
