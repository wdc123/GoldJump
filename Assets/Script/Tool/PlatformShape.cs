using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 顶部台面形状判定。局部坐标以台面中心为原点，全部在二维逻辑平面计算（世界单位）。
    /// 形状由 PlatformConfig 决定：
    ///   Typ    1 圆形 / 2 正方形 / 3 等边三角形
    ///   Length 圆形为半径；正方形、等边三角形为边长
    ///   Angle  摆放角度（度）：台面的边与 x 轴的夹角，圆形忽略。
    ///          x 轴 = 屏幕水平向右方向在台面上的投影；从台面正上方看逆时针为正；边按逆时针方向计。
    ///   Radius 中心判定圆半径
    /// 例：正方形 Angle = 0 时边与屏幕水平，Angle = 45 时在画面中呈菱形；
    ///     等边三角形 Angle = 0 时底边水平、尖朝上，Angle = 60（等价 180 / 300）时顶边水平、尖朝下。
    /// 棋子中心刚好压在台面边缘也算落在台面上（全部使用 &lt;= 判定）。
    /// </summary>
    public static class PlatformShape
    {
        const float Sqrt2 = 1.41421356f;
        const float Sqrt3 = 1.73205081f;
        // 屏幕水平向右在逻辑平面中的方向角：逻辑 +X 投到屏幕右上、+Y 投到左上，屏幕右 = 逻辑 (1, -1)/√2，即 -45°。
        const float ScreenXAxisLogicalDeg = -45f;
        // 浮点误差容差，保证“正好压边”判定为落上。
        const float Epsilon = 1e-5f;
        /// <summary>台子顶面贴图的投影高宽比（见《台子出图规范.md》：圆形 / 正方形 0.532）。</summary>
        public const float TopFaceHeightRatio = 0.532f;

        /// <summary>台子落点判定入口。</summary>
        public static bool Contains(PlatformData platform, Vector2 local)
        {
            if (platform == null)
            {
                return false;
            }

            return Contains(platform.Type, local, platform.LengthWorld, platform.Angle);
        }

        /// <summary>按形状、尺寸（圆=半径，正方形/三角形=边长）、摆放角度判定点是否在顶部台面内。</summary>
        public static bool Contains(PlatformType type, Vector2 local, float length, float angleDeg)
        {
            if (length <= 0f)
            {
                return false;
            }

            if (type == PlatformType.Circle)
            {
                return local.sqrMagnitude <= length * length + Epsilon;
            }

            Vector2[] vertices = GetVertices(type, length, angleDeg);
            return ContainsConvexPolygon(vertices, local);
        }

        /// <summary>点到台面边缘的最短距离（点在台面内为正）。圆形为 length - |point|。</summary>
        public static float DistanceToEdge(PlatformType type, float length, float angleDeg, Vector2 point)
        {
            if (type == PlatformType.Circle)
            {
                return length - point.magnitude;
            }

            Vector2[] polygon = GetVertices(type, length, angleDeg);
            float best = float.MaxValue;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Length];
                Vector2 edge = (b - a).normalized;
                // 顶点逆时针，内侧在边的左边：距离 = cross(edge, point - a)。
                float distance = edge.x * (point.y - a.y) - edge.y * (point.x - a.x);
                best = Mathf.Min(best, distance);
            }

            return best;
        }

        /// <summary>中心圆判定：棋子中心落在中心判定圆内（含边界）。</summary>
        public static bool ContainsCenter(Vector2 local, float centerRadius)
        {
            return centerRadius > 0f && local.sqrMagnitude <= centerRadius * centerRadius + Epsilon;
        }

        /// <summary>
        /// 外接圆半径（中心到最远点的距离）：圆 = Length，正方形 = Length/√2，等边三角形 = Length/√3。
        /// 用于生成时避免台子重叠、离屏剔除等。
        /// </summary>
        public static float CircumRadius(PlatformType type, float length)
        {
            switch (type)
            {
                case PlatformType.Square:
                    return length / Sqrt2;
                case PlatformType.Triangle:
                    return length / Sqrt3;
                default:
                    return length;
            }
        }

        /// <summary>CircumRadius 的反算：由外接圆半径得到 Length。</summary>
        public static float LengthFromCircumRadius(PlatformType type, float circumRadius)
        {
            switch (type)
            {
                case PlatformType.Square:
                    return circumRadius * Sqrt2;
                case PlatformType.Triangle:
                    return circumRadius * Sqrt3;
                default:
                    return circumRadius;
            }
        }

        /// <summary>多边形台面的顶点（逻辑平面，逆时针）。圆形返回 null。</summary>
        public static Vector2[] GetVertices(PlatformType type, float length, float angleDeg)
        {
            int count;
            switch (type)
            {
                case PlatformType.Square:
                    count = 4;
                    break;
                case PlatformType.Triangle:
                    count = 3;
                    break;
                default:
                    return null;
            }

            float radius = CircumRadius(type, length);
            float step = 360f / count;
            // Angle 是“边与 x 轴的夹角”：正多边形顶点 i 在 φ + step·i 时，顶点 0→1 这条边（逆时针方向）的方向角为
            // φ + 90° + step/2，因此 φ = Angle - 90° - step/2；再加上屏幕 x 轴在逻辑平面中的方向角。
            float firstVertexDeg = angleDeg - 90f - step * 0.5f + ScreenXAxisLogicalDeg;
            var vertices = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float rad = (firstVertexDeg + step * i) * Mathf.Deg2Rad;
                vertices[i] = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
            }

            return vertices;
        }

        /// <summary>
        /// 台面在屏幕水平方向上的投影宽度（世界单位），用于把贴图缩放到与判定区域一致的宽度。
        /// </summary>
        public static float ScreenWidth(PlatformType type, float length, float angleDeg)
        {
            if (type == PlatformType.Circle)
            {
                return length * 2f;
            }

            Vector2[] vertices = GetVertices(type, length, angleDeg);
            if (vertices == null)
            {
                return length * 2f;
            }

            float min = float.MaxValue;
            float max = float.MinValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                float x = LogicalToScreenX(vertices[i]);
                min = Mathf.Min(min, x);
                max = Mathf.Max(max, x);
            }

            return max - min;
        }

        /// <summary>逻辑平面偏移投影到相机屏幕水平方向（世界单位）。</summary>
        static float LogicalToScreenX(Vector2 local)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                return Vector3.Dot(IsoWorld.ToWorld(local), cam.transform.right);
            }

            return 0.70710678f * (local.x - local.y);
        }

        /// <summary>凸多边形包含判定（顶点逆时针），边界上的点算在内。</summary>
        static bool ContainsConvexPolygon(Vector2[] polygon, Vector2 point)
        {
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Length];
                float cross = (b.x - a.x) * (point.y - a.y) - (b.y - a.y) * (point.x - a.x);
                if (cross < -Epsilon)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
