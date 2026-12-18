using UnityEngine;

namespace GoldJump
{
    /// <summary>蓄力动作：长按时棋子被压扁、变宽；松手或取消时恢复。</summary>
    public static class ChargeAction
    {
        const float WidenAmount = 0.20f;
        const float SquashAmount = 0.34f;

        /// <summary>t 为蓄力进度 0~1。</summary>
        public static void Apply(PlayerPiece piece, float t)
        {
            if (piece == null || !piece.Visible || piece.Visual == null)
            {
                return;
            }

            t = Mathf.Clamp01(t);
            float s = piece.BaseScale;
            piece.Visual.localScale = new Vector3(
                s * (1f + t * WidenAmount),
                s * (1f - t * SquashAmount),
                s * (1f + t * WidenAmount));
        }

        public static void Clear(PlayerPiece piece)
        {
            if (piece == null || piece.Visual == null)
            {
                return;
            }

            piece.Visual.localScale = Vector3.one * piece.BaseScale;
        }
    }
}
