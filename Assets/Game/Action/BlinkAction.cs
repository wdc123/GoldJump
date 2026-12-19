using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 眨眼动作：贴图棋子站在台子上（不在跳跃 / 坠落中）时，每隔 pawnBlinkIntervalMin ~ pawnBlinkIntervalMax 秒随机一次，
    /// 换成闭眼图 pawnBlinkTime 秒后换回睁眼图。离开台面时立即睁眼，重新站稳后重新计时。
    /// </summary>
    public class BlinkAction : MonoBehaviour
    {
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
            if (!piece.Grounded)
            {
                if (closed)
                {
                    piece.SetEyesClosed(false);
                }

                ScheduleNext();
                return;
            }

            timer -= Time.deltaTime;
            if (timer > 0f)
            {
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
