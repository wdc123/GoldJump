using UnityEngine;

namespace GoldJump
{
    /// <summary>台面形状判定。局部坐标以台面中心为原点，halfSize 为台面半宽（世界单位）。</summary>
    public static class PlatformShape
    {
        public static bool Contains(PlatformType type, Vector2 local, float halfSize)
        {
            switch (type)
            {
                case PlatformType.Circle:
                    return local.sqrMagnitude <= halfSize * halfSize;

                case PlatformType.Square:
                    // pf_2 的顶面在画面中呈 45° 菱形，因此用 |x| + |y| <= r 判定。
                    return Mathf.Abs(local.x) + Mathf.Abs(local.y) <= halfSize;

                case PlatformType.Triangle:
                    return ContainsTriangle(local, halfSize);

                default:
                    return local.sqrMagnitude <= halfSize * halfSize;
            }
        }

        public static bool ContainsCenter(PlatformType type, Vector2 local, float halfSize, float centerRatio)
        {
            return Contains(type, local, Mathf.Max(0.001f, halfSize * centerRatio));
        }

        static bool ContainsTriangle(Vector2 p, float halfSize)
        {
            // 等边三角形，尖朝下，外接圆半径 R = 2 * halfSize / sqrt(3)。
            // 三个顶点：底边左上、右上，顶点正下方。
            float r = halfSize * 1.1547005f; // 2/sqrt(3)
            Vector2 a = new Vector2(-halfSize, r * 0.5f);
            Vector2 b = new Vector2(halfSize, r * 0.5f);
            Vector2 c = new Vector2(0f, -r);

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
