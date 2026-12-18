using System.Collections;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 跳跃动作：沿抛物线从 start 跳到 end（逻辑坐标）。
    /// 矮脚马起跳抬头、下落低头前冲、落地回正；贴图棋子在空中做一次前滚翻。
    /// </summary>
    public static class JumpAction
    {
        const float SpriteSpinDegrees = 360f;
        const float LeapPitch = 32f;

        public static IEnumerator Play(PlayerPiece piece, Vector2 start, Vector2 end, float duration, float arcHeight,
            Vector2 direction)
        {
            ChargeAction.Clear(piece);
            TurnAction.FaceTowards(piece, direction, 0f);

            Vector3 worldDirection = IsoWorld.DirectionToWorld(direction);
            worldDirection.y = 0f;
            worldDirection = worldDirection.sqrMagnitude > 0.0001f ? worldDirection.normalized : Vector3.forward;
            Vector3 tiltAxis = Vector3.Cross(Vector3.up, worldDirection);
            Transform spin = piece.Spin;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float height = 4f * arcHeight * t * (1f - t);
                piece.SetLogicalPosition(Vector2.Lerp(start, end, t), height);

                if (piece.UsesSprite)
                {
                    float eased = Mathf.SmoothStep(0f, 1f, t);
                    spin.localRotation = Quaternion.AngleAxis(SpriteSpinDegrees * eased, tiltAxis);
                }
                else
                {
                    float pitch = LeapPitch * (2f * t - 1f) * Mathf.Sin(Mathf.PI * t);
                    spin.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }

                yield return null;
            }

            piece.SetLogicalPosition(end);
            spin.localRotation = Quaternion.identity;
        }
    }
}
