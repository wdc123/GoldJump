using System.Collections;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 坠落动作：棋子受重力下落并翻转，落到河面 groundY 后恢复站立姿态，
    /// 先因惯性沉得深一点，再回浮到半身没入水中，等待复活或结算。
    /// </summary>
    public static class FallAction
    {
        /// <summary>落水后没入水面的深度（模型本地单位，乘 pawnScale）：约到马身中部。</summary>
        public const float WaterSinkDepth = 0.24f;

        const float Timeout = 2.5f;
        const float InitialVelocity = -0.4f;
        const float Drift = 0.18f;
        const float TumbleSpeed = 180f;
        const float SinkTime = 0.45f;

        public static IEnumerator Play(PlayerPiece piece, float groundY, float gravity)
        {
            piece.Grounded = false;
            Transform transform = piece.transform;
            float elapsed = 0f;
            float vy = InitialVelocity;
            Vector3 position = transform.position;

            while (elapsed < Timeout)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                vy -= gravity * dt;
                position.y += vy * dt;
                position.x += Drift * dt;
                transform.position = position;

                if (position.y <= groundY)
                {
                    position.y = groundY;
                    transform.position = position;
                    break;
                }

                piece.Visual.Rotate(Vector3.right, -TumbleSpeed * dt, Space.Self);
                yield return null;
            }

            piece.ResetPose();

            float scale = piece.BaseScale;
            float deepest = WaterSinkDepth * 1.6f;
            float t = 0f;
            while (t < SinkTime)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / SinkTime);
                float depth = k < 0.4f
                    ? Mathf.Lerp(0f, deepest, k / 0.4f)
                    : Mathf.Lerp(deepest, WaterSinkDepth, Mathf.SmoothStep(0f, 1f, (k - 0.4f) / 0.6f));
                transform.position = new Vector3(position.x, groundY - depth * scale, position.z);
                yield return null;
            }

            transform.position = new Vector3(position.x, groundY - WaterSinkDepth * scale, position.z);
        }
    }
}
