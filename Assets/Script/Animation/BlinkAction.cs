using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 眨眼动作：贴图棋子站在台子上（不在跳跃 / 坠落中）时，每隔 pawnBlinkIntervalMin ~ pawnBlinkIntervalMax 秒随机一次眨眼。
    /// 眨眼本身做成动画文件 Animator/SheepBlink.anim（关键帧切换 SpriteRenderer.sprite：睁眼 → 闭眼 → 睁眼），
    /// 由 Animator/SheepBlink.controller 播放：本脚本只负责计时并触发 Blink 参数。
    /// 没有 Animator 资源时回退为直接切换 pawnBlinkTime 秒闭眼图。离开台面时立即睁眼，重新站稳后重新计时。
    /// </summary>
    public class BlinkAction : MonoBehaviour
    {
        static readonly int BlinkTriggerId = Animator.StringToHash("Blink");
        static readonly int IdleStateHash = Animator.StringToHash("Idle");

        PlayerPiece piece;
        float intervalMin;
        float intervalMax;
        float blinkTime;
        float timer;
        bool closed;

        public static BlinkAction Attach(PlayerPiece piece, ConstConfig config)
        {
            var action = piece.gameObject.AddComponent<BlinkAction>();
            action.piece = piece;
            action.intervalMin = config.pawnBlinkIntervalMin;
            action.intervalMax = config.pawnBlinkIntervalMax;
            action.blinkTime = config.pawnBlinkTime;
            action.ScheduleNext();
            return action;
        }

        void ScheduleNext()
        {
            closed = false;
            timer = Random.Range(intervalMin, intervalMax);
        }

        void Update()
        {
            Animator animator = piece.SpriteAnimator;
            bool useAnimator = animator != null && animator.runtimeAnimatorController != null;

            if (!piece.Grounded)
            {
                if (closed)
                {
                    piece.SetEyesClosed(false);
                    if (useAnimator)
                    {
                        // 跳起 / 坠落时立刻回到待机状态，打断正在播放的眨眼动画。
                        animator.Play(IdleStateHash, 0, 0f);
                    }
                }

                ScheduleNext();
                return;
            }

            timer -= Time.deltaTime;
            if (timer > 0f)
            {
                return;
            }

            if (useAnimator)
            {
                // 触发 Animator 播放 SheepBlink.anim：先快闭眼，保持眨一次的时间，再睁开（动画本身约 pawnBlinkTime 秒）。
                animator.SetTrigger(BlinkTriggerId);
                closed = true;
                timer = Random.Range(intervalMin, intervalMax);
                return;
            }

            if (!closed)
            {
                closed = true;
                piece.SetEyesClosed(true);
                timer = blinkTime;
            }
            else
            {
                piece.SetEyesClosed(false);
                ScheduleNext();
            }
        }
    }
}
