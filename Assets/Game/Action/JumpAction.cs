using System.Collections;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 跳跃动作：沿抛物线从 start 跳到 end（逻辑坐标），不翻滚，只有向上跳和落下的姿态：
    /// 上升时抬头、身体被拉长，最高点回正，下落时低头前冲、再次拉长，落地回正。
    /// 3D 小绵羊绕自身左右轴俯仰；贴图棋子是正对相机的平面，在屏幕平面内倾斜（绕相机视线方向），
    /// 不会侧过来变成“纸片”。
    /// </summary>
    public static class JumpAction
    {
        /// <summary>3D 棋子俯仰幅度（度）：实际最大约为它的 0.35 倍。</summary>
        const float LeapPitch = 32f;
        /// <summary>贴图棋子屏幕内倾斜幅度（度）：实际最大约为它的 0.35 倍（约 14°）。</summary>
        const float SpriteLeapTilt = 40f;
        /// <summary>贴图棋子上升 / 下落时竖直方向的拉长比例（最高点和落地时为 0）。</summary>
        const float SpriteStretch = 0.12f;

        public static IEnumerator Play(PlayerPiece piece, Vector2 start, Vector2 end, float duration, float arcHeight,
            Vector2 direction)
        {
            ChargeAction.Clear(piece);
            piece.Grounded = false;
            TurnAction.FaceTowards(piece, direction, 0f);

            Vector3 worldDirection = IsoWorld.DirectionToWorld(direction);
            worldDirection.y = 0f;
            worldDirection = worldDirection.sqrMagnitude > 0.0001f ? worldDirection.normalized : Vector3.forward;
            Transform spin = piece.Spin;

            Vector3 spriteAxis = Vector3.forward;
            float spriteSide = 1f;
            Camera cam = Camera.main;
            if (piece.UsesSprite && cam != null && spin.parent != null)
            {
                // Spin 父节点坐标系下的相机视线方向；绕它的正角度在屏幕上是逆时针。
                spriteAxis = spin.parent.InverseTransformDirection(cam.transform.forward).normalized;
                spriteSide = Vector3.Dot(worldDirection, cam.transform.right) >= 0f ? 1f : -1f;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float height = 4f * arcHeight * t * (1f - t);
                piece.SetLogicalPosition(Vector2.Lerp(start, end, t), height);

                // 上升段为负（抬头），下降段为正（低头），起跳、最高点、落地为 0。
                float lean = (2f * t - 1f) * Mathf.Sin(Mathf.PI * t);
                if (piece.UsesSprite)
                {
                    // 往屏幕右边跳：上升时逆时针（头朝上仰），下落时顺时针（头朝下）；往左边跳相反。
                    spin.localRotation = Quaternion.AngleAxis(-spriteSide * SpriteLeapTilt * lean, spriteAxis);
                    float stretch = 1f + SpriteStretch * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * t));
                    float thin = 1f / Mathf.Sqrt(stretch);
                    spin.localScale = new Vector3(thin, stretch, thin);
                }
                else
                {
                    spin.localRotation = Quaternion.Euler(LeapPitch * lean, 0f, 0f);
                }

                yield return null;
            }

            piece.SetLogicalPosition(end);
            piece.Grounded = true;
            spin.localRotation = Quaternion.identity;
            spin.localScale = Vector3.one;
        }
    }
}
