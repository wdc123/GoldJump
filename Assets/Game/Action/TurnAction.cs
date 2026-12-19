using UnityEngine;

namespace GoldJump
{
    /// <summary>转向动作：3D 小绵羊平滑转头面向逻辑方向；贴图棋子始终正对相机，只按方向左右翻转贴图。</summary>
    public static class TurnAction
    {
        const float TurnSharpness = 12f;

        /// <summary>deltaTime &lt;= 0 时立即转到位。</summary>
        public static void FaceTowards(PlayerPiece piece, Vector2 logicalDirection, float deltaTime)
        {
            if (piece == null || logicalDirection.sqrMagnitude < 0.0001f)
            {
                return;
            }

            if (piece.UsesSprite)
            {
                piece.FaceSpriteTowards(logicalDirection);
                return;
            }

            if (piece.Facing == null)
            {
                return;
            }

            Vector3 world = IsoWorld.DirectionToWorld(logicalDirection.normalized);
            Quaternion target = Quaternion.LookRotation(world, Vector3.up);
            float k = deltaTime <= 0f ? 1f : 1f - Mathf.Exp(-TurnSharpness * deltaTime);
            piece.Facing.localRotation = Quaternion.Slerp(piece.Facing.localRotation, target, k);
        }
    }
}
